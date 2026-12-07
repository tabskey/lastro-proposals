using Proposals.Api.Domain;

namespace Proposals.Api.Infrastructure.Bureau;

public static class BureauServiceCollectionExtensions
{
    public static IServiceCollection AddBureau(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("Bureau");
        var provider = section[nameof(BureauOptions.Provider)];
        if (!string.Equals(provider, "Fake", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invalid Bureau:Provider. Supported values: Fake.");

        services.Configure<BureauOptions>(section);
        services.AddSingleton<IScoreProvider, FakeBureauScoreProvider>();
        return services;
    }
}
