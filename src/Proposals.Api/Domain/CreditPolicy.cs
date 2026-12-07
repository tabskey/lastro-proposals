namespace Proposals.Api.Domain;

public enum ProposalStatus { Approved, Denied }

public sealed record CreditDecision(ProposalStatus Status, int MaxCards, decimal LimitPerCard);

public static class CreditPolicy
{
    private const int MinScore = 0;
    private const int MaxScore = 1000;

    private sealed record Band(int Min, int Max, CreditDecision Decision);

    private static readonly Band[] Bands =
    [
        new(0, 100, new CreditDecision(ProposalStatus.Denied, 0, 0m)),
        new(101, 500, new CreditDecision(ProposalStatus.Approved, 1, 1000m)),
        new(501, 1000, new CreditDecision(ProposalStatus.Approved, 2, 5000m)),
    ];

    public static CreditDecision Evaluate(int score)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(score, MinScore);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(score, MaxScore);

        return Bands.First(b => score >= b.Min && score <= b.Max).Decision;
    }
}
