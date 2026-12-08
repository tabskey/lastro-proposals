namespace Proposals.Api.Domain;

public static class IncomeAgeScore
{
    public static int Calculate(decimal monthlyIncome, DateOnly birthDate, DateOnly today)
    {
        var age = today.Year - birthDate.Year;
        if (birthDate.AddYears(age) > today)
        {
            age--;
        }

        if (age < 18)
        {
            throw new ArgumentOutOfRangeException(nameof(birthDate), "Applicant must be at least 18 years old.");
        }

        var ageScore = age switch
        {
            < 25 => 50,
            < 35 => 150,
            < 60 => 300,
            _ => 200,
        };

        // Floor keeps the income part conservative (decimal only, never double).
        var incomeScore = (int)decimal.Floor(Math.Clamp(monthlyIncome / 20m, 0m, 700m));

        return Math.Min(incomeScore + ageScore, 1000);
    }
}
