namespace Proposals.Api.Infrastructure.Bureau;

public sealed class BureauOptions
{
    public string Provider { get; set; } = "";
    public Dictionary<string, int> DemoScores { get; set; } = new();
}
