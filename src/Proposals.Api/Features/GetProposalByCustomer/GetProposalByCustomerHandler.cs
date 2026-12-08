using Microsoft.AspNetCore.Http.HttpResults;

using Proposals.Api.Domain;

namespace Proposals.Api.Features.GetProposalByCustomer;

public sealed class GetProposalByCustomerHandler(IProposalRepository repository)
{
    public async Task<IResult> HandleAsync(Guid customerId, CancellationToken ct)
    {
        var proposal = await repository.GetByCustomerIdAsync(customerId, ct);
        if (proposal is null)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(new ProposalResponse(proposal.Id, proposal.CustomerId, proposal.Status.ToString(),
            proposal.MaxCards, proposal.LimitPerCard, proposal.CreatedAt));
    }
}
