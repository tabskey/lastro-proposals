using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Proposals.Api.Domain;
using Proposals.Api.Features.GetProposalByCustomer;

namespace Proposals.UnitTests.Features.GetProposalByCustomer;

public class GetProposalByCustomerHandlerTests
{
    private readonly IProposalRepository _repository = Substitute.For<IProposalRepository>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
    private readonly GetProposalByCustomerHandler _handler;

    public GetProposalByCustomerHandlerTests() => _handler = new GetProposalByCustomerHandler(_repository);

    [Fact]
    public async Task HandleAsync_ApprovedProposalExists_ReturnsOkWithAllFieldsMapped()
    {
        // Arrange
        var customerId = Guid.NewGuid();
        var proposal = Proposal.Create(customerId, 820, _time);
        _repository.GetByCustomerIdAsync(customerId, Arg.Any<CancellationToken>()).Returns(proposal);

        // Act
        var result = await _handler.HandleAsync(customerId, CancellationToken.None);

        // Assert
        var body = Assert.IsType<Ok<ProposalResponse>>(result).Value!;
        Assert.Equal(proposal.Id, body.ProposalId);
        Assert.Equal(customerId, body.CustomerId);
        Assert.Equal("Approved", body.Status);
        Assert.Equal(2, body.MaxCards);
        Assert.Equal(5000m, body.LimitPerCard);
        Assert.Equal(_time.GetUtcNow(), body.CreatedAt);
    }

    [Fact]
    public async Task HandleAsync_DeniedProposalExists_ReturnsOkWithDeniedStatusAndZeroLimits()
    {
        // Arrange
        var customerId = Guid.NewGuid();
        var proposal = Proposal.Create(customerId, 80, _time);
        _repository.GetByCustomerIdAsync(customerId, Arg.Any<CancellationToken>()).Returns(proposal);

        // Act
        var result = await _handler.HandleAsync(customerId, CancellationToken.None);

        // Assert
        var body = Assert.IsType<Ok<ProposalResponse>>(result).Value!;
        Assert.Equal("Denied", body.Status);
        Assert.Equal(0, body.MaxCards);
        Assert.Equal(0m, body.LimitPerCard);
    }

    [Fact]
    public async Task HandleAsync_ProposalDoesNotExist_ReturnsNotFound()
    {
        // Arrange
        var customerId = Guid.NewGuid();
        _repository.GetByCustomerIdAsync(customerId, Arg.Any<CancellationToken>()).Returns((Proposal?)null);

        // Act
        var result = await _handler.HandleAsync(customerId, CancellationToken.None);

        // Assert
        Assert.IsType<NotFound>(result);
    }

    [Fact]
    public void ProposalResponse_Shape_DoesNotExposeScore()
    {
        // Arrange
        var type = typeof(ProposalResponse);

        // Act
        var property = type.GetProperty("Score");

        // Assert
        Assert.Null(property);
    }
}
