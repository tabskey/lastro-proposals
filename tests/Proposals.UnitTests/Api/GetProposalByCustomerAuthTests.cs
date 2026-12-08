using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Proposals.Api.Domain;
using Proposals.UnitTests.Infrastructure.Security;

namespace Proposals.UnitTests.Api;

public sealed class GetProposalByCustomerAuthTests(ProposalsApiFactory factory) : IClassFixture<ProposalsApiFactory>
{
    private static string Url(Guid id) => $"/api/v1/propostas/{id}";

    private HttpClient Client(string? token = null)
    {
        var c = factory.CreateClient();
        if (token is not null) c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    [Fact]
    public async Task Get_NoToken_Returns401()
    {
        // Arrange
        // Act
        var response = await Client().GetAsync(Url(Guid.NewGuid()));

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_GarbageToken_Returns401()
    {
        // Arrange
        // Act
        var response = await Client("not.a.jwt").GetAsync(Url(Guid.NewGuid()));

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_TokenSignedWithAnotherKey_Returns401()
    {
        // Arrange
        var id = Guid.NewGuid();
        var token = TestKeys.Mint(TestKeys.NewKey(), id);

        // Act
        var response = await Client(token).GetAsync(Url(id));

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_TokenOfAnotherCustomer_Returns404EmptyBodyWithoutTouchingRepository()
    {
        // Arrange
        var other = Guid.NewGuid();
        factory.Repository.ClearReceivedCalls();

        // Act
        var response = await Client(factory.IssueToken(Guid.NewGuid())).GetAsync(Url(other));

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("", await response.Content.ReadAsStringAsync());
        await factory.Repository.DidNotReceive().GetByCustomerIdAsync(other, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Get_Owner_Returns200WithProposalAndNoScore()
    {
        // Arrange
        var id = Guid.NewGuid();
        var proposal = Proposal.Create(id, 820, new FakeTimeProvider(DateTimeOffset.UtcNow));
        factory.Repository.GetByCustomerIdAsync(id, Arg.Any<CancellationToken>()).Returns(proposal);

        // Act
        var response = await Client(factory.IssueToken(id)).GetAsync(Url(id));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(proposal.Id, doc.RootElement.GetProperty("proposalId").GetGuid());
        Assert.Equal(id, doc.RootElement.GetProperty("customerId").GetGuid());
        Assert.False(doc.RootElement.TryGetProperty("score", out _));
    }

    [Fact]
    public async Task Get_OwnerWithoutProposal_Returns404EmptyBody()
    {
        // Arrange
        var id = Guid.NewGuid();
        factory.Repository.GetByCustomerIdAsync(id, Arg.Any<CancellationToken>()).Returns((Proposal?)null);

        // Act
        var response = await Client(factory.IssueToken(id)).GetAsync(Url(id));

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Health_Anonymous_Returns200()
    {
        // Arrange
        // Act
        var response = await Client().GetAsync("/health");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
