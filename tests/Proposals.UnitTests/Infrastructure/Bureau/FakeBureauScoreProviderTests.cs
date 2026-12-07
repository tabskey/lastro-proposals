using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using Proposals.Api.Domain;
using Proposals.Api.Infrastructure.Bureau;

namespace Proposals.UnitTests.Infrastructure.Bureau;

public class FakeBureauScoreProviderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    private static FakeBureauScoreProvider Create(DateTimeOffset? now = null)
    {
        var options = Options.Create(new BureauOptions
        {
            Provider = "Fake",
            DemoScores = new()
            {
                ["00000008095"] = 80,
                ["00000035068"] = 350,
                ["00000082066"] = 820,
            },
        });
        var time = new FakeTimeProvider(now ?? Now);
        return new FakeBureauScoreProvider(options, time);
    }

    [Theory]
    [InlineData("00000008095", 80)]
    [InlineData("00000035068", 350)]
    [InlineData("00000082066", 820)]
    public async Task GetScoreAsync_DemoCpf_ReturnsFixedScoreIgnoringFormula(string cpf, int expected)
    {
        // Arrange
        var sut = Create();
        var request = new ScoreRequest(cpf, new DateOnly(1950, 1, 1), 100000m);

        // Act
        var result = await sut.GetScoreAsync(request, CancellationToken.None);

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task GetScoreAsync_NonDemoCpf_ReturnsFormulaScore()
    {
        // Arrange
        var sut = Create();
        var birth = new DateOnly(1990, 1, 1);
        var request = new ScoreRequest("52998224725", birth, 4000m);
        var expected = IncomeAgeScore.Calculate(4000m, birth, new DateOnly(2026, 12, 7));

        // Act
        var result = await sut.GetScoreAsync(request, CancellationToken.None);

        // Assert
        Assert.Equal(expected, result);
        Assert.Equal(200 + 300, result);
    }

    [Fact]
    public async Task GetScoreAsync_DayBeforeBirthday_UsesYoungerAgeBand()
    {
        // Arrange
        var sut = Create(new DateTimeOffset(2025, 12, 7, 12, 0, 0, TimeSpan.Zero));
        var request = new ScoreRequest("52998224725", new DateOnly(2000, 12, 8), 0m);

        // Act
        var result = await sut.GetScoreAsync(request, CancellationToken.None);

        // Assert
        Assert.Equal(50, result);
    }

    [Fact]
    public async Task GetScoreAsync_OnBirthday_UsesOlderAgeBand()
    {
        // Arrange
        var sut = Create(new DateTimeOffset(2025, 12, 8, 12, 0, 0, TimeSpan.Zero));
        var request = new ScoreRequest("52998224725", new DateOnly(2000, 12, 8), 0m);

        // Act
        var result = await sut.GetScoreAsync(request, CancellationToken.None);

        // Assert
        Assert.Equal(150, result);
    }
}
