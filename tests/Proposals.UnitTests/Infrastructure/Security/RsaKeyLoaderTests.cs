using System.Security.Cryptography;

using Microsoft.IdentityModel.Tokens;

using Proposals.Api.Infrastructure.Security;

namespace Proposals.UnitTests.Infrastructure.Security;

public sealed class RsaKeyLoaderTests : IDisposable
{
    private readonly List<string> _files = [];

    private string Write(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), $"lastro-test-{Guid.NewGuid():N}.pem");
        File.WriteAllText(path, content);
        _files.Add(path);
        return path;
    }

    public void Dispose() => _files.ForEach(File.Delete);

    [Fact]
    public void LoadPublic_ValidPublicPem_ReturnsPublicOnlyKeyWithThumbprintKid()
    {
        // Arrange
        using var rsa = RSA.Create(2048);
        var path = Write(rsa.ExportSubjectPublicKeyInfoPem());
        var expectedKid = Base64UrlEncoder.Encode(new RsaSecurityKey(rsa).ComputeJwkThumbprint());

        // Act
        var key = RsaKeyLoader.LoadPublic(path);

        // Assert
        Assert.Equal(2048, key.KeySize);
        Assert.Equal(PrivateKeyStatus.DoesNotExist, key.PrivateKeyStatus);
        Assert.Equal(expectedKid, key.KeyId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void LoadPublic_BlankPath_Throws(string? path)
    {
        // Arrange
        // Act
        var act = () => RsaKeyLoader.LoadPublic(path);

        // Assert
        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void LoadPublic_MissingFile_Throws()
    {
        // Arrange
        var path = Path.Combine(Path.GetTempPath(), $"nope-{Guid.NewGuid():N}.pem");

        // Act
        var act = () => RsaKeyLoader.LoadPublic(path);

        // Assert
        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void LoadPublic_GarbagePem_ThrowsWithoutLeakingContent()
    {
        // Arrange
        const string secret = "SUPER-SECRET-GARBAGE-CONTENT";
        var path = Write(secret);

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => RsaKeyLoader.LoadPublic(path));

        // Assert
        Assert.DoesNotContain(secret, ex.ToString());
    }

    [Fact]
    public void LoadPublic_Key1024Bits_Throws()
    {
        // Arrange
        using var rsa = RSA.Create(1024);
        var path = Write(rsa.ExportSubjectPublicKeyInfoPem());

        // Act
        var act = () => RsaKeyLoader.LoadPublic(path);

        // Assert
        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void LoadPublic_PrivateKeyPem_ThrowsWithoutLeakingKeyMaterial()
    {
        // Arrange
        using var rsa = RSA.Create(2048);
        var pem = rsa.ExportPkcs8PrivateKeyPem();
        var path = Write(pem);

        // Act
        var ex = Assert.Throws<InvalidOperationException>(() => RsaKeyLoader.LoadPublic(path));

        // Assert
        Assert.DoesNotContain(pem.Split('\n')[1], ex.ToString());
    }
}
