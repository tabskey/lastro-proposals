using Microsoft.Extensions.Options;

using Proposals.Api.Domain;

namespace Proposals.Api.Infrastructure.Bureau;

public sealed class FakeBureauScoreProvider(IOptions<BureauOptions> options) : IScoreProvider
{
    public Task<int> GetScoreAsync(ScoreRequest request, CancellationToken ct)
    {
        var score = options.Value.DemoScores.TryGetValue(request.Cpf, out var fixedScore)
            ? fixedScore
            : IncomeAgeScore.Calculate(
                request.MonthlyIncome,
                request.BirthDate,
                request.ReferenceDate);
        return Task.FromResult(score);
    }
}
