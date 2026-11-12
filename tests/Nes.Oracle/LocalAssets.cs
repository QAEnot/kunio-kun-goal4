namespace Kunio.Nes.Oracle;

/// <summary>
/// Locates private local inputs (ROM, traces). They are git-ignored and never
/// shipped; tests that need them are skipped when they are absent.
/// Override the ROM path with the KUNIO_ROM environment variable.
/// </summary>
public static class LocalAssets
{
    public const string DefaultRomRelativePath = "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes";

    private static readonly Lazy<NesRomImage?> CachedRom = new(LoadRom);

    public static string RepositoryRoot { get; } = FindRepositoryRoot();

    public static string RomPath =>
        Environment.GetEnvironmentVariable("KUNIO_ROM") is { Length: > 0 } env
            ? env
            : Path.Combine(RepositoryRoot, DefaultRomRelativePath);

    public static string TracesDirectory => Path.Combine(RepositoryRoot, "research", "traces");

    /// <summary>Suffix of the controller log written next to a capture by capture.lua.</summary>
    public const string InputLogSuffix = ".input.csv";

    /// <summary>
    /// Capture CSVs in <see cref="TracesDirectory"/>, sorted by path. Synthetic
    /// fixtures and capture.lua sidecars (input logs) are excluded.
    /// </summary>
    public static IEnumerable<string> TraceFiles()
    {
        if (!Directory.Exists(TracesDirectory)) yield break;
        foreach (string path in Directory.EnumerateFiles(TracesDirectory, "*.csv").OrderBy(p => p, StringComparer.Ordinal))
        {
            string name = Path.GetFileName(path);
            if (name.StartsWith("synthetic", StringComparison.Ordinal)) continue;
            if (name.EndsWith(InputLogSuffix, StringComparison.Ordinal)) continue;
            if (name.EndsWith(".ports.csv", StringComparison.Ordinal)) continue;
            yield return path;
        }
    }

    /// <summary>The verified ROM, or null when absent or not the expected release.</summary>
    public static NesRomImage? Rom => CachedRom.Value;

    public static string MissingRomReason =>
        $"Private ROM not available or SHA-256 differs (expected {NesRomImage.ExpectedSha256} at {RomPath}).";

    private static NesRomImage? LoadRom()
    {
        if (!File.Exists(RomPath))
        {
            return null;
        }

        NesRomImage rom = NesRomImage.Load(RomPath);
        return rom.Sha256 == NesRomImage.ExpectedSha256 ? rom : null;
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Kunio.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return Directory.GetCurrentDirectory();
    }
}
