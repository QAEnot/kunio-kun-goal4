using System.Security.Cryptography;
using System.Text;
using Kunio.Game.Update;

namespace Kunio.Game.Update.Tests;

/// <summary>E30.f: manifest.json of a release component (docs/UPDATES.md §3).</summary>
public sealed class PackageManifestTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "kunio-manifest-" + Guid.NewGuid().ToString("N"));

    public PackageManifestTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, true);

    private static PackageFile File0(string path, string text) =>
        new(path, Encoding.UTF8.GetByteCount(text), SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static PackageManifest Sample(IEnumerable<string>? signatures = null) =>
        new(PackageManifest.Client, "0.1.1", 8, 1, "windows-x64", "Kunio.exe",
            new[] { File0("Kunio.exe", "exe"), File0("data_Kunio.Client_windows_x86_64/Kunio.Game.Core.dll", "core") }, signatures);

    private static string Json(string files = "[ { \"path\": \"Kunio.exe\", \"size\": 3, \"sha256\": \"" + Zero + "\" } ]",
        string extra = "") =>
        "{ \"format\": 1, \"component\": \"client\", \"version\": \"0.1.1\", \"protocol\": 8, \"simulation\": 1, " +
        "\"platform\": \"windows-x64\", \"entry\": \"Kunio.exe\", \"files\": " + files + ", \"signatures\": []" + extra + " }";

    private const string Zero = "0000000000000000000000000000000000000000000000000000000000000000";

    private static string? Error(string json) =>
        PackageManifest.TryParse(Encoding.UTF8.GetBytes(json), out _, out string? error) ? null : error;

    [Fact]
    public void PackageManifest_RoundTripsByteForByte()
    {
        PackageManifest m = Sample(new[] { "{ \"key\": \"k1\", \"alg\": \"ecdsa-p256\", \"sig\": \"AAAA\" }" });
        byte[] bytes = m.ToBytes();
        PackageManifest back = PackageManifest.Parse(bytes);
        Assert.Equal(bytes, back.ToBytes());
        Assert.Equal(m.Sha256Hex, back.Sha256Hex);
        Assert.Equal(PackageManifest.Hex(SHA256.HashData(bytes)), back.Sha256Hex);
        Assert.Equal("client", back.Component);
        Assert.Equal("0.1.1", back.Version);
        Assert.Equal(8, back.Protocol);
        Assert.Equal(1, back.Simulation);
        Assert.Equal("windows-x64", back.Platform);
        Assert.Equal("Kunio.exe", back.Entry);
        Assert.Equal(2, back.Files.Count);
        Assert.Equal(m.Files[1].Sha256Hex, back.Files[1].Sha256Hex);
        Assert.Equal("{\"key\":\"k1\",\"alg\":\"ecdsa-p256\",\"sig\":\"AAAA\"}", Assert.Single(back.Signatures));
        string text = Encoding.UTF8.GetString(bytes);
        Assert.DoesNotContain("\r", text);
        Assert.StartsWith("{\n  \"format\": 1,\n", text);
    }

    [Fact]
    public void PackageManifest_ParsesTheDesignExampleShape()
    {
        PackageManifest m = PackageManifest.Parse(Encoding.UTF8.GetBytes(Json()));
        Assert.Empty(m.Signatures);
        Assert.Equal(3, m.Files[0].Size);
        Assert.Equal(PackageManifest.Hex(SHA256.HashData(Encoding.UTF8.GetBytes(Json()))), m.Sha256Hex);   // the parsed bytes' hash
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("a/../x")]
    [InlineData("./x")]
    [InlineData("/x")]
    [InlineData("a//x")]
    [InlineData("a/")]
    [InlineData("a\\x")]
    [InlineData("C:/x")]
    [InlineData("x.")]
    [InlineData("con")]
    [InlineData("Nul.txt")]
    [InlineData("a/COM1.dll")]
    [InlineData("a b")]
    [InlineData("ж")]
    [InlineData("")]
    public void PackageManifest_RejectsBadPaths(string path)
    {
        Assert.False(PackagePaths.Valid(path));
        string files = "[ { \"path\": \"" + path.Replace("\\", "\\\\") + "\", \"size\": 3, \"sha256\": \"" + Zero + "\" }, " +
            "{ \"path\": \"Kunio.exe\", \"size\": 3, \"sha256\": \"" + Zero + "\" } ]";
        Assert.NotNull(Error(Json(files)));
    }

    [Theory]
    [InlineData("Kunio.exe")]
    [InlineData("data_Kunio.Client_windows_x86_64/Microsoft.CSharp.dll")]
    [InlineData("linux/Kunio.Game.Server")]
    [InlineData("a/b-c_d+e.1")]
    [InlineData("console.txt")]
    public void PackageManifest_AcceptsReleasePaths(string path) => Assert.True(PackagePaths.Valid(path));

    [Fact]
    public void PackageManifest_RejectsClashingPaths()
    {
        Assert.NotNull(PackagePaths.Clash(new[] { "Kunio.exe", "kunio.EXE" }));
        Assert.NotNull(PackagePaths.Clash(new[] { "a", "A/b" }));
        Assert.Null(PackagePaths.Clash(new[] { "a/b", "a/c", "ab" }));
        string f = "{ \"path\": \"Kunio.exe\", \"size\": 3, \"sha256\": \"" + Zero + "\" }";
        Assert.NotNull(Error(Json("[ " + f + ", " + f + " ]")));
    }

    [Theory]
    [InlineData("{ \"format\": 2 }", "format 2 (and missing properties)")]
    [InlineData("[]", "not an object")]
    [InlineData("", "empty")]
    public void PackageManifest_RejectsNonManifests(string json, string why)
    {
        Assert.False(string.IsNullOrEmpty(why));
        Assert.NotNull(Error(json));
    }

    [Fact]
    public void PackageManifest_ParsesStrictly()
    {
        Assert.Null(Error(Json()));
        Assert.Contains("unknown", Error(Json(extra: ", \"extra\": 1")));
        Assert.Contains("duplicate", Error(Json(extra: ", \"entry\": \"Kunio.exe\"")));
        Assert.Contains("missing", Error(Json().Replace("\"simulation\": 1, ", "")));
        Assert.NotNull(Error(Json().Replace("\"format\": 1", "\"format\": 2")));
        Assert.NotNull(Error(Json().Replace("\"protocol\": 8", "\"protocol\": 8.0")));
        Assert.NotNull(Error(Json().Replace("\"protocol\": 8", "\"protocol\": 70000")));
        Assert.NotNull(Error(Json().Replace("\"protocol\": 8", "\"protocol\": \"8\"")));
        Assert.NotNull(Error(Json().Replace("\"size\": 3", "\"size\": -1")));
        Assert.NotNull(Error(Json().Replace("\"size\": 3", "\"size\": 3e0")));
        Assert.NotNull(Error(Json().Replace(Zero, Zero.ToUpperInvariant().Replace('0', 'A'))));
        Assert.NotNull(Error(Json().Replace(Zero, Zero.Substring(2))));
        Assert.NotNull(Error(Json().Replace("\"entry\": \"Kunio.exe\"", "\"entry\": \"Other.exe\"")));
        Assert.NotNull(Error(Json().Replace("\"version\": \"0.1.1\"", "\"version\": \"..\"")));
        Assert.NotNull(Error(Json().Replace("\"version\": \"0.1.1\"", "\"version\": \"0.1/1\"")));
        Assert.NotNull(Error(Json().Replace("\"component\": \"client\"", "\"component\": \"Client\"")));
        Assert.NotNull(Error(Json(files: "[]")));
        Assert.NotNull(Error(Json().Replace("\"signatures\": []", "\"signatures\": [ 1 ]")));
        Assert.NotNull(Error(Json().Replace("\"signatures\": []", "\"signatures\": {}")));
        Assert.NotNull(Error(Json() + " // comment"));
        Assert.NotNull(Error(Json().Replace("\"signatures\": []", "\"signatures\": [],")));
        Assert.NotNull(Error("\uFEFF" + Json()));
        Assert.NotNull(Error(Json(files: "[ { \"path\": \"manifest.json\", \"size\": 3, \"sha256\": \"" + Zero + "\" } ]")));
    }

    [Fact]
    public void PackageManifest_NamesItsFile()
    {
        Assert.Equal("manifest.json", PackageManifest.FileName(PackageManifest.Client));
        Assert.Equal("manifest.editor.json", PackageManifest.FileName(PackageManifest.Editor));
        Assert.Equal("manifest.server-linux-x64.json", PackageManifest.FileName(PackageManifest.ServerLinuxX64));
        Assert.True(PackageManifest.IsManifestFileName("manifest.server-windows-x64.json"));
        Assert.False(PackageManifest.IsManifestFileName("packs/classic/manifest.json"));
        Assert.False(PackageManifest.IsManifestFileName("Kunio.exe"));
    }

    [Fact]
    public void PackageManifest_VerifiesAFolder()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "data"));
        File.WriteAllText(Path.Combine(_dir, "Kunio.exe"), "exe");
        File.WriteAllText(Path.Combine(_dir, "data", "a.dll"), "aaa");
        File.WriteAllText(Path.Combine(_dir, "data", "b.dll"), "bbb");
        PackageManifest m = PackageManifest.FromFolder(_dir, PackageManifest.Client, "0.1.1", 8, 1, "windows-x64", "Kunio.exe",
            new[] { "data/b.dll", "Kunio.exe", "data/a.dll" });
        Assert.Equal(new[] { "Kunio.exe", "data/a.dll", "data/b.dll" }, m.Files.Select(f => f.Path));
        Assert.Equal(PackageManifest.Hex(SHA256.HashData(Encoding.UTF8.GetBytes("aaa"))), m.Files[1].Sha256Hex);
        Assert.True(m.Verify(_dir).Complete);

        File.WriteAllText(Path.Combine(_dir, "data", "a.dll"), "aab");        // same size, other bytes
        File.WriteAllText(Path.Combine(_dir, "Kunio.exe"), "exe2");           // other size
        File.Delete(Path.Combine(_dir, "data", "b.dll"));
        File.WriteAllText(Path.Combine(_dir, "extra.txt"), "x");              // files beyond the manifest do not matter
        PackageCheck check = m.Verify(_dir);
        Assert.False(check.Complete);
        Assert.Equal(new[] { "data/b.dll" }, check.Missing);
        Assert.Equal(new[] { "Kunio.exe", "data/a.dll" }, check.Wrong);

        File.WriteAllBytes(Path.Combine(_dir, "manifest.json"), m.ToBytes());
        Assert.Equal(m.Sha256Hex, PackageManifest.Load(Path.Combine(_dir, "manifest.json")).Sha256Hex);
    }

    [Fact]
    public void PackageManifest_BuiltOneKeepsTheRules()
    {
        Assert.Throws<ArgumentException>(() => new PackageFile("../x", 1, new byte[32]));
        Assert.Throws<ArgumentException>(() => new PackageManifest("client", "0.1.1", 8, 1, "windows-x64", "Missing.exe",
            new[] { File0("Kunio.exe", "exe") }));
        Assert.Throws<ArgumentException>(() => new PackageManifest("client", "0.1.1", 8, 1, "windows-x64", "Kunio.exe",
            new[] { File0("Kunio.exe", "exe") }, new[] { "[1]" }));
        Assert.Throws<ArgumentException>(() => PackageManifest.FromFolder(_dir, "client", "0.1.1", 8, 1, "windows-x64", "../x",
            new[] { "../x" }));
    }
}
