using Proposals.Api.Domain;

namespace Proposals.UnitTests.Domain;

public class IncomeAgeScoreTests
{
    private static readonly DateOnly Today = new(2026, 12, 7);

    private static DateOnly BornYearsAgo(int years) => Today.AddYears(-years);

    [Theory]
    [InlineData(18, 50)]
    [InlineData(24, 50)]
    [InlineData(25, 150)]
    [InlineData(34, 150)]
    [InlineData(35, 300)]
    [InlineData(59, 300)]
    [InlineData(60, 200)]
    public void Calculate_AgeAtBandEdge_ReturnsAgeScoreOnly(int age, int expected)
    {
        // Arrange
        var birthDate = BornYearsAgo(age);

        // Act
        var result = IncomeAgeScore.Calculate(0m, birthDate, Today);

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact]
    public void Calculate_Age17_ThrowsArgumentOutOfRangeException()
    {
        // Arrange
        var birthDate = BornYearsAgo(17);

        // Act
        Action act = () => IncomeAgeScore.Calculate(0m, birthDate, Today);

        // Assert
        Assert.Throws<ArgumentOutOfRangeException>(act);
    }

    [Fact]
    public void Calculate_BirthdayIsToday_CountsAsAge18()
    {
        // Arrange
        var birthDate = new DateOnly(2008, 12, 7);

        // Act
        var result = IncomeAgeScore.Calculate(0m, birthDate, Today);

        // Assert
        Assert.Equal(50, result);
    }

    [Fact]
    public void Calculate_BirthdayIsTomorrow_StillAge17AndThrows()
    {
        // Arrange
        var birthDate = new DateOnly(2008, 12, 8);

        // Act
        Action act = () => IncomeAgeScore.Calculate(0m, birthDate, Today);

        // Assert
        Assert.Throws<ArgumentOutOfRangeException>(act);
    }

    public static TheoryData<decimal, int> IncomeCases => new()
    {
        { 0m, 0 },
        { -1m, 0 },
        { -5000m, 0 },
        { 19.99m, 0 },
        { 20m, 1 },
        { 14000m, 700 },
        { 20000m, 700 },
    };

    [Theory]
    [MemberData(nameof(IncomeCases))]
    public void Calculate_IncomeEdges_ReturnsClampedIncomeScore(decimal income, int expectedIncomeScore)
    {
        // Arrange
        var birthDate = BornYearsAgo(18); // age score 50

        // Act
        var result = IncomeAgeScore.Calculate(income, birthDate, Today);

        // Assert
        Assert.Equal(expectedIncomeScore + 50, result);
    }

    public static TheoryData<decimal, int> RoundingCases => new()
    {
        { 4019.00m, 500 },
        { 4020.00m, 501 },
    };

    [Theory]
    [MemberData(nameof(RoundingCases))]
    public void Calculate_IncomeAtRoundingEdgeAge40_TruncatesConservatively(decimal income, int expected)
    {
        // Arrange
        var birthDate = BornYearsAgo(40); // age score 300

        // Act
        var result = IncomeAgeScore.Calculate(income, birthDate, Today);

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact]
    public void Calculate_RoundingEdgeScores_FallInDifferentCreditPolicyBands()
    {
        // Arrange
        var birthDate = BornYearsAgo(40);

        // Act
        var below = CreditPolicy.Evaluate(IncomeAgeScore.Calculate(4019.00m, birthDate, Today));
        var above = CreditPolicy.Evaluate(IncomeAgeScore.Calculate(4020.00m, birthDate, Today));

        // Assert
        Assert.Equal(1, below.MaxCards);
        Assert.Equal(2, above.MaxCards);
    }

    [Fact]
    public void Calculate_MaxIncomeAge35_Returns1000()
    {
        // Arrange
        var birthDate = BornYearsAgo(35);

        // Act
        var result = IncomeAgeScore.Calculate(14000m, birthDate, Today);

        // Assert
        Assert.Equal(1000, result);
    }

    [Fact]
    public void Calculate_HugeIncomeAge35_CapsAt1000()
    {
        // Arrange
        var birthDate = BornYearsAgo(35);

        // Act
        var result = IncomeAgeScore.Calculate(1_000_000m, birthDate, Today);

        // Assert
        Assert.Equal(1000, result);
    }
}
