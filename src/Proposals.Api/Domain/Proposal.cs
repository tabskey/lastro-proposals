namespace Proposals.Api.Domain;

public sealed class Proposal
{
    private Proposal(Guid id, Guid customerId, int score, ProposalStatus status, int maxCards,
        decimal limitPerCard, DateTimeOffset createdAt)
    {
        Id = id;
        CustomerId = customerId;
        Score = score;
        Status = status;
        MaxCards = maxCards;
        LimitPerCard = limitPerCard;
        CreatedAt = createdAt;
    }

    public Guid Id { get; }
    public Guid CustomerId { get; }
    public int Score { get; }
    public ProposalStatus Status { get; }
    public int MaxCards { get; }
    public decimal LimitPerCard { get; }
    public DateTimeOffset CreatedAt { get; }

    public static Proposal Create(Guid customerId, int score, TimeProvider timeProvider)
    {
        if (customerId == Guid.Empty) throw new ArgumentException("CustomerId is required.", nameof(customerId));

        var now = timeProvider.GetUtcNow();
        var decision = CreditPolicy.Evaluate(score);
        return new Proposal(Guid.CreateVersion7(now), customerId, score, decision.Status, decision.MaxCards,
            decision.LimitPerCard, now);
    }
}
