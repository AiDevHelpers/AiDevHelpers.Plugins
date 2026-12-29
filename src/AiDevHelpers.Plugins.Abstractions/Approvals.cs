namespace AiDevHelpers.Plugins;

/// <summary>Asks the host for a person's approval of one dangerous operation that crosses a plugin boundary (immutable).</summary>
public sealed class OperationApprovalRequest
{
    /// <summary>Creates the request.</summary>
    /// <param name="operation">The operation name, for example <c>files.delete</c>.</param>
    /// <param name="reason">Why the operation is needed, shown to the person.</param>
    /// <param name="level">How dangerous the operation is.</param>
    /// <param name="caller">The id of the plugin that asks.</param>
    /// <param name="provider">The id of the plugin that performs the operation.</param>
    public OperationApprovalRequest(string operation, string reason, DangerLevel level, string caller, string provider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        ArgumentException.ThrowIfNullOrWhiteSpace(caller);
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        Operation = operation;
        Reason = reason;
        Level = level;
        Caller = caller;
        Provider = provider;
    }

    /// <summary>The operation name.</summary>
    public string Operation { get; }

    /// <summary>Why it is needed.</summary>
    public string Reason { get; }

    /// <summary>How dangerous it is.</summary>
    public DangerLevel Level { get; }

    /// <summary>The asking plugin.</summary>
    public string Caller { get; }

    /// <summary>The performing plugin.</summary>
    public string Provider { get; }

    /// <summary>The argument values of the call, as JSON, for the person to read.</summary>
    public string Arguments { get; init; } = "[]";
}


/// <summary>
/// An opaque, single-use proof that the person approved one operation. The id means nothing by itself: the host keeps what it stands for,
/// so a made-up ticket is simply unknown. A ticket stops buggy or confused code, not a plugin that attacks the host in process.
/// </summary>
public sealed class ApprovalTicket
{
    /// <summary>Wraps a ticket id.</summary>
    public ApprovalTicket(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Id = id;
    }

    /// <summary>The opaque id.</summary>
    public string Id { get; }
}

/// <summary>What a provider learns when it redeems a ticket.</summary>
public enum TicketCheck
{
    /// <summary>The ticket is good; it is now used up.</summary>
    Valid = 0,

    /// <summary>The host never issued it.</summary>
    Unknown = 1,

    /// <summary>It lived longer than its lifetime.</summary>
    Expired = 2,

    /// <summary>It was already redeemed.</summary>
    AlreadyUsed = 3,

    /// <summary>It was issued for another operation.</summary>
    WrongOperation = 4,

    /// <summary>The operation asks for a higher level than the ticket covers.</summary>
    WrongLevel = 5,

    /// <summary>It was issued to another caller.</summary>
    WrongCaller = 6,
}

/// <summary>Why a request was not approved.</summary>
public enum ApprovalDenial
{
    /// <summary>The person, or the policy, said no.</summary>
    Declined = 0,

    /// <summary>The level is above what the caller's manifest declares for the contract, or the caller declared nothing.</summary>
    AboveDeclaredMaximum = 1,
}

/// <summary>Thrown by <see cref="IApprovalGate.RequestAsync"/> when the operation is not approved.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1032:Implement standard exception constructors", Justification = "An approval denial always carries its reason.")]
public sealed class ApprovalDeniedException : Exception
{
    /// <summary>Creates the exception.</summary>
    public ApprovalDeniedException(ApprovalDenial reason, string message)
        : base(message)
    {
        Reason = reason;
    }

    /// <summary>Why it was denied.</summary>
    public ApprovalDenial Reason { get; }
}

/// <summary>The host's approval gate: applies the same policy as tools and asks on the tray naming the caller and the provider.</summary>
public interface IApprovalGate
{
    /// <summary>Returns a ticket when approved; throws <see cref="ApprovalDeniedException"/> otherwise.</summary>
    Task<ApprovalTicket> RequestAsync(OperationApprovalRequest request, CancellationToken cancellationToken = default);
}

/// <summary>What a provider calls to check and use up a ticket it was handed.</summary>
public interface ITicketRedeemer
{
    /// <summary>Checks the ticket against the operation, the level and the caller; a valid ticket is used up.</summary>
    TicketCheck Redeem(ApprovalTicket ticket, string operation, DangerLevel level, string caller);
}

/// <summary>
/// Marks a method of a service interface that does something dangerous for another plugin. Such a method takes an <see cref="ApprovalTicket"/>
/// and the provider redeems it before it acts.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class DangerousOperationAttribute(DangerLevel level) : Attribute
{
    /// <summary>The level the operation needs.</summary>
    public DangerLevel Level { get; } = level;
}
