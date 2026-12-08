namespace Proposals.Api.Infrastructure.Security;

public class JwtValidationOptions
{
    public string? PublicKeyPath { get; set; }

    public string Issuer { get; set; } = "lastro-customers";

    public string Audience { get; set; } = "lastro";
}
