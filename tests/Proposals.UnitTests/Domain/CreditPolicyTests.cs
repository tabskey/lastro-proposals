using Proposals.Api.Domain;

namespace Proposals.UnitTests.Domain;

public class CreditPolicyTests
{
    [Theory]
    [InlineData(0, ProposalStatus.Denied, 0, 0)]
    [InlineData(50, ProposalStatus.Denied, 0, 0)]
    [InlineData(100, ProposalStatus.Denied, 0, 0)]
    [InlineData(101, ProposalStatus.Approved, 1, 1000)]
    [InlineData(300, ProposalStatus.Approved, 1, 1000)]
    [InlineData(500, ProposalStatus.Approved, 1, 1000)]
    [InlineData(501, ProposalStatus.Approved, 2, 5000)]
    [InlineData(750, ProposalStatus.Approved, 2, 5000)]
    [InlineData(1000, ProposalStatus.Approved, 2, 5000)]
    public void Evaluate_ScoreInBand_ReturnsExpectedDecision(int score, ProposalStatus status, int maxCards, int limit)
    {
        // Arrange
        var expected = new CreditDecision(status, maxCards, limit);

        // Act
        var result = CreditPolicy.Evaluate(score);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1001)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void Evaluate_ScoreOutOfRange_ThrowsArgumentOutOfRangeException(int score)
    {
        // Arrange
        // Act
        var act = () => CreditPolicy.Evaluate(score);

        // Assert
        Assert.Throws<ArgumentOutOfRangeException>(act);
    }
}
