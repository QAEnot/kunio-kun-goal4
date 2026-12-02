using Kunio.Game.Core;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E11.b: inside the original 256 px window the whole-field layer equals the software PPU's background.</summary>
public sealed class FieldLayerTests(ITestOutputHelper output)
{
    public static IEnumerable<object[]> Fields()
    {
        // field, ground, wetness, rain: grass/dry, mud, snow-like grounds and wet variants with puddles.
        yield return new object[] { 0, 0, 0x00, 0 };
        yield return new object[] { 0, 1, 0x50, 2 };
        yield return new object[] { 1, 2, 0x40, 0 };
        yield return new object[] { 2, 1, 0x10, 4 };
        yield return new object[] { 3, 0, 0x50, 1 };
    }

    [SkippableTheory]
    [MemberData(nameof(Fields))]
    public void ClassicWindowEqualsThePpuBackground(int field, int ground, int wetness, int rain)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var options = new ClassicMatchOptions(0, 11, 0x20, 1, 0x2525, new ClassicMatchEnvironment(field, ground, wetness, rain, 0, 0, 0, 0));
        byte[] ram = ClassicMatch.NewMatch(rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray();
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer() };
        p.State.ShowSprites = false;
        var random = new Random(field * 31 + ground);
        byte[] pads = new byte[4];
        int frames = 0, bad = 0;
        long aliased = 0, topRows = 0, stale = 0;
        long pixels = 0, differing = 0;
        string? first = null;
        var stats = new SortedDictionary<string, long>();
        void Compare(PpuFrame frame)
        {
            if (!p.FieldViewRendered || !p.State.BackgroundEnabled) return;
            frames++;
            int frameDiff = 0;
            for (int y = 0; y < ClassicPresentation.FieldLines; y++)
                for (int x = 8; x < 256; x++)
                {
                    // The console's 32-column name table: the partly visible 33rd column repeats the first one, and
                    // the attribute byte of the partly visible ninth 32 px block is the first block's. The layer has
                    // the true field there; compare only the pattern (opaque or not) in the attribute zone.
                    if (x >= 256 - (p.FieldViewX & 7)) { aliased++; continue; }
                    // Rows 0-3: the scroll stream (07:DE47, $058D = $80 + column) rewrites rows 4-29 only, so the console
                    // keeps the kickoff window's copy there; the layer has the map.
                    if (p.FieldViewY + y < 32) { topRows++; continue; }
                    // E14.k: the right penalty junction ($8F, a framed square in CHR) is drawn as $8E mirrored on purpose.
                    if ((p.FieldViewX + x) >> 3 == FieldLayer.JunctionColumn && (p.FieldViewY + y) >> 3 == FieldLayer.JunctionRow) continue;
                    pixels++;
                    byte a = p.FieldPixels[y * 256 + x], b = frame.Pixels[y * PpuFrame.Width + x];
                    if (x >= 256 - (p.FieldViewX & 31))
                    {
                        if (p.FieldOpaque[y * 256 + x] == frame.BackgroundOpaque[y * PpuFrame.Width + x]) continue;
                    }
                    else if (a == b) continue;
                    // After a score sub-screen ($59 = 0, the return to play) the camera has jumped and columns of the
                    // console's name table still hold the sub-screen's tiles until the stream rewrites them; the layer
                    // has the map there. Every such pixel must show a non-map tile on the console and the map in the layer.
                    int fx = p.FieldViewX + x, fy = p.FieldViewY + y, col = fx >> 3, row = fy >> 3;
                    int nt = (row < FieldLayer.TopRows ? 0x2000 | row << 5 : 0x2800 | (row - FieldLayer.TopRows) << 5) | (col & 31);
                    byte ppuTile = p.State.Vram[p.State.VramIndex(nt)];
                    if (ram[0x59] == 0 && ppuTile != p.Field!.MapTile(col, row) && p.Field.Tile(col, row) == p.Field.MapTile(col, row)) { stale++; continue; }
                    frameDiff++;
                    string key = $"$59={ram[0x59]:X2} x{(x < 248 ? "<248" : ">=248")}";
                    stats[key] = stats.GetValueOrDefault(key) + 1;
                    if (first == null)
                        first = $"frame {frames} ({x},{y}) field {p.FieldViewX + x},{p.FieldViewY + y} tile col {(p.FieldViewX + x) >> 3} row {(p.FieldViewY + y) >> 3}: layer {a:X2} ppu {b:X2}, $59={ram[0x59]:X2}";
                }
            differing += frameDiff;
            if (frameDiff != 0) bad++;
        }
        for (int step = 0; step < 3000; step++)
        {
            pads[0] = (byte)(random.Next(4) == 0 ? random.Next(256) : pads[0]);
            pads[0] &= 0xDF;                                                   // no Select/Start pause noise
            p.Step(ram, rom, pads, Compare);
        }
        output.WriteLine($"field {field} ground {ground} wet {wetness:X2} rain {rain}: {frames} frames, {bad} with differences, {differing} of {pixels} pixels ({aliased} in the repeated column, {topRows} in rows 0-3, {stale} stale after a score screen){(first != null ? "; first: " + first : "")}");
        foreach (var kv in stats) output.WriteLine($"  {kv.Key}: {kv.Value}");
        Assert.True(frames > 1000);
        Assert.Equal(0, differing);
    }

    /// <summary>Under <see cref="ClassicViewRule.Wide"/> the view is 416 px at <see cref="WideView.Left"/>, and a footprint
    /// lands in the layer at the column of a player standing there, also in the margins outside the original window.</summary>
    [SkippableFact]
    public void WideFootprintsLandUnderThePlayers()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var options = new ClassicMatchOptions(0, 11, 0x20, 1, 0x2525, new ClassicMatchEnvironment(0, 1, 0x50, 0, 0, 0, 0, 0));
        byte[] ram = ClassicMatch.NewMatch(rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray();
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer() };
        p.StepState.ViewRule = ClassicViewRule.Wide;
        p.InterruptsFromState(ram);
        int footprints = 0, margin = 0, misplaced = 0, views = 0;
        var inner = p.Bus.NameTableWritten!;
        p.Bus.NameTableWritten = (address, value) =>
        {
            inner(address, value);
            if (p.Bus.Source != Kunio.Game.Presentation.Port.NameTableSource.Footprint) return;
            footprints++;
            int column = (p.StepState.FootprintPages[p.Bus.SourceIndex] & 3) * 32 + (address & 31);
            int row = ((address & 0x800) != 0 ? FieldLayer.TopRows : 0) + ((address >> 5) & 31);
            if (p.Field!.Tile(column, row) != 0xFF) misplaced++;
            bool under = false;
            // The queue is written by a later NMI than the step that filled it, so the object may have moved on.
            for (int o = 0; o <= 12; o++) { int dc = ((ram[0x314 + o] | ram[0x327 + o] << 8) >> 3) - column; under |= dc >= -2 && dc <= 2; }
            if (!under) misplaced++;
            int camera = ram[0xEC] | ram[0xED] << 8, d = column * 8 - camera;
            if (d < -8 || d > 264) margin++;
        };
        var random = new Random(7);
        byte[] pads = new byte[4];
        for (int step = 0; step < 3000; step++)
        {
            pads[0] = (byte)(random.Next(4) == 0 ? random.Next(256) & 0xDF : pads[0]);
            pads[1] = (byte)(random.Next(4) == 0 ? random.Next(256) & 0xDF : pads[1]);
            p.Step(ram, rom, pads, _ =>
            {
                if (!p.FieldViewRendered) return;
                views++;
                Assert.Equal(WideView.Width * ClassicPresentation.FieldLines, p.FieldPixels.Length);
                Assert.Equal(WideView.Left(ram[0xEC] | ram[0xED] << 8), p.FieldViewX);
            });
        }
        output.WriteLine($"{views} wide views, {footprints} footprints, {margin} in the margins, {misplaced} misplaced");
        Assert.True(views > 1000);
        Assert.True(margin > 0);
        Assert.Equal(0, misplaced);
    }

    /// <summary>07:F166 writes the goal graphics at fixed addresses; under Wide they must land on the goal they belong to
    /// (left: page 0, right: page 3) whatever the camera, never 32 columns away (E11.f).</summary>
    [SkippableFact]
    public void GoalGraphicsLandOnTheirGoal()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        int writes = 0, wrong = 0;
        var cameras = new HashSet<int>();
        foreach (int seed in new[] { 0x2525, 0x6F35, 0x3DA5 })
        {
            var options = new ClassicMatchOptions(0, 11, 0x20, 1, (ushort)seed, new ClassicMatchEnvironment(0, 0, 0, 0, 0, 0, 0, 0));
            byte[] ram = ClassicMatch.NewMatch(rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray();
            var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer() };
            p.StepState.ViewRule = ClassicViewRule.Wide;
            p.InterruptsFromState(ram);
            var inner = p.Bus.NameTableWritten!;
            p.Bus.NameTableWritten = (address, value) =>
            {
                inner(address, value);
                if (p.Bus.Source != Kunio.Game.Presentation.Port.NameTableSource.Goal || (address & 0x3FF) >= 0x3C0) return;
                writes++;
                cameras.Add(p.Field!.CameraX);
                int column = p.Bus.SourceIndex * 32 + (address & 31), row = (address >> 5) & 31;
                bool goalColumns = p.Bus.SourceIndex == 0 ? (address & 31) >= 11 && (address & 31) <= 14 : (address & 31) >= 17 && (address & 31) <= 20;
                if (!goalColumns || p.Field!.Tile(column, row) != value) wrong++;
            };
            var random = new Random(seed);
            byte[] pads = new byte[4];
            for (int step = 0; step < 4000; step++)
            {
                if (random.Next(4) == 0) pads[0] = (byte)(random.Next(256) & 0xDF);
                if (random.Next(4) == 0) pads[1] = (byte)(random.Next(256) & 0xDF);
                p.Step(ram, rom, pads, null);
            }
        }
        output.WriteLine($"{writes} goal-graphics writes at cameras {string.Join(",", cameras)}, {wrong} wrong");
        Assert.True(writes > 0);
        Assert.Equal(0, wrong);
    }
}
