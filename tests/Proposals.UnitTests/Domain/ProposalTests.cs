using Microsoft.Extensions.Time.Testing;

using Proposals.Api.Domain;

namespace Proposals.UnitTests.Domain;

public class ProposalTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(80, ProposalStatus.Denied, 0, 0)]
    [InlineData(350, ProposalStatus.Approved, 1, 1000)]
    [InlineData(820, ProposalStatus.Approved, 2, 5000)]
    public void Create_ScoreInBand_MapsPolicyDecision(int score, ProposalStatus status, int maxCards, int limit)
    {
        // Arrange
        var customerId = Guid.NewGuid();
        var time = new FakeTimeProvider(Now);

        // Act
        var proposal = Proposal.Create(customerId, score, time);

        // Assert
        Assert.Equal(customerId, proposal.CustomerId);
        Assert.Equal(score, proposal.Score);
        Assert.Equal(status, proposal.Status);
        Assert.Equal(maxCards, proposal.MaxCards);
        Assert.Equal(limit, proposal.LimitPerCard);
    }

    [Fact]
    public void Create_ValidInput_GeneratesVersion7IdAndStampsCreatedAt()
    {
        // Arrange
        var time = new FakeTimeProvider(Now);

        // Act
        var proposal = Proposal.Create(Guid.NewGuid(), 350, time);

        // Assert
        Assert.Equal(7, proposal.Id.Version);
        Assert.Equal(Now, proposal.CreatedAt);
    }

    [Fact]
    public void Create_EmptyCustomerId_ThrowsArgumentException()
    {
        // Arrange
        var time = new FakeTimeProvider(Now);

        // Act
        var act = () => Proposal.Create(Guid.Empty, 350, time);

        // Assert
        Assert.Throws<ArgumentException>(act);
    }

    [Fact]
    public void Create_ScoreAboveMax_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        var time = new FakeTimeProvider(Now);

        // Act
        var act = () => Proposal.Create(Guid.NewGuid(), 1001, time);

        // Assert
        Assert.Throws<ArgumentOutOfRangeException>(act);
    }
}
