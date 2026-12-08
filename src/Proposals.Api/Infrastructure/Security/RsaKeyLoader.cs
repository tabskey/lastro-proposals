using System.Security.Cryptography;

using Microsoft.IdentityModel.Tokens;

namespace Proposals.Api.Infrastructure.Security;

public static class RsaKeyLoader
{
    public static RsaSecurityKey LoadPublic(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException("Jwt:PublicKeyPath is not configured");
        }

        if (!File.Exists(path))
        {
            throw new InvalidOperationException("Jwt:PublicKeyPath does not point to an existing file");
        }

        var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            rsa.Dispose();
            // Not chained: the inner message could echo key material.
            throw new InvalidOperationException("Jwt:PublicKeyPath file is not a valid PEM public key");
        }

        // A private key must never be deployed here: if private params can be exported, reject.
        if (HasPrivateParameters(rsa))
        {
            rsa.Dispose();
            throw new InvalidOperationException("Jwt:PublicKeyPath must hold a public key, not a private key");
        }

        if (rsa.KeySize < 2048)
        {
            rsa.Dispose();
            throw new InvalidOperationException("Jwt:PublicKeyPath key must be at least 2048 bits.");
        }

        // Built from the public parameters so PrivateKeyStatus is DoesNotExist.
        var key = new RsaSecurityKey(rsa.ExportParameters(false));
        rsa.Dispose();
        key.KeyId = Base64UrlEncoder.Encode(key.ComputeJwkThumbprint());
        return key;
    }

    private static bool HasPrivateParameters(RSA rsa)
    {
        try
        {
            _ = rsa.ExportParameters(true);
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}
