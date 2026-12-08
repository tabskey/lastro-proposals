namespace Proposals.Api.Features.GetProposalByCustomer;

// Deliberately no score: the endpoint is unauthenticated and the score is credit data (LGPD).
public record ProposalResponse(Guid ProposalId, Guid CustomerId, string Status, int MaxCards, decimal LimitPerCard,
    DateTimeOffset CreatedAt);
