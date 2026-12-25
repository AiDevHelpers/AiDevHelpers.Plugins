using AiDevHelpers.Plugins.Approvals;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace AiDevHelpers.Plugins.Approvals.Tests;

public class ApprovalGateTests
{
    private const string Operation = "files.delete";
    private const string Caller = "acme.consumer";

    private readonly FakeTimeProvider clock = new();

    private ApprovalGate Gate(bool approve = true, DangerLevel? maxForCaller = DangerLevel.Critical, List<OperationApprovalRequest>? seen = null)
        => new(
            (request, _) =>
            {
                seen?.Add(request);
                return ValueTask.FromResult(approve);
            },
            _ => maxForCaller,
            clock,
            TimeSpan.FromMinutes(2));

    private static OperationApprovalRequest Request(DangerLevel level = DangerLevel.High)
        => new(Operation, "Remove the stale file.", level, Caller, "acme.provider");

    [Fact]
    public async Task AnApprovedRequestYieldsATicketThatRedeemsOnce()
    {
        var gate = Gate();
        var ticket = await gate.RequestAsync(Request());

        Assert.Equal(TicketCheck.Valid, gate.Redeem(ticket, Operation, DangerLevel.High, Caller));
        Assert.Equal(TicketCheck.AlreadyUsed, gate.Redeem(ticket, Operation, DangerLevel.High, Caller));
    }

    [Fact]
    public async Task ADeniedRequestThrows()
    {
        var gate = Gate(approve: false);
        var error = await Assert.ThrowsAsync<ApprovalDeniedException>(async () => await gate.RequestAsync(Request()));
        Assert.Equal(ApprovalDenial.Declined, error.Reason);
    }

    [Fact]
    public async Task AForgedTicketIsUnknown()
    {
        var gate = Gate();
        await gate.RequestAsync(Request());

        Assert.Equal(TicketCheck.Unknown, gate.Redeem(new ApprovalTicket("forged"), Operation, DangerLevel.High, Caller));
    }

    [Fact]
    public async Task ATicketExpires()
    {
        var gate = Gate();
        var ticket = await gate.RequestAsync(Request());

        clock.Advance(TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(1));

        Assert.Equal(TicketCheck.Expired, gate.Redeem(ticket, Operation, DangerLevel.High, Caller));
    }

    [Fact]
    public async Task ATicketOnlyServesItsOperation()
    {
        var gate = Gate();
        var ticket = await gate.RequestAsync(Request());

        Assert.Equal(TicketCheck.WrongOperation, gate.Redeem(ticket, "files.move", DangerLevel.High, Caller));
        Assert.Equal(TicketCheck.Valid, gate.Redeem(ticket, Operation, DangerLevel.High, Caller));
    }

    [Fact]
    public async Task ATicketServesNoHigherLevel()
    {
        var gate = Gate();
        var ticket = await gate.RequestAsync(Request(DangerLevel.Low));

        Assert.Equal(TicketCheck.WrongLevel, gate.Redeem(ticket, Operation, DangerLevel.Critical, Caller));
        Assert.Equal(TicketCheck.Valid, gate.Redeem(ticket, Operation, DangerLevel.Low, Caller));
    }

    [Fact]
    public async Task ATicketServesOnlyItsCaller()
    {
        var gate = Gate();
        var ticket = await gate.RequestAsync(Request());

        Assert.Equal(TicketCheck.WrongCaller, gate.Redeem(ticket, Operation, DangerLevel.High, "acme.other"));
    }

    [Fact]
    public async Task ALevelAboveTheCallersDeclaredMaximumIsRefusedWithoutAsking()
    {
        var seen = new List<OperationApprovalRequest>();
        var gate = Gate(maxForCaller: DangerLevel.Low, seen: seen);

        var error = await Assert.ThrowsAsync<ApprovalDeniedException>(async () => await gate.RequestAsync(Request(DangerLevel.High)));

        Assert.Equal(ApprovalDenial.AboveDeclaredMaximum, error.Reason);
        Assert.Empty(seen);
    }

    [Fact]
    public async Task ACallerThatDeclaredNothingIsRefused()
    {
        var gate = Gate(maxForCaller: null);
        var error = await Assert.ThrowsAsync<ApprovalDeniedException>(async () => await gate.RequestAsync(Request()));
        Assert.Equal(ApprovalDenial.AboveDeclaredMaximum, error.Reason);
    }

    [Fact]
    public async Task ARequestWithLevelNoneNeedsNoPrompt()
    {
        var seen = new List<OperationApprovalRequest>();
        var gate = Gate(seen: seen);

        await Assert.ThrowsAsync<ArgumentException>(async () => await gate.RequestAsync(Request(DangerLevel.None)));
        Assert.Empty(seen);
    }

    [Fact]
    public async Task TicketIdsAreUniqueAndOpaque()
    {
        var gate = Gate();
        var first = await gate.RequestAsync(Request());
        var second = await gate.RequestAsync(Request());

        Assert.NotEqual(first.Id, second.Id);
        Assert.True(first.Id.Length >= 22);
    }

    [Fact]
    public async Task RedeemedAndExpiredTicketsAreForgotten()
    {
        var gate = Gate();
        for (var i = 0; i < 50; i++)
        {
            await gate.RequestAsync(Request());
        }

        clock.Advance(TimeSpan.FromMinutes(10));
        await gate.RequestAsync(Request());

        Assert.Equal(1, gate.OutstandingCount);
    }
}
