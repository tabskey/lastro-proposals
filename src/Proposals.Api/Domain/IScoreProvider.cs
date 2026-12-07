namespace Proposals.Api.Domain;

public sealed record ScoreRequest(string Cpf, DateOnly BirthDate, decimal MonthlyIncome);

public interface IScoreProvider
{
    Task<int> GetScoreAsync(ScoreRequest request, CancellationToken ct);
}
