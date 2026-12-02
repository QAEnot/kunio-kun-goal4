using Kunio.Game.Content;
using Kunio.Game.Content.Packs;

// Builds the classic content pack (docs/CONTENT_PACKS.md) from a verified ROM:
//   dotnet run --project tools/Kunio.PackBuilder -- <rom.nes> <out-dir> [--ranges <data/rom-ranges.json>] [--palette <mesen.pal>]
// --t358 adds font/font.json, the T358 hack's font (E15.b), text/ru.json, text/en.json, its players' names (E14.h.3), and
// audio/t358-music.bin, its music as a sound image (E14.h.5), from the
// developer's T358 ROM (checked by SHA-256).
// --palette adds palette/nes.pal (192 bytes; scripts/Export-MesenPalette.ps1 writes artifacts/palette/mesen.pal).
// The output is derived from the ROM: it is refused inside a git repository unless under its artifacts/ folder.
//   dotnet run --project tools/Kunio.PackBuilder -- --check <pack-dir-or-.kpack>
// --check validates any pack (a mod too): manifest, files, hashes and the content of every file kind, text tables included (E15.a).
if (args.Length == 2 && args[0] == "--check")
{
    try
    {
        ContentPack pack = ContentPack.Load(args[1]);
        Console.WriteLine($"{pack.Manifest.Id}@{pack.Manifest.Version} ({(pack.Manifest.IsBase ? "base" : "mod")}): {pack.Manifest.Files.Count} files valid");
        var builtIn = Kunio.Game.Content.Text.Strings.Create(null);
        foreach ((Kunio.Game.Content.Text.TextTable table, _) in pack.TextFiles)
        {
            int unknown = table.Strings.Keys.Count(k => builtIn.Get(k) == k);
            Console.WriteLine($"  text {table.Language} ({table.Name}): {table.Strings.Count} strings, {unknown} not used by the game");
        }
        foreach (var (glyphs, _) in pack.FontFiles)
            Console.WriteLine($"  font: {glyphs.Count} glyphs");
        return 0;
    }
    catch (Exception e) when (e is IOException or PackValidationException)
    {
        Console.Error.WriteLine(e.Message);
        return 1;
    }
}

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: Kunio.PackBuilder <rom.nes> <out-dir> [--ranges <rom-ranges.json>] [--palette <file.pal>] [--t358 <t358.nes>] | --check <pack>");
    return 2;
}
string romPath = args[0], outDir = Path.GetFullPath(args[1]);
int r = Array.IndexOf(args, "--ranges");
string? rangesPath = r >= 0 && r + 1 < args.Length ? args[r + 1] : null;
int t358Arg = Array.IndexOf(args, "--t358");
string? t358Path = t358Arg >= 0 && t358Arg + 1 < args.Length ? args[t358Arg + 1] : null;
int pal = Array.IndexOf(args, "--palette");
string? palettePath = pal >= 0 && pal + 1 < args.Length ? args[pal + 1] : null;

string? repo = FindRepository(outDir);
if (repo != null && !IsUnder(outDir, Path.Combine(repo, "artifacts")))
{
    Console.Error.WriteLine($"Refusing to write a ROM-derived pack into the repository {repo} outside artifacts/.");
    return 2;
}
rangesPath ??= FindRepository(AppContext.BaseDirectory) is { } root ? Path.Combine(root, "data", "rom-ranges.json") : null;
if (rangesPath is null || !File.Exists(rangesPath))
{
    Console.Error.WriteLine("data/rom-ranges.json not found; pass --ranges <path>.");
    return 2;
}

try
{
    ClassicRomImage rom = ClassicRomImage.Load(romPath);
    IReadOnlyList<PackFileEntry> files = ClassicPackBuilder.Build(rom, File.ReadAllText(rangesPath), outDir,
        palettePath != null ? File.ReadAllBytes(palettePath) : null, t358Path != null ? File.ReadAllBytes(t358Path) : null);
    ResolvedContent check = ContentPack.LoadSet(outDir);
    Console.WriteLine($"Pack written to {outDir}: {string.Join(", ", files.Select(f => $"{f.Path} {f.Size} B"))}");
    Console.WriteLine($"Loads back: {check.PackList}; gameplay hash {check.GameplayHash}");
    return 0;
}
catch (Exception e) when (e is ClassicRomException or IOException or PackValidationException or FormatException or ArgumentException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

static string? FindRepository(string start)
{
    for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
        if (Directory.Exists(Path.Combine(d.FullName, ".git")) || File.Exists(Path.Combine(d.FullName, ".git"))) return d.FullName;
    return null;
}

static bool IsUnder(string path, string folder)
{
    string p = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
    string f = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
    return p.StartsWith(f, StringComparison.OrdinalIgnoreCase);
}
