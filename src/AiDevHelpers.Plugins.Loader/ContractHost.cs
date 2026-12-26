using System.Reflection;
using System.Runtime.Loader;
using AiDevHelpers.Plugins.Manifest;

namespace AiDevHelpers.Plugins.Loader;

/// <summary>One provided contract: its assembly lives in the provider's context and its consumers see that same one.</summary>
internal sealed class SharedContract(string id, string providerId, Assembly assembly, Type forwarderType)
{
    public string Id { get; } = id;

    public string ProviderId { get; } = providerId;

    public Assembly Assembly { get; } = assembly;

    public Type ForwarderType { get; private set; } = forwarderType;

    public string Name => Assembly.GetName().Name!;

    /// <summary>The interfaces the provider offers, and how to get each implementation.</summary>
    public Dictionary<Type, Func<object>> Offers { get; } = [];

    public bool Unloaded { get; private set; }

    public void Unload()
    {
        Offers.Clear();
        ForwarderType = typeof(object);
        Unloaded = true;
    }
}

/// <summary>The contracts of one load: loads their assemblies and hands consumers a guarded proxy, never the implementation.</summary>
internal sealed class ContractHost(Func<string, string, bool> isAvailable)
{
    private readonly Dictionary<string, SharedContract> contracts = new(StringComparer.Ordinal);

    public SharedContract? Find(string id) => contracts.GetValueOrDefault(id);

    /// <summary>Loads the contract assemblies a plugin provides. Returns what is wrong with them, or null.</summary>
    public string? Load(VerifiedPlugin plugin, AssemblyLoadContext context, Func<string, Assembly> loadFile, List<SharedContract> loaded)
    {
        var manifest = plugin.Discovered.Manifest;
        var forwarder = manifest.Provides.Count > 0 ? LoadForwarder(context) : typeof(object);
        foreach (var provided in manifest.Provides)
        {
            var contract = new SharedContract(provided.Id, manifest.Id, loadFile(provided.Assembly), forwarder);
            loaded.Add(contract);
            var problem = Check(contract, loaded);
            if (problem is not null)
            {
                return problem;
            }
        }

        return null;
    }

    /// <summary>Makes a provider's contracts visible to the plugins loaded after it.</summary>
    public void Publish(IEnumerable<SharedContract> loaded)
    {
        foreach (var contract in loaded)
        {
            contracts[contract.Id] = contract;
        }
    }

    public object Proxy(Type type, SharedContract contract, string consumerId)
    {
        var proxy = DispatchProxy.Create(type, contract.ForwarderType);
        var handler = contract.ForwarderType.GetProperty("Handler")!;
        handler.SetValue(proxy, (Func<MethodInfo, object?[]?, object?>)((method, args) => Call(type, contract, consumerId, method, args)));
        return proxy;
    }

    private object? Call(Type type, SharedContract contract, string consumerId, MethodInfo method, object?[]? args)
    {
        if (contract.Unloaded || !isAvailable(consumerId, contract.ProviderId) || !contract.Offers.TryGetValue(type, out var target))
        {
            throw new ContractUnavailableException($"The contract {contract.Id} is not available.");
        }

        return method.Invoke(target(), BindingFlags.DoNotWrapExceptions, null, args, null);
    }

    // The proxy's base class must live in the collectible context too, or the runtime will not build a proxy over the contract.
    private static Type LoadForwarder(AssemblyLoadContext context)
    {
        using var resource = typeof(ContractHost).Assembly.GetManifestResourceStream("ContractProxy.dll")
            ?? throw new InvalidOperationException("The contract proxy is not embedded.");
        return context.LoadFromStream(resource).GetType("AiDevHelpers.Plugins.ContractProxy.ContractForwarder", throwOnError: true)!;
    }

    private string? Check(SharedContract contract, List<SharedContract> loaded)
    {
        var name = contract.Name;
        if (contracts.Values.Concat(loaded).Any(other => other != contract && string.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase))
            || AssemblyLoadContext.Default.Assemblies.Any(a => string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            return $"The assembly name {name} is already in use.";
        }

        var extra = contract.Assembly.GetReferencedAssemblies().Select(a => a.Name!).FirstOrDefault(reference =>
            reference != "AiDevHelpers.Plugins.Abstractions" && reference != "netstandard" && reference != "mscorlib"
            && !reference.StartsWith("System", StringComparison.Ordinal));
        if (extra is not null)
        {
            return $"A contract assembly may reference only the framework and the plugin abstractions, not {extra}.";
        }

        foreach (var type in contract.Assembly.GetExportedTypes().Where(t => t.IsInterface))
        {
            if (typeof(IDisposable).IsAssignableFrom(type) || typeof(IAsyncDisposable).IsAssignableFrom(type))
            {
                return $"The contract interface {type.Name} must not be disposable.";
            }

            foreach (var method in type.GetMethods().Where(m => m.GetCustomAttribute<DangerousOperationAttribute>() is not null))
            {
                var parameters = method.GetParameters();
                if (parameters.Count(p => p.ParameterType == typeof(ApprovalTicket)) != 1)
                {
                    return $"The dangerous operation {type.Name}.{method.Name} must take one ApprovalTicket.";
                }

                if (parameters.Any(p => p.ParameterType.IsByRef || p.ParameterType.IsPointer
                    || typeof(Delegate).IsAssignableFrom(p.ParameterType) || typeof(Stream).IsAssignableFrom(p.ParameterType)))
                {
                    return $"The dangerous operation {type.Name}.{method.Name} must take values that can be shown to the person.";
                }
            }
        }

        return null;
    }
}
