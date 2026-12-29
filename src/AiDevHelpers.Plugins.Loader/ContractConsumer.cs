using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AiDevHelpers.Plugins.Approvals;
using AiDevHelpers.Plugins.Manifest;

namespace AiDevHelpers.Plugins.Loader;

/// <summary>One consumer's side of its contracts. The provider never has to check a ticket: a call does not reach it without one.</summary>
internal sealed class ContractConsumer(
    string consumerId,
    IReadOnlyList<RequiredContract> requires,
    IReadOnlyDictionary<string, SharedContract> contracts,
    PluginLoadOptions options) : IContractApprovals
{
    private static readonly TimeSpan TicketLifetime = TimeSpan.FromSeconds(30);

    private readonly Dictionary<string, ApprovalGate> gates = new(StringComparer.Ordinal);

    public object Proxy(Type type, SharedContract contract)
    {
        var proxy = DispatchProxy.Create(type, contract.ForwarderType);
        var handler = contract.ForwarderType.GetProperty("Handler")!;
        handler.SetValue(proxy, (Func<MethodInfo, object?[]?, object?>)((method, args) => Call(type, contract, method, args ?? [])));
        return proxy;
    }

    public Task<ApprovalTicket> RequestAsync(Type contract, string method, string reason, IReadOnlyList<object?> arguments, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentException.ThrowIfNullOrWhiteSpace(method);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        ArgumentNullException.ThrowIfNull(arguments);
        var shared = contracts.Values.FirstOrDefault(c => c.Offers.ContainsKey(contract) && requires.Any(q => string.Equals(q.Id, c.Id, StringComparison.Ordinal)))
            ?? throw new ContractUnavailableException($"{contract.Name} is not a contract this plugin requires.");
        var target = contract.GetMethod(method);
        var level = target?.GetCustomAttribute<DangerousOperationAttribute>()?.Level
            ?? throw new ArgumentException($"{contract.Name}.{method} is not a dangerous operation.", nameof(method));
        var shown = Shown(target!);
        if (shown.Length != arguments.Count)
        {
            throw new ArgumentException($"{contract.Name}.{method} takes {shown.Length} values.", nameof(arguments));
        }

        var json = Json(shown, arguments);
        var request = new OperationApprovalRequest(Operation(shared, target!, json), reason, level, consumerId, shared.ProviderId) { Arguments = json };
        return GateFor(shared).RequestAsync(request, cancellationToken);
    }

    private object? Call(Type type, SharedContract contract, MethodInfo method, object?[] args)
    {
        if (contract.Unloaded || !contract.Offers.TryGetValue(type, out var target))
        {
            throw new ContractUnavailableException($"The contract {contract.Id} is not available.");
        }

        var level = method.GetCustomAttribute<DangerousOperationAttribute>()?.Level ?? DangerLevel.None;
        var parameters = method.GetParameters();
        var shown = Shown(method);
        var json = Readable(shown, [.. shown.Select(p => args[p.Position])], level);
        var operation = level == DangerLevel.None ? $"{contract.Id}.{method.Name}" : Operation(contract, method, json);
        var request = new OperationApprovalRequest(operation, "A plugin calls another.", level, consumerId, contract.ProviderId) { Arguments = json };
        if (!options.AllowContractCall(request))
        {
            throw new ContractUnavailableException($"The contract {contract.Id} is not available.");
        }

        var passed = args;
        if (level != DangerLevel.None)
        {
            var ticket = args[parameters.Single(p => p.ParameterType == typeof(ApprovalTicket)).Position] as ApprovalTicket;
            if (ticket is null || GateFor(contract).Redeem(ticket, operation, level, consumerId) != TicketCheck.Valid)
            {
                throw new ApprovalDeniedException(ApprovalDenial.Declined, $"{contract.Id}.{method.Name} has no valid ticket for these values.");
            }

            // The provider gets a copy of what was approved, so a value changed afterwards changes nothing.
            passed = [.. args];
            using var copy = JsonDocument.Parse(json);
            for (var i = 0; i < shown.Length; i++)
            {
                passed[shown[i].Position] = copy.RootElement[i].Deserialize(shown[i].ParameterType);
            }
        }

        return method.Invoke(target(), BindingFlags.DoNotWrapExceptions, null, passed, null);
    }

    private ApprovalGate GateFor(SharedContract contract)
    {
        lock (gates)
        {
            if (!gates.TryGetValue(contract.Id, out var gate))
            {
                var max = requires.First(q => string.Equals(q.Id, contract.Id, StringComparison.Ordinal)).MaxLevel;
                gate = new ApprovalGate(options.ApproveOperation, _ => max, options.Clock, TicketLifetime);
                gates[contract.Id] = gate;
            }

            return gate;
        }
    }

    private static ParameterInfo[] Shown(MethodInfo method) =>
        [.. method.GetParameters().Where(p => p.ParameterType != typeof(ApprovalTicket) && p.ParameterType != typeof(CancellationToken))];

    private static string Json(ParameterInfo[] parameters, IReadOnlyList<object?> values) =>
        "[" + string.Join(",", parameters.Select((p, i) => JsonSerializer.Serialize(values[i], p.ParameterType))) + "]";

    // The person reads these values before a yes, so a harmless call shows them too; only a dangerous one has to serialize.
    private static string Readable(ParameterInfo[] parameters, object?[] values, DangerLevel level)
    {
        try
        {
            return Json(parameters, values);
        }
        catch (NotSupportedException) when (level == DangerLevel.None)
        {
            return "(not shown)";
        }
    }

    private static string Operation(SharedContract contract, MethodInfo method, string json) =>
        $"{contract.Id}.{method.Name}#{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)))[..16]}";
}
