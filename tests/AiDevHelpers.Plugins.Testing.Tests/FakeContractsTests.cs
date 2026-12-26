using AiDevHelpers.Plugins.Testing;
using Xunit;

namespace AiDevHelpers.Plugins.Testing.Tests;

public sealed class FakeContractsTests
{
    [Fact]
    public async Task AnApprovedRequestGivesATicketAndIsRecorded()
    {
        var fake = new FakeContracts();

        var ticket = await fake.RequestAsync(typeof(IDisposable), "Dispose", "why", [1]);

        Assert.NotEmpty(ticket.Id);
        Assert.Equal("why", Assert.Single(fake.Requests).Reason);
    }

    [Fact]
    public async Task ADeniedRequestThrows()
    {
        var fake = new FakeContracts { Approve = false };

        await Assert.ThrowsAsync<ApprovalDeniedException>(() => fake.RequestAsync(typeof(IDisposable), "Dispose", "why", []));
    }
}
