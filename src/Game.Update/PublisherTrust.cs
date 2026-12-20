using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace Kunio.Game.Update;

/// <summary>Local public keys are provisioned independently of the mirror. No network package can add one.</summary>
public static class PublisherTrust
{
    public const string DirectoryName = "trusted-publishers";
    private const string Algorithm = "ecdsa-p256";

    public static string Fingerprint(ECDsa key)
    {
        if (key.ExportParameters(false).Curve.Oid.Value != ECCurve.NamedCurves.nistP256.Oid.Value)
            throw new CryptographicException("Expected a P-256 publisher key.");
        return PackageManifest.Hex(SHA256.HashData(key.ExportSubjectPublicKeyInfo()));
    }

    private static PackageManifest With(PackageManifest m, params string[] signatures) =>
        new(m.Component, m.Version, m.Protocol, m.Simulation, m.Platform, m.Entry, m.Files, signatures);

    public static PackageManifest Sign(PackageManifest m, ECDsa key)
    {
        string id = Fingerprint(key);
        byte[] signature = key.SignData(With(m).ToBytes(), HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return With(m, JsonSerializer.Serialize(new { key = id, alg = Algorithm, sig = Convert.ToBase64String(signature) }));
    }

    public static bool Allows(string root, PackageManifest m)
    {
        if (m.Signatures.Count != 1) return false;
        try
        {
            using var doc = JsonDocument.Parse(m.Signatures[0]);
            JsonElement s = doc.RootElement;
            if (!s.TryGetProperty("key", out var id) || id.GetString() is not string hex || hex.Length != 64 ||
                !s.TryGetProperty("alg", out var alg) || alg.GetString() != Algorithm ||
                !s.TryGetProperty("sig", out var sig) || sig.GetString() is not string text || text.Length != 88)
                return false;
            int fields = 0;
            foreach (var _ in s.EnumerateObject()) fields++;
            if (fields != 3 || PackageManifest.Hex(Convert.FromHexString(hex)) != hex) return false;
            string file = Path.Combine(root, DirectoryName, hex + ".pem");
            if (!File.Exists(file) || new FileInfo(file).Length > 4096) return false;
            using var key = ECDsa.Create();
            string pem = File.ReadAllText(file).Trim();
            if (!pem.StartsWith("-----BEGIN PUBLIC KEY-----", StringComparison.Ordinal)) return false;
            key.ImportFromPem(pem);
            return Fingerprint(key) == hex && key.VerifyData(With(m).ToBytes(), Convert.FromBase64String(text),
                HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException
            or FormatException or JsonException or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }
}
