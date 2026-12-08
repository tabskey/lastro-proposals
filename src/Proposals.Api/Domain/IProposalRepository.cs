namespace Proposals.Api.Domain;

public interface IProposalRepository
{
    Task<bool> ExistsForCustomerAsync(Guid customerId, CancellationToken ct);

    /// <summary>Saves the proposal; returns false when the customer already has one (unique index).</summary>
    Task<bool> AddAsync(Proposal proposal, CancellationToken ct);

    Task<Proposal?> GetByCustomerIdAsync(Guid customerId, CancellationToken ct);
}
