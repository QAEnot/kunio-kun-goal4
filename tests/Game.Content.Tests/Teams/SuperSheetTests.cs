using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Shots;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Content.Tests.Teams;

/// <summary>E27.d: the export of a super (PNG sheet of the ball's looks + JSON of phases and path).</summary>
public sealed class SuperSheetTests
{
    // A stand-in for the ball's renderer (Presentation): a 3 x 3 square whose colour is the look's frame & 3 + 1.
    private static void Square(byte animation, byte set, byte bank, List<(int X, int Y, int Index)> into)
    {
        into.Clear();
        for (int y = -3; y < 0; y++)
            for (int x = -1; x < 2; x++) into.Add((x, y, (animation & 3) + 1));
    }

    [SkippableTheory]
    [InlineData(ShotRule.Original)]
    [InlineData(ShotRule.Hack)]
    public void EverySuperExports(ShotRule rule)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var colours = new byte[48];
        for (int id = 0; id <= 0x30; id++)
        {
            if (!ShotPreview.IsSuper(rule, id)) continue;
            ShotPath path = ShotPreview.Run(rom, rule, (byte)id);
            byte[] png = SuperSheet.Png(path, Square, colours, out int w, out int h, out int ax, out int ay);
            IndexedPng sheet = IndexedPng.Decode(png);
            var looks = SuperSheet.Looks(path);
            int columns = Math.Min(SuperSheet.Columns, looks.Count);
            Assert.Equal(columns * w + 1, sheet.Width);
            Assert.Equal((looks.Count + columns - 1) / columns * h + 1, sheet.Height);
            for (int i = 0; i < looks.Count; i++)                                    // the look's point holds its colour
                Assert.Equal((looks[i].Animation & 3) + 1, sheet.Pixels[(i / columns * h + ay - 1) * sheet.Width + i % columns * w + ax]);

            using JsonDocument json = JsonDocument.Parse(SuperSheet.Json(rom, path, new SuperInfo { Id = id, Rule = rule, Power = 7 }, "x.png", w, h, ax, ay));
            JsonElement root = json.RootElement;
            Assert.Equal($"${id:X2}", root.GetProperty("super").GetString());
            Assert.Equal(7, root.GetProperty("power").GetInt32());
            Assert.Equal(path.Frames.Count, root.GetProperty("path").GetArrayLength());
            Assert.Equal(looks.Count, root.GetProperty("looks").GetArrayLength());
            var phases = root.GetProperty("phases").EnumerateArray().ToList();
            Assert.Equal(SuperSheet.Phases(path).Count, phases.Count);
            Assert.Equal(0, phases[0].GetProperty("from").GetInt32());
            Assert.Equal(path.Frames.Count - 1, phases[^1].GetProperty("to").GetInt32());
            var links = phases.Select(p => Convert.ToByte(p.GetProperty("link").GetString()!.Substring(1), 16)).Distinct().ToList();
            // Phases are links of the chain (a link may run 0 frames: $01 → $03) or $00, the ordinary flight after the chain ended.
            Assert.All(links, l => Assert.True(l == 0 || path.Chain.Contains(l), $"super ${id:X2}: phase ${l:X2}"));
            for (int f = 0; f < path.Frames.Count; f++)
            {
                JsonElement p = root.GetProperty("path")[f];
                Assert.Equal(path.Frames[f].X, p[0].GetInt32());
                Assert.Equal(path.Frames[f].Z, p[2].GetInt32());
            }
        }
    }
    // E27.p: the classic export with // comments (the editor's language) holds the same JSON values, read with the game's options;
    // every look cell names its own-super look numbers.
    [SkippableTheory]
    [InlineData("ru")]
    [InlineData("en")]
    public void CommentedExportHoldsTheSameValues(string language)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        ShotPath path = ShotPreview.Run(rom, ShotRule.Original, 0x1D);
        SuperSheet.Png(path, Square, new byte[48], out int w, out int h, out int ax, out int ay);
        var info = new SuperInfo { Id = 0x1D, Rule = ShotRule.Original, Power = 7, Kicker = "K" };
        Strings notes = Strings.Create(language);
        string plain = SuperSheet.Json(rom, path, info, "x.png", w, h, ax, ay);
        string commented = SuperSheet.Json(rom, path, info, "x.png", w, h, ax, ay, notes);
        Assert.DoesNotContain("\"//\"", commented);
        Assert.Contains("// " + notes["superjson.f1.looks"].Split('\n')[0], commented);
        var looks = SuperSheet.Looks(path);
        for (int i = 0; i < looks.Count; i++)
            Assert.Contains("// " + notes.Format("superjson.f1.look", i, i % SuperSheet.Columns, i / SuperSheet.Columns, looks[i].Animation,
                "$" + looks[i].Animation.ToString("X2")), commented);
        Assert.ThrowsAny<JsonException>(() => JsonDocument.Parse(commented));                 // plain JSON readers refuse comments
        using JsonDocument a = JsonDocument.Parse(plain);
        using JsonDocument b = JsonDocument.Parse(commented, JsonNotes.ReadOptions);
        Assert.Equal(Compact(a.RootElement), Compact(b.RootElement));
    }

    private static string Compact(JsonElement e)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream)) e.WriteTo(w);
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }
}
