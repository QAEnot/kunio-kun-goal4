using System.Security.Cryptography;
using Kunio.Game.Update;

namespace Kunio.Game.Update.Tests;

public sealed class PublisherTrustTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("kunio-publisher-").FullName;
    public void Dispose() => Directory.Delete(_root, true);

    private static PackageManifest Sample(string version, params string[] signatures) =>
        new("client", version, 9, 2, "windows-x64", "game.exe",
            new[] { new PackageFile("game.exe", 0, SHA256.HashData(Array.Empty<byte>())) }, signatures);

    [Fact]
    public void RequiresLocalKeyAndUnchangedContents()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var unsigned = Sample("1.0");
        var signed = PackageManifest.Parse(PublisherTrust.Sign(unsigned, key).ToBytes());
        Assert.False(PublisherTrust.Allows(_root, unsigned));
        Assert.False(PublisherTrust.Allows(_root, signed));
        string dir = Directory.CreateDirectory(Path.Combine(_root, PublisherTrust.DirectoryName)).FullName;
        string file = Path.Combine(dir, PublisherTrust.Fingerprint(key) + ".pem");
        File.WriteAllText(file, other.ExportSubjectPublicKeyInfoPem());
        Assert.False(PublisherTrust.Allows(_root, signed));
        File.WriteAllText(file, key.ExportSubjectPublicKeyInfoPem());
        Assert.True(PublisherTrust.Allows(_root, signed));
        Assert.False(PublisherTrust.Allows(_root, Sample("1.1", signed.Signatures.Single())));
        Assert.False(PublisherTrust.Allows(_root, PublisherTrust.Sign(unsigned, other)));
        File.Delete(file);
        Assert.False(PublisherTrust.Allows(_root, signed));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"key\":42}")]
    [InlineData("{\"key\":\"../invalid\",\"alg\":\"ecdsa-p256\",\"sig\":\"?\"}")]
    public void InvalidSignatureIsRefused(string signature) =>
        Assert.False(PublisherTrust.Allows(_root, Sample("1.0", signature)));
}
