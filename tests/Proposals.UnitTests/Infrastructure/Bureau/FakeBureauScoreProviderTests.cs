using Microsoft.Extensions.Options;

using Proposals.Api.Domain;
using Proposals.Api.Infrastructure.Bureau;

namespace Proposals.UnitTests.Infrastructure.Bureau;

public class FakeBureauScoreProviderTests
{
    private static readonly DateOnly Ref = new(2026, 12, 7);

    private static FakeBureauScoreProvider Create()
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
        return new FakeBureauScoreProvider(options);
    }

    [Theory]
    [InlineData("00000008095", 80)]
    [InlineData("00000035068", 350)]
    [InlineData("00000082066", 820)]
    public async Task GetScoreAsync_DemoCpf_ReturnsFixedScoreIgnoringFormula(string cpf, int expected)
    {
        // Arrange
        var sut = Create();
        var request = new ScoreRequest(cpf, new DateOnly(1950, 1, 1), 100000m, Ref);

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
        var request = new ScoreRequest("52998224725", birth, 4000m, Ref);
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
        var sut = Create();
        var request = new ScoreRequest("52998224725", new DateOnly(2000, 12, 8), 0m, new DateOnly(2025, 12, 7));

        // Act
        var result = await sut.GetScoreAsync(request, CancellationToken.None);

        // Assert
        Assert.Equal(50, result);
    }

    [Fact]
    public async Task GetScoreAsync_OnBirthday_UsesOlderAgeBand()
    {
        // Arrange
        var sut = Create();
        var request = new ScoreRequest("52998224725", new DateOnly(2000, 12, 8), 0m, new DateOnly(2025, 12, 8));

        // Act
        var result = await sut.GetScoreAsync(request, CancellationToken.None);

        // Assert
        Assert.Equal(150, result);
    }

    [Fact]
    public async Task GetScoreAsync_ReferenceDate_DeterminesAgeBand()
    {
        // Arrange
        var sut = Create();
        var request = new ScoreRequest("52998224725", new DateOnly(2000, 12, 10), 0m, new DateOnly(2025, 12, 9));

        // Act
        var result = await sut.GetScoreAsync(request, CancellationToken.None);

        // Assert (age 24 at the reference date, even though today is past the 25th birthday)
        Assert.Equal(50, result);
    }

    [Fact]
    public async Task GetScoreAsync_ReferenceDatesAroundBirthday_GiveDifferentScores()
    {
        // Arrange
        var sut = Create();
        var birth = new DateOnly(2000, 12, 10);
        var day24 = new ScoreRequest("52998224725", birth, 0m, new DateOnly(2025, 12, 9));
        var day25 = new ScoreRequest("52998224725", birth, 0m, new DateOnly(2025, 12, 10));

        // Act
        var before = await sut.GetScoreAsync(day24, CancellationToken.None);
        var after = await sut.GetScoreAsync(day25, CancellationToken.None);

        // Assert
        Assert.Equal(50, before);
        Assert.Equal(150, after);
    }

    [Fact]
    public async Task GetScoreAsync_SameRequestCalledTwice_ReturnsSameScore()
    {
        // Arrange
        var sut = Create();
        var request = new ScoreRequest("52998224725", new DateOnly(2000, 12, 10), 0m, new DateOnly(2025, 12, 9));

        // Act
        var first = await sut.GetScoreAsync(request, CancellationToken.None);
        var second = await sut.GetScoreAsync(request, CancellationToken.None);

        // Assert
        Assert.Equal(first, second);
    }
}
