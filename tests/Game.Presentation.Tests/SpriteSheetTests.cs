using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E16.b: sprite sheets with up to 15 colour indices draw the players of the modern view.</summary>
public sealed class SpriteSheetTests(ITestOutputHelper output)
{
    private const int Columns = 32;                                     // 256 × 2048 px: all 8 192 CHR tiles

    private static byte[] SystemPalette()
    {
        var palette = new byte[192];
        for (int i = 0; i < 192; i++) palette[i] = (byte)(i * 7 + 3);
        return palette;
    }

    // A sheet of every CHR tile through the PNG loader: index = map(CHR value, x, y, tile).
    private static SpriteSheets Sheet(byte[] chr, Func<int, int, int, int, int> map, byte[] plte)
    {
        int tiles = chr.Length / 16, width = Columns * 8, height = tiles / Columns * 8;
        var pixels = new byte[width * height];
        for (int t = 0; t < tiles; t++)
            for (int y = 0; y < 8; y++)
            {
                int low = chr[t * 16 + y], high = chr[t * 16 + 8 + y];
                for (int x = 0; x < 8; x++)
                {
                    int v = ((high >> (7 - x)) & 1) << 1 | ((low >> (7 - x)) & 1);
                    pixels[((t / Columns) * 8 + y) * width + (t % Columns) * 8 + x] = (byte)map(v, x, y, t);
                }
            }
        SpriteSheet sheet = SpriteSheet.Parse(IndexedPng.Encode(width, height, pixels, plte, 4, 4), 0, "test", "graphics/all.png");
        var sheets = new SpriteSheets();
        sheets.Add(sheet.FirstTile, sheet.TileCount, sheet.Pixels, sheet.Colours);
        return sheets;
    }

    private static void Rgb(byte index, byte[] system, ReadOnlySpan<byte> colours, Span<byte> rgb)
    {
        ReadOnlySpan<byte> source = index < SpritePalettes.FirstColour ? system.AsSpan(index * 3, 3) : colours.Slice((index - SpritePalettes.FirstColour) * 3, 3);
        source.CopyTo(rgb);
    }

    /// <summary>A sheet that redraws the CHR with the roles of the original's colours (1 outline, 2 shirt, 3 skin) shows the same
    /// picture as the CHR with default kits, in RGB; the players' pixels come from the sheet.</summary>
    [SkippableTheory]
    [InlineData(ClassicViewRule.Wide)]
    [InlineData(ClassicViewRule.Classic)]
    public void ASheetOfTheOriginalColoursGivesTheSamePicture(ClassicViewRule rule)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        byte[] system = SystemPalette();
        int[] role = { 0, (int)KitRole.Outline + 1, (int)KitRole.Shirt + 1, (int)KitRole.Skin + 1 };
        SpriteSheets sheets = Sheet(LocalAssets.Rom!.Chr, (v, x, y, t) => role[v], new byte[48]);
        var plain = new Run(rule, new SpritePalettes(system), null);
        var art = new Run(rule, new SpritePalettes(system), sheets);
        var a = new byte[3]; var b = new byte[3];
        int frames = 0, fromSheet = 0;
        var random = new Random(3);
        var pads = new byte[4];
        for (int step = 0; step < 800; step++)
        {
            if (random.Next(4) == 0) pads[0] = (byte)(random.Next(256) & 0xDF);
            List<(byte[] View, byte[] Colours)> x = plain.Step(pads), y = art.Step(pads);
            Assert.Equal(x.Count, y.Count);
            for (int f = 0; f < x.Count; f++)
            {
                frames++;
                for (int i = 0; i < x[f].View.Length; i++)
                {
                    if (y[f].View[i] >= SpritePalettes.FirstColour) fromSheet++;
                    Rgb(x[f].View[i], system, x[f].Colours, a);
                    Rgb(y[f].View[i], system, y[f].Colours, b);
                    Assert.True(a.AsSpan().SequenceEqual(b), $"{rule} step {step} pixel {i}: {x[f].View[i]:X2} / {y[f].View[i]:X2}");
                }
            }
        }
        output.WriteLine($"{rule}: {frames} field frames, {fromSheet} pixels from the sheet");
        Assert.True(frames > 500);
        Assert.True(fromSheet > 10000);
    }

    /// <summary>A sheet with 15 indices: every index is drawn, slots 1-8 take the kit's roles, 9-15 the sheet's own colours.</summary>
    [SkippableFact]
    public void FifteenIndicesTakeTheKitRolesAndTheSheetsColours()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        byte[] system = SystemPalette();
        var plte = new byte[48];
        for (int i = 0; i < plte.Length; i++) plte[i] = (byte)(200 + i);
        SpriteSheets sheets = Sheet(LocalAssets.Rom!.Chr, (v, x, y, t) => v == 0 ? 0 : (x + y + t) % 15 + 1, plte);
        var run = new Run(ClassicViewRule.Wide, new SpritePalettes(system), sheets);
        int team0 = SpritePalettes.TeamOf(run.Ram, 0);
        Kit kit = Kit.Original;
        for (int r = 0; r < Kit.Roles; r++) kit = kit.With((KitRole)r, KitColour.Rgb((byte)(10 * r + 1), (byte)(10 * r + 2), (byte)(10 * r + 3)));
        run.Palettes.SetKit(team0, false, kit);

        var used = new bool[16];
        var pads = new byte[4];
        int checkedFrames = 0;
        for (int step = 0; step < 600; step++)
        {
            foreach ((byte[] view, byte[] colours) in run.Step(pads))
            {
                foreach (byte c in view)
                    if (c >= SpritePalettes.FirstColour)
                    {
                        Assert.InRange((c - SpritePalettes.FirstColour) / 16, 0, SpritePalettes.Objects - 1);
                        Assert.NotEqual(0, c % 16);
                        used[c % 16] = true;
                    }
                if (!T358Players.InPlay(run.Ram)) continue;
                checkedFrames++;
                ReadOnlySpan<byte> row = colours.AsSpan(0, 48);                // object 0: team 0's field player
                for (int r = 0; r < Kit.Roles; r++)
                    Assert.True(row.Slice((r + 1) * 3, 3).SequenceEqual(new[] { (byte)(10 * r + 1), (byte)(10 * r + 2), (byte)(10 * r + 3) }), $"role {(KitRole)r}");
                Assert.True(row.Slice(9 * 3, 21).SequenceEqual(plte.AsSpan(27, 21)));
            }
        }
        output.WriteLine($"indices used: {string.Join(",", Enumerable.Range(1, 15).Where(i => used[i]))}; {checkedFrames} frames checked");
        Assert.All(Enumerable.Range(1, 15), i => Assert.True(used[i], $"index {i} never drawn"));
        Assert.True(checkedFrames > 100);
    }

    [Fact]
    public void SheetsRejectBadInput()
    {
        var sheets = new SpriteSheets();
        Assert.Throws<ArgumentException>(() => sheets.Add(0, 1, new byte[63], new byte[21]));
        var high = new byte[64]; high[0] = 16;
        Assert.Throws<ArgumentException>(() => sheets.Add(0, 1, high, new byte[21]));
        sheets.Add(5, 1, new byte[64], new byte[21]);
        Assert.True(sheets.TryTile(5, out _));
        Assert.False(sheets.TryTile(4, out _));
    }

    private sealed class Run
    {
        private readonly ClassicPrgRom _rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);

        public Run(ClassicViewRule rule, SpritePalettes palettes, SpriteSheets? sheets)
        {
            var options = new ClassicMatchOptions(0, 11, 0x20, 1, 0x2525, new ClassicMatchEnvironment(0, 1, 0x50, 0, 1, 0, 0, 0));
            Ram = ClassicMatch.NewMatch(_rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray();
            Palettes = palettes;
            Presentation = new ClassicPresentation(LocalAssets.Rom!.Chr)
            {
                Field = new FieldLayer(), Sprites = new SpriteLayer { Palettes = palettes, Sheets = sheets },
            };
            Presentation.StepState.ViewRule = rule;
            Presentation.InterruptsFromState(Ram);
        }

        public byte[] Ram { get; }
        public SpritePalettes Palettes { get; }
        public ClassicPresentation Presentation { get; }

        public List<(byte[] View, byte[] Colours)> Step(byte[] pads)
        {
            var views = new List<(byte[], byte[])>();
            Presentation.Step(Ram, _rom, pads, _ =>
            {
                if (Presentation.FieldViewRendered) views.Add(((byte[])Presentation.ViewPixels.Clone(), Palettes.Colours.ToArray()));
            });
            return views;
        }
    }
}
