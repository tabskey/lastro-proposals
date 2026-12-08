
using MassTransit;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;

using NSubstitute;

using Proposals.Api.Domain;
using Proposals.UnitTests.Infrastructure.Security;

namespace Proposals.UnitTests.Api;

public sealed class ProposalsApiFactory : WebApplicationFactory<Program>
{
    private readonly string _keyPath = Path.Combine(Path.GetTempPath(), $"lastro-test-{Guid.NewGuid():N}.pem");
    private readonly RsaSecurityKey _signingKey = TestKeys.NewKey();

    public IProposalRepository Repository { get; } = Substitute.For<IProposalRepository>();

    public ProposalsApiFactory() =>
        File.WriteAllText(_keyPath, _signingKey.Rsa.ExportSubjectPublicKeyInfoPem());

    public string IssueToken(Guid customerId) => TestKeys.Mint(_signingKey, customerId);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("RabbitMq:Host", "rabbit.invalid");
        builder.UseSetting("RabbitMq:Username", "guest");
        builder.UseSetting("RabbitMq:Password", "guest");
        builder.UseSetting("Bureau:Provider", "Fake");
        builder.UseSetting("ConnectionStrings:Proposals",
            "Server=127.0.0.1,1;Database=x;User Id=x;Password=x;Connect Timeout=1;TrustServerCertificate=True");
        builder.UseSetting("Jwt:PublicKeyPath", _keyPath);
        builder.ConfigureTestServices(services =>
        {
            services.AddScoped(_ => Repository);
            services.AddMassTransitTestHarness();
            services.Configure<HealthCheckServiceOptions>(o => o.Registrations.Clear());
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && File.Exists(_keyPath)) File.Delete(_keyPath);
    }
}
