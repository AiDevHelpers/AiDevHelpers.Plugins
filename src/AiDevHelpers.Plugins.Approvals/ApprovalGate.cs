using System.Security.Cryptography;
using System.Text;

namespace AiDevHelpers.Plugins.Approvals;

/// <summary>
/// The host-side gate. It checks the caller's declared maximum, asks the host's decision function (policy and the tray prompt), and keeps
/// every issued ticket until it is used or expires.
/// </summary>
public sealed class ApprovalGate : IApprovalGate, ITicketRedeemer
{
    private readonly Func<OperationApprovalRequest, CancellationToken, ValueTask<bool>> decide;
    private readonly Func<string, DangerLevel?> maxLevelOf;
    private readonly TimeProvider clock;
    private readonly TimeSpan lifetime;
    private readonly Lock gate = new();
    private readonly Dictionary<string, Issued> issued = [];

    /// <summary>Creates the gate.</summary>
    /// <param name="decide">The host's decision: policy plus the tray prompt. Returns true when approved.</param>
    /// <param name="maxLevelOf">The highest level a caller's manifest declares it may cause, or null when it declares nothing.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="lifetime">How long a ticket lives.</param>
    public ApprovalGate(
        Func<OperationApprovalRequest, CancellationToken, ValueTask<bool>> decide,
        Func<string, DangerLevel?> maxLevelOf,
        TimeProvider clock,
        TimeSpan lifetime)
    {
        ArgumentNullException.ThrowIfNull(decide);
        ArgumentNullException.ThrowIfNull(maxLevelOf);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lifetime, TimeSpan.Zero);
        this.decide = decide;
        this.maxLevelOf = maxLevelOf;
        this.clock = clock;
        this.lifetime = lifetime;
    }

    /// <summary>How many tickets are waiting to be used or to expire.</summary>
    public int OutstandingCount
    {
        get
        {
            lock (gate)
            {
                return issued.Count;
            }
        }
    }

    /// <inheritdoc />
    public async Task<ApprovalTicket> RequestAsync(OperationApprovalRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Level == DangerLevel.None)
        {
            throw new ArgumentException("An operation at level None needs no ticket.", nameof(request));
        }

        var max = maxLevelOf(request.Caller);
        if (max is null || request.Level > max)
        {
            throw new ApprovalDeniedException(
                ApprovalDenial.AboveDeclaredMaximum,
                $"{request.Caller} did not declare that it may cause {request.Level} operations.");
        }

        if (!await decide(request, cancellationToken).ConfigureAwait(false))
        {
            throw new ApprovalDeniedException(ApprovalDenial.Declined, $"{request.Operation} was not approved.");
        }

        var ticket = new ApprovalTicket(NewId());
        var now = clock.GetUtcNow();
        lock (gate)
        {
            Sweep(now);
            issued[ticket.Id] = new Issued(request.Operation, request.Level, request.Caller, now + lifetime);
        }

        return ticket;
    }

    /// <inheritdoc />
    public TicketCheck Redeem(ApprovalTicket ticket, string operation, DangerLevel level, string caller)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        var now = clock.GetUtcNow();
        lock (gate)
        {
            if (!issued.TryGetValue(ticket.Id, out var entry))
            {
                return TicketCheck.Unknown;
            }

            if (entry.Used)
            {
                return TicketCheck.AlreadyUsed;
            }

            if (now > entry.Expires)
            {
                issued.Remove(ticket.Id);
                return TicketCheck.Expired;
            }

            if (!string.Equals(entry.Operation, operation, StringComparison.Ordinal))
            {
                return TicketCheck.WrongOperation;
            }

            if (level > entry.Level)
            {
                return TicketCheck.WrongLevel;
            }

            if (!string.Equals(entry.Caller, caller, StringComparison.Ordinal))
            {
                return TicketCheck.WrongCaller;
            }

            issued[ticket.Id] = entry with { Used = true };
            return TicketCheck.Valid;
        }
    }

    private static string NewId() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(16)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private void Sweep(DateTimeOffset now)
    {
        foreach (var id in issued.Where(pair => pair.Value.Used || now > pair.Value.Expires).Select(pair => pair.Key).ToList())
        {
            issued.Remove(id);
        }
    }

    private sealed record Issued(string Operation, DangerLevel Level, string Caller, DateTimeOffset Expires, bool Used = false);
}
