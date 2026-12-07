using Lastro.Contracts;

using MassTransit;
using MassTransit.Testing;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Proposals.Api.Domain;
using Proposals.Api.Features.GenerateProposal;

namespace Proposals.UnitTests.Features.GenerateProposal;

public class ClienteCadastradoConsumerResilienceTests
{
    private const int Retries = 3;

    private readonly IProposalRepository _repository = Substitute.For<IProposalRepository>();
    private readonly IScoreProvider _scoreProvider = Substitute.For<IScoreProvider>();
    private readonly CapturingLogger _logger = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));

    public ClienteCadastradoConsumerResilienceTests()
    {
        _repository.ExistsForCustomerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);
        _repository.AddAsync(Arg.Any<Proposal>(), Arg.Any<CancellationToken>()).Returns(true);
    }

    private static ClienteCadastrado Event() => new(
        Guid.NewGuid(), "Maria Silva", "52998224725", new DateOnly(1990, 1, 1), 1234.56m,
        new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    private static ConsumerResilienceOptions FastOptions() => new()
    {
        RetryIntervals = [.. Enumerable.Repeat(TimeSpan.FromMilliseconds(10), Retries)],
        RedeliveryIntervals = [],
        KillSwitchActivationThreshold = 1000,
    };

    private ServiceProvider Build()
    {
        var options = FastOptions();
        return new ServiceCollection()
            .AddSingleton(_repository)
            .AddSingleton(_scoreProvider)
            .AddSingleton<TimeProvider>(_time)
            .AddSingleton<ILogger<ClienteCadastradoConsumer>>(NullLogger<ClienteCadastradoConsumer>.Instance)
            .AddMassTransitTestHarness(x =>
            {
                x.AddConsumer<ClienteCadastradoConsumer>();
                x.AddConfigureEndpointsCallback((_, _, cfg) => ConsumerResilience.Apply(cfg, options, new CapturingLoggerFactory(_logger)));
            })
            .BuildServiceProvider(true);
    }

    [Fact]
    public async Task Consume_BureauFailsTransientlyTwiceThenSucceeds_RetriesAndPublishesOnce()
    {
        // Arrange
        _scoreProvider.GetScoreAsync(Arg.Any<ScoreRequest>(), Arg.Any<CancellationToken>())
            .Returns(
                _ => Task.FromException<int>(new TimeoutException()),
                _ => Task.FromException<int>(new TimeoutException()),
                _ => Task.FromResult(820));
        await using var provider = Build();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        try
        {
            // Act
            await harness.Bus.Publish(Event());

            // Assert
            Assert.True(await harness.Published.Any<PropostaGerada>());
            Assert.True(await harness.Consumed.Any<ClienteCadastrado>());
            Assert.Single(harness.Published.Select<PropostaGerada>());
            Assert.False(await harness.Published.Any<Fault<ClienteCadastrado>>());
            await _repository.Received(1).AddAsync(Arg.Any<Proposal>(), Arg.Any<CancellationToken>());
            await _scoreProvider.Received(3).GetScoreAsync(Arg.Any<ScoreRequest>(), Arg.Any<CancellationToken>());
            Assert.Contains(_logger.Messages, m => m.Contains("attempt 1/4, redelivery 0/0"));
            Assert.Contains(_logger.Messages, m => m.Contains("attempt 2/4, redelivery 0/0"));
            Assert.DoesNotContain(_logger.Messages, m => m.Contains("attempt 3/4"));
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task Consume_BureauAlwaysFails_ExhaustsRetriesAndFaults()
    {
        // Arrange
        _scoreProvider.GetScoreAsync(Arg.Any<ScoreRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<int>(new TimeoutException()));
        await using var provider = Build();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        try
        {
            // Act
            await harness.Bus.Publish(Event());

            // Assert
            Assert.True(await harness.Published.Any<Fault<ClienteCadastrado>>());
            await _scoreProvider.Received(1 + Retries)
                .GetScoreAsync(Arg.Any<ScoreRequest>(), Arg.Any<CancellationToken>());
            await _repository.DidNotReceive().AddAsync(Arg.Any<Proposal>(), Arg.Any<CancellationToken>());
            Assert.False(await harness.Published.Any<PropostaGerada>());
            for (var n = 1; n <= 4; n++)
            {
                Assert.Contains(_logger.Messages, m => m.Contains($"attempt {n}/4"));
            }
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task Consume_BureauThrowsPermanentError_FaultsWithoutRetry()
    {
        // Arrange
        _scoreProvider.GetScoreAsync(Arg.Any<ScoreRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<int>(new ArgumentOutOfRangeException("score")));
        await using var provider = Build();
        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();
        try
        {
            // Act
            await harness.Bus.Publish(Event());

            // Assert
            Assert.True(await harness.Published.Any<Fault<ClienteCadastrado>>());
            await _scoreProvider.Received(1).GetScoreAsync(Arg.Any<ScoreRequest>(), Arg.Any<CancellationToken>());
            Assert.False(await harness.Published.Any<PropostaGerada>());
            Assert.Single(_logger.Messages, m => m.Contains("rejected permanently: ArgumentOutOfRangeException"));
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public void Options_Defaults_MatchArchitecture()
    {
        // Arrange
        // Act
        var options = new ConsumerResilienceOptions();

        // Assert
        Assert.Equal([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)], options.EffectiveRetryIntervals);
        Assert.Equal([TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15)], options.EffectiveRedeliveryIntervals);
        Assert.Equal(10, options.KillSwitchActivationThreshold);
        Assert.Equal(0.15, options.KillSwitchTripThreshold);
        Assert.Equal(TimeSpan.FromMinutes(1), options.KillSwitchRestartTimeout);
    }

    [Theory]
    [InlineData("", "1,5,15")]
    [InlineData("2", "2")]
    [InlineData("1,1,1", "1,1,1")]
    [InlineData("1,5,15,30", "1,5,15,30")]
    [InlineData("1,2,3,4,5", "1,2,3,4,5")]
    public void Options_BoundFromResilienceSection_OverridesDefaults(string configured, string expected)
    {
        // Arrange
        var values = new Dictionary<string, string?>
        {
            ["Resilience:KillSwitchActivationThreshold"] = "20",
            ["Resilience:KillSwitchTripThreshold"] = "0.5",
            ["Resilience:KillSwitchRestartTimeout"] = "00:03:00",
        };
        var items = configured.Length == 0 ? [] : configured.Split(',');
        for (var i = 0; i < items.Length; i++)
        {
            values[$"Resilience:RetryIntervals:{i}"] = TimeSpan.FromSeconds(int.Parse(items[i])).ToString();
        }

        var config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        using var provider = new ServiceCollection()
            .Configure<ConsumerResilienceOptions>(config.GetSection("Resilience"))
            .BuildServiceProvider();

        // Act
        var options = provider.GetRequiredService<IOptions<ConsumerResilienceOptions>>().Value;

        // Assert
        Assert.Equal(expected.Split(',').Select(x => TimeSpan.FromSeconds(int.Parse(x))), options.EffectiveRetryIntervals);
        Assert.Equal(20, options.KillSwitchActivationThreshold);
        Assert.Equal(0.5, options.KillSwitchTripThreshold);
        Assert.Equal(TimeSpan.FromMinutes(3), options.KillSwitchRestartTimeout);
    }

    private sealed class CapturingLogger : ILogger
    {
        private readonly List<string> _messages = [];

        public IReadOnlyList<string> Messages
        {
            get { lock (_messages) { return [.. _messages]; } }
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            lock (_messages) { _messages.Add(formatter(state, exception)); }
        }
    }

    private sealed class CapturingLoggerFactory(ILogger logger) : ILoggerFactory
    {
        public ILogger CreateLogger(string categoryName) => logger;

        public void AddProvider(ILoggerProvider provider)
        {
        }

        public void Dispose()
        {
        }
    }
}
