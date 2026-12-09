namespace Proposals.Api.Domain;

public sealed record ScoreRequest(string Cpf, DateOnly BirthDate, decimal MonthlyIncome, DateOnly ReferenceDate)
{
    // LGPD: only the last 2 CPF digits; birth date and income omitted.
    public override string ToString() =>
        $"ScoreRequest {{ Cpf = ***.***.***-{(Cpf.Length >= 2 ? Cpf[^2..] : "**")} }}";
}

public interface IScoreProvider
{
    Task<int> GetScoreAsync(ScoreRequest request, CancellationToken ct);
}
