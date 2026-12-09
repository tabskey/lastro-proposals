using Lastro.Contracts;

using MassTransit;
using MassTransit.Testing;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Proposals.Api.Domain;
using Proposals.Api.Features.GenerateProposal;

using ContractStatus = Lastro.Contracts.ProposalStatus;

namespace Proposals.UnitTests.Features.GenerateProposal;

public class ClienteCadastradoConsumerTests
{
    private readonly IProposalRepository _repository = Substitute.For<IProposalRepository>();
    private readonly IScoreProvider _scoreProvider = Substitute.For<IScoreProvider>();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));

    public ClienteCadastradoConsumerTests()
    {
        _repository.ExistsForCustomerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);
        _repository.AddAsync(Arg.Any<Proposal>(), Arg.Any<CancellationToken>()).Returns(true);
    }

    private static ClienteCadastrado Event() => new(
        Guid.NewGuid(), "Maria Silva", "52998224725", new DateOnly(1990, 1, 1), 1234.56m,
        new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    private ServiceProvider Build() => new ServiceCollection()
        .AddSingleton(_repository)
        .AddSingleton(_scoreProvider)
        .AddSingleton<TimeProvider>(_time)
        .AddSingleton<ILogger<ClienteCadastradoConsumer>>(NullLogger<ClienteCadastradoConsumer>.Instance)
        .AddMassTransitTestHarness(x => x.AddConsumer<ClienteCadastradoConsumer>())
        .BuildServiceProvider(true);

    [Theory]
    [InlineData(820, ContractStatus.Approved, 2, 5000)]
    [InlineData(80, ContractStatus.Denied, 0, 0)]
    public async Task Consume_ScoreFromBureau_PublishesPropostaGeradaWithPolicyDecision(
        int score, ContractStatus status, int maxCards, int limit)
    {
        // Arrange
        _scoreProvider.GetScoreAsync(Arg.Any<ScoreRequest>(), Arg.Any<CancellationToken>()).Returns(score);
        var message = Event();
        await using var provider = Build();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        try
        {
            // Act
            await harness.Bus.Publish(message);

            // Assert
            Assert.True(await harness.Consumed.Any<ClienteCadastrado>());
            Assert.True(await harness.Published.Any<PropostaGerada>());
            var published = harness.Published.Select<PropostaGerada>().Single().Context.Message;
            var saved = (Proposal)_repository.ReceivedCalls()
                .Single(c => c.GetMethodInfo().Name == nameof(IProposalRepository.AddAsync)).GetArguments()[0]!;
            Assert.Equal(saved.Id, published.ProposalId);
            Assert.Equal(message.CustomerId, published.CustomerId);
            Assert.Equal(message.Name, published.CustomerName);
            Assert.Equal(score, published.Score);
            Assert.Equal(status, published.Status);
            Assert.Equal(maxCards, published.MaxCards);
            Assert.Equal((decimal)limit, published.LimitPerCard);
            Assert.Equal(_time.GetUtcNow(), published.OccurredAt);
            await _repository.Received(1).AddAsync(Arg.Any<Proposal>(), Arg.Any<CancellationToken>());
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task Consume_NewCustomer_QueriesBureauWithEventData()
    {
        // Arrange
        _scoreProvider.GetScoreAsync(Arg.Any<ScoreRequest>(), Arg.Any<CancellationToken>()).Returns(600);
        var message = Event();
        await using var provider = Build();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        try
        {
            // Act
            await harness.Bus.Publish(message);

            // Assert
            Assert.True(await harness.Published.Any<PropostaGerada>());
            await _scoreProvider.Received(1).GetScoreAsync(
                Arg.Is<ScoreRequest>(r => r.Cpf == message.Cpf && r.BirthDate == message.BirthDate
                    && r.MonthlyIncome == message.MonthlyIncome),
                Arg.Any<CancellationToken>());
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task Consume_CustomerAlreadyHasProposal_DoesNotScoreSaveOrPublish()
    {
        // Arrange
        _repository.ExistsForCustomerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);
        await using var provider = Build();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        try
        {
            // Act
            await harness.Bus.Publish(Event());

            // Assert
            var consumer = harness.GetConsumerHarness<ClienteCadastradoConsumer>();
            Assert.True(await consumer.Consumed.Any<ClienteCadastrado>());
            Assert.False(await harness.Published.Any<PropostaGerada>());
            await _scoreProvider.DidNotReceiveWithAnyArgs().GetScoreAsync(default!, default);
            await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task Consume_SameEventTwice_SavesOnlyOneProposal()
    {
        // Arrange
        _scoreProvider.GetScoreAsync(Arg.Any<ScoreRequest>(), Arg.Any<CancellationToken>()).Returns(820);
        _repository.ExistsForCustomerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false, true);
        var message = Event();
        await using var provider = Build();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        try
        {
            // Act
            await harness.Bus.Publish(message);
            var consumer = harness.GetConsumerHarness<ClienteCadastradoConsumer>();
            await consumer.Consumed.Any<ClienteCadastrado>();
            await harness.Bus.Publish(message);

            // Assert
            Assert.True(await harness.Published.Any<PropostaGerada>());
            Assert.Equal(2, await WaitForConsumedAsync(consumer, 2));
            await _repository.Received(1).AddAsync(Arg.Any<Proposal>(), Arg.Any<CancellationToken>());
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task Consume_ConcurrentDuplicateOnAdd_CompletesWithoutFault()
    {
        // Arrange
        _scoreProvider.GetScoreAsync(Arg.Any<ScoreRequest>(), Arg.Any<CancellationToken>()).Returns(820);
        _repository.AddAsync(Arg.Any<Proposal>(), Arg.Any<CancellationToken>()).Returns(false);
        await using var provider = Build();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        try
        {
            // Act
            await harness.Bus.Publish(Event());

            // Assert
            var consumer = harness.GetConsumerHarness<ClienteCadastradoConsumer>();
            Assert.True(await consumer.Consumed.Any<ClienteCadastrado>());
            await _repository.Received(1).AddAsync(Arg.Any<Proposal>(), Arg.Any<CancellationToken>());
            Assert.False(await harness.Published.Any<Fault<ClienteCadastrado>>());
            Assert.False(await harness.Published.Any<PropostaGerada>());
        }
        finally
        {
            await harness.Stop();
        }
    }

    private static async Task<int> WaitForConsumedAsync(IConsumerTestHarness<ClienteCadastradoConsumer> consumer, int expected)
    {
        for (var i = 0; i < 50 && consumer.Consumed.Select<ClienteCadastrado>().Count() < expected; i++)
            await Task.Delay(100);
        return consumer.Consumed.Select<ClienteCadastrado>().Count();
    }

    [Theory]
    [InlineData("2026-03-10T01:30:00-03:00", "2026-03-10")]
    [InlineData("2026-03-09T23:30:00-03:00", "2026-03-10")]
    [InlineData("2026-03-10T23:30:00+09:00", "2026-03-10")]
    [InlineData("2026-03-10T00:30:00+09:00", "2026-03-09")]
    public async Task Consume_OccurredAt_UsesUtcDateAsScoreReferenceDate(string occurredAt, string expectedDate)
    {
        // Arrange
        _scoreProvider.GetScoreAsync(Arg.Any<ScoreRequest>(), Arg.Any<CancellationToken>()).Returns(600);
        var message = Event() with { OccurredAt = DateTimeOffset.Parse(occurredAt) };
        await using var provider = Build();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        try
        {
            // Act
            await harness.Bus.Publish(message);

            // Assert
            Assert.True(await harness.Published.Any<PropostaGerada>());
            await _scoreProvider.Received(1).GetScoreAsync(
                Arg.Is<ScoreRequest>(r => r.ReferenceDate == DateOnly.Parse(expectedDate)),
                Arg.Any<CancellationToken>());
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task Consume_SameOccurredAtAfterClockAdvances_BuildsSameScoreRequest()
    {
        // Arrange
        var requests = new List<ScoreRequest>();
        _scoreProvider.GetScoreAsync(Arg.Do<ScoreRequest>(requests.Add), Arg.Any<CancellationToken>()).Returns(600);
        var occurredAt = new DateTimeOffset(2026, 3, 9, 23, 30, 0, TimeSpan.FromHours(-3));
        var first = Event() with { OccurredAt = occurredAt };
        // New CustomerId only so the idempotency barriers let the second message through.
        var second = first with { CustomerId = Guid.NewGuid() };
        await using var provider = Build();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        try
        {
            // Act
            await harness.Bus.Publish(first);
            Assert.True(await harness.Published.Any<PropostaGerada>(x => x.Context.Message.CustomerId == first.CustomerId));
            _time.Advance(TimeSpan.FromDays(400));
            await harness.Bus.Publish(second);
            Assert.True(await harness.Published.Any<PropostaGerada>(x => x.Context.Message.CustomerId == second.CustomerId));

            // Assert
            Assert.Equal(2, requests.Count);
            Assert.Equal(requests[0], requests[1]);
            Assert.Equal(new DateOnly(2026, 3, 10), requests[0].ReferenceDate);
        }
        finally
        {
            await harness.Stop();
        }
    }
}
