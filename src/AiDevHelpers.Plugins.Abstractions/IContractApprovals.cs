namespace AiDevHelpers.Plugins;

/// <summary>
/// How a consumer gets the person's yes for one dangerous contract call. The host works out the operation, the level and the provider
/// from the contract method itself and shows the real argument values; only the reason is the consumer's.
/// </summary>
public interface IContractApprovals
{
    /// <summary>
    /// Asks for a ticket for one call. The arguments are those of the method in order, without the ticket and the cancellation token.
    /// Throws <see cref="ApprovalDeniedException"/> when the call is not approved.
    /// </summary>
    Task<ApprovalTicket> RequestAsync(Type contract, string method, string reason, IReadOnlyList<object?> arguments, CancellationToken cancellationToken = default);
}
