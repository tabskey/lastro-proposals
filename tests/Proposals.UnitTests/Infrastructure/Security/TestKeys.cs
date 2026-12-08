using System.Security.Claims;
using System.Security.Cryptography;

using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Proposals.UnitTests.Infrastructure.Security;

// Stands in for the customers-side JwtTokenIssuer, which does not exist in this repo.
internal static class TestKeys
{
    public static RsaSecurityKey NewKey(int bits = 2048)
    {
        var key = new RsaSecurityKey(RSA.Create(bits));
        key.KeyId = Base64UrlEncoder.Encode(key.ComputeJwkThumbprint());
        return key;
    }

    public static string Mint(SecurityKey? key, Guid sub, string? type = "JWT", string alg = SecurityAlgorithms.RsaSha256,
        string issuer = "lastro-customers", string audience = "lastro", DateTime? expires = null)
    {
        var d = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Expires = expires ?? DateTime.UtcNow.AddMinutes(15),
            NotBefore = (expires ?? DateTime.UtcNow.AddMinutes(15)).AddMinutes(-30),
            TokenType = type,
            Subject = new ClaimsIdentity([new Claim("sub", sub.ToString())]),
            SigningCredentials = key is null ? null : new SigningCredentials(key, alg),
        };
        return new JsonWebTokenHandler().CreateToken(d);
    }
}
