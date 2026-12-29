namespace AiDevHelpers.Plugins.Testing;

/// <summary>Stands in for the providers of a plugin's contracts and for the person who approves its calls.</summary>
public sealed class FakeContracts : IContractApprovals
{
    private readonly Dictionary<Type, object> providers = [];
    private readonly List<FakeApprovalRequest> requests = [];

    /// <summary>Whether the next requests are approved. Approved unless set otherwise.</summary>
    public bool Approve { get; set; } = true;

    /// <summary>Every ticket the plugin asked for, in order.</summary>
    public IReadOnlyList<FakeApprovalRequest> Requests => requests;

    /// <summary>Gives the plugin this implementation where it asks for the contract.</summary>
    public FakeContracts Provide<TContract>(TContract implementation)
        where TContract : class
    {
        ArgumentNullException.ThrowIfNull(implementation);
        providers[typeof(TContract)] = implementation;
        return this;
    }

    /// <inheritdoc />
    public Task<ApprovalTicket> RequestAsync(Type contract, string method, string reason, IReadOnlyList<object?> arguments, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentException.ThrowIfNullOrWhiteSpace(method);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        ArgumentNullException.ThrowIfNull(arguments);
        requests.Add(new FakeApprovalRequest(contract, method, reason, [.. arguments]));
        return Approve
            ? Task.FromResult(new ApprovalTicket(Guid.NewGuid().ToString("N")))
            : throw new ApprovalDeniedException(ApprovalDenial.Declined, $"{contract.Name}.{method} was not approved.");
    }

    internal void Register(Action<Type, Func<object>> add)
    {
        add(typeof(IContractApprovals), () => this);
        foreach (var (type, implementation) in providers)
        {
            add(type, () => implementation);
        }
    }
}

/// <summary>One ticket a plugin asked a <see cref="FakeContracts"/> for.</summary>
public sealed class FakeApprovalRequest
{
    internal FakeApprovalRequest(Type contract, string method, string reason, IReadOnlyList<object?> arguments)
    {
        Contract = contract;
        Method = method;
        Reason = reason;
        Arguments = arguments;
    }

    /// <summary>The contract interface.</summary>
    public Type Contract { get; }

    /// <summary>The method that would be called.</summary>
    public string Method { get; }

    /// <summary>The plugin's reason.</summary>
    public string Reason { get; }

    /// <summary>The values of the call.</summary>
    public IReadOnlyList<object?> Arguments { get; }
}
