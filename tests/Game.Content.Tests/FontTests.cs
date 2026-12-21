using System.Text;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Content.Tests;

/// <summary>E15.b: the 8 x 8 pixel font: built-in glyphs, packs, drawing, and the T358 extraction (needs the private T358 ROM).</summary>
public sealed class FontTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "kunio-font-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private static string T358Path => Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");

    private static byte[] T358()
    {
        Skip.IfNot(File.Exists(T358Path), "Private T358 ROM not available.");
        return File.ReadAllBytes(T358Path);
    }

    /// <summary>What the screens need: Latin capitals, both Cyrillic cases, digits and the signs of the texts.</summary>
    private static readonly string Needed = "ABCDEFGHIJKLMNOPQRSTUVWXYZ" + "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ" + "абвгдеёжзийклмнопрстуфхцчшщъыьэюя"
        + "0123456789" + " .,?!-+():%'/·;=—";

    [Fact]
    public void BuiltInGlyphsAreTheOnesT358Lacks()
    {
        Assert.Equal(new[] { " ", "#", "*", "/", ";", "=", "Q", "V", "Y", "Z", "\\", "_", "«", "·", "»", "×", "Ё", "Ъ", "№" }, PixelFont.Extra.Keys.OrderBy(k => k, StringComparer.Ordinal));
        Assert.All(PixelFont.Extra.Values, g => Assert.Equal(PixelFont.Size, g.Length));
        Assert.Empty(PixelFont.Extra.Keys.Intersect(T358Font.Map.Select(m => m.Char)));
    }

    [Fact]
    public void LowercaseLatinUsesCapitalsAndUnknownCharactersABox()
    {
        PixelFont font = PixelFont.Create();
        Assert.True(font.Covers("q"));
        Assert.Equal(font.Glyph("Q").ToArray(), font.Glyph("q").ToArray());
        Assert.False(font.Covers("€"));
        Assert.Equal(PixelFont.Missing, font.Glyph("€").ToArray());
        var pack = new Dictionary<string, byte[]> { ["Q"] = new byte[8], ["€"] = Enumerable.Repeat((byte)0xFF, 8).ToArray() };
        PixelFont over = PixelFont.Create(new[] { pack });
        Assert.Equal(new byte[8], over.Glyph("Q").ToArray());                  // a later font replaces a glyph
        Assert.True(over.Covers("€"));
    }

    [Fact]
    public void DrawSetsPixelsClipsAndBreaksLines()
    {
        var glyph = new byte[] { 0x80, 0, 0, 0, 0, 0, 0, 0x01 };           // top left and bottom right pixels
        PixelFont font = PixelFont.Create(new[] { new Dictionary<string, byte[]> { ["x"] = glyph } });
        var canvas = new byte[20 * 20];
        font.Draw(canvas, 20, 1, 2, "x\nxx", 7);
        Assert.Equal(7, canvas[2 * 20 + 1]);
        Assert.Equal(7, canvas[9 * 20 + 8]);
        Assert.Equal(7, canvas[10 * 20 + 1]);                                   // second line, first glyph
        Assert.Equal(7, canvas[10 * 20 + 9]);                                   // second glyph 8 px right
        Assert.Equal(7, canvas[17 * 20 + 16]);                                  // its bottom right
        Assert.Equal(6, canvas.Count(b => b == 7));
        font.Draw(canvas, 20, 15, 15, "x", 3, background: 1);                   // clipped at the right and bottom
        Assert.Equal(3, canvas[15 * 20 + 15]);
        Assert.Equal(1, canvas[15 * 20 + 16]);
        Assert.Equal(16, PixelFont.Measure("ab\nc"));
    }

    [Fact]
    public void InvalidFontFilesAreRejected()
    {
        void Fails(string json, PackError code)
        {
            var e = Assert.Throws<PackValidationException>(() => PixelFont.Parse(Encoding.UTF8.GetBytes(json), "t", "font/font.json"));
            Assert.True(e.Code == code, $"expected {code}, got {e.Code}: {e.Message}");
        }
        Fails("{\"width\":16,\"height\":8,\"glyphs\":{}}", PackError.InvalidValue);
        Fails("{\"width\":8,\"height\":8,\"glyphs\":{\"AB\":\"0000000000000000\"}}", PackError.InvalidValue);
        Fails("{\"width\":8,\"height\":8,\"glyphs\":{\"A\":\"00\"}}", PackError.InvalidValue);
        Fails("{\"width\":8,\"height\":8,\"glyphs\":{},\"x\":1}", PackError.UnknownField);
        Fails("{\"width\":8,\"height\":8}", PackError.ManifestInvalid);
        byte[] written = PixelFont.Write(PixelFont.Extra);
        Assert.Equal(PixelFont.Extra.Count, PixelFont.Parse(written, "t", "font/font.json").Count);
    }

    [SkippableFact]
    public void RefereeLabelsFitTheMenuAndHaveGlyphsInBothLanguages()
    {
        var font = PixelFont.Create(new[] { T358Font.Extract(T358()) });
        foreach (var table in Strings.BuiltIn)
            foreach (var item in table.Strings.Where(s => s.Key.StartsWith("stats.", StringComparison.Ordinal)))
            {
                Assert.True(PixelFont.Measure(item.Value) <= 240, item.Key);
                Assert.All(item.Value, c => Assert.True(font.Covers(c.ToString()), item.Key + " " + c));
            }
    }

    [Fact]
    public void SettingsHelpFitsBesideTheCheerleader()
    {
        foreach (var table in Strings.BuiltIn)
            foreach (var item in table.Strings.Where(s => s.Key.StartsWith("settings.help.", StringComparison.Ordinal)))
            {
                Assert.True(item.Value.Split('\n').Length <= 2, item.Key);
                Assert.True(PixelFont.Measure(item.Value) <= 23 * PixelFont.Size, item.Value);
            }
    }

    [SkippableFact]
    public void T358FontWithTheBuiltInGlyphsCoversTheScreens()
    {
        IReadOnlyDictionary<string, byte[]> glyphs = T358Font.Extract(T358());
        Assert.Equal(T358Font.Map.Count, glyphs.Count);
        foreach (var (c, g) in glyphs)
            Assert.True(g.Any(b => b != 0) && g.Any(b => b != 0xFF), $"'{c}' is blank or solid: not a glyph plane");
        PixelFont font = PixelFont.Create(new[] { glyphs });
        string missing = string.Concat(Needed.Select(c => c.ToString()).Where(c => !font.Covers(c)));
        Assert.True(missing.Length == 0, $"no glyph for: {missing}");
        // JSON export comments are file content. The other exclusions use native or Godot controls.
        static bool OutsidePixelUi(string id) =>
             id.StartsWith("superjson.", StringComparison.Ordinal) ||
             id.StartsWith("boot.dialog.", StringComparison.Ordinal) ||
             id.StartsWith("editor.", StringComparison.Ordinal) ||
             id == "match.no_data" || id == "match.core_stopped";
        var uncovered = Strings.BuiltIn.SelectMany(t => t.Strings.Where(s => !OutsidePixelUi(s.Key)).Select(s => s.Value)).SelectMany(v => v.Select(c => c.ToString())).Where(c => c != "\n" && !font.Covers(c)).Distinct();
        Assert.Equal(new[] { "{", "}" }, uncovered.OrderBy(c => c, StringComparer.Ordinal));   // placeholders, never drawn
        // As seen on the menus: Latin A and Cyrillic А are the same glyph.
        Assert.Equal(glyphs["A"], glyphs["А"]);
        Assert.Throws<ArgumentException>(() => T358Font.Extract(new byte[16]));
    }

    [SkippableFact]
    public void TheBuilderPutsTheT358FontIntoTheClassicPack()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        byte[] t358 = T358();
        ClassicRomImage image = ClassicRomImage.Load(LocalAssets.RomPath);
        string inventory = File.ReadAllText(Path.Combine(LocalAssets.RepositoryRoot, "data", "rom-ranges.json"));
        IReadOnlyList<PackFileEntry> files = ClassicPackBuilder.Build(image, inventory, _dir, null, t358);
        Assert.Equal("font/font.json", files.Single(f => f.Kind == "font").Path);
        ResolvedContent pack = ContentPack.LoadSet(_dir);
        Assert.Equal(T358Font.Map.Count, Assert.Single(pack.Fonts).Count);
        Assert.True(PixelFont.Create(pack.Fonts).Covers("Ж"));
        Assert.Throws<ArgumentException>(() => ClassicPackBuilder.Build(image, inventory, Path.Combine(_dir, "other"), null, new byte[100]));
        Assert.False(Directory.Exists(Path.Combine(_dir, "other")));          // nothing written for a wrong file
    }
}
