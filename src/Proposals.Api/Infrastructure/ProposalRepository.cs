using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using Proposals.Api.Domain;

namespace Proposals.Api.Infrastructure;

public class ProposalRepository(ProposalsDbContext db) : IProposalRepository
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public Task<bool> ExistsForCustomerAsync(Guid customerId, CancellationToken ct) =>
        db.Proposals.AnyAsync(p => p.CustomerId == customerId, ct);

    public Task<Proposal?> GetByCustomerIdAsync(Guid customerId, CancellationToken ct) =>
        db.Proposals.AsNoTracking().FirstOrDefaultAsync(p => p.CustomerId == customerId, ct);

    public async Task<bool> AddAsync(Proposal proposal, CancellationToken ct)
    {
        db.Proposals.Add(proposal);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException
        { Number: UniqueIndexViolation or UniqueConstraintViolation })
        {
            // Detach only the proposal: MassTransit's tracked InboxState must survive.
            db.Entry(proposal).State = EntityState.Detached;
            return false;
        }
    }
}
