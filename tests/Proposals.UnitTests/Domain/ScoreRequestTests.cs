using Proposals.Api.Domain;

namespace Proposals.UnitTests.Domain;

public class ScoreRequestTests
{
    [Fact]
    public void ToString_WithCpf_ShowsOnlyMaskedCpf()
    {
        // Arrange
        var request = new ScoreRequest("52998224725", new DateOnly(1990, 3, 15), 7345.67m, new DateOnly(2026, 3, 10));

        // Act
        var text = request.ToString();

        // Assert
        Assert.Contains("***.***.***-25", text);
        Assert.DoesNotContain("52998224725", text);
        Assert.DoesNotContain("529982247", text);
        Assert.DoesNotContain("7345", text);
        Assert.DoesNotContain("1990", text);
    }
}
