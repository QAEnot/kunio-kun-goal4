using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>E19.b: <see cref="ClassicViewRule.Fill"/>, objects inside the 640 × 256 fill area count as visible.</summary>
public class FillVisibilityTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(0x040, 0)]       // camera X left clamp
    [InlineData(0x100, 64)]
    [InlineData(0x2C0, 384)]     // right clamp: the area ends at the field's edge (384 + 640 = 1024)
    [InlineData(0x000, 0)]
    [InlineData(0x3FF, 384)]
    public void AreaLeftIsCentredOnTheOriginalWindowInsideTheField(int camera, int left) => Assert.Equal(left, FillView.Left(camera));

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(36, 0, 36)]
    [InlineData(100, 64, 36)]
    [InlineData(148, 112, 36)]
    [InlineData(0xAF, 112, 63)]  // lowest camera: the area ends at the field's bottom (112 + 256 = 368)
    public void AreaTopIsCentredInsideTheField(int camera, int top, int up)
    {
        Assert.Equal(top, FillView.Top(camera));
        Assert.Equal(up, FillView.Up(camera));
    }

    /// <summary>Fill ⊇ Wide horizontally at every camera X the game uses; the area's bottom is inside the original page.</summary>
    [Fact]
    public void TheAreaContainsTheWideView()
    {
        for (int camera = 0x40; camera <= 0x2C0; camera++)
            for (int x = WideView.Left(camera); x < WideView.Left(camera) + WideView.Width; x++)
                Assert.True(FillView.Contains(camera, x));
        for (int camera = 0; camera <= 0xAF; camera++)
        {
            Assert.True(FillView.Top(camera) <= camera);
            Assert.True(FillView.Top(camera) + FillView.Height <= camera + 256);
        }
    }

    private static byte[] OneObject(int x, int y, int z, int cameraX, int cameraY, bool shadow = false)
    {
        var ram = new byte[ClassicMatch.StateSize];
        const int o = 3;
        ram[0xF4] = 1;
        ram[0xA1] = (byte)(o | (shadow ? 0x20 : 0));
        ram[0x314 + o] = (byte)x; ram[0x327 + o] = (byte)(x >> 8);
        ram[0x34D + o] = (byte)y; ram[0x360 + o] = (byte)(y >> 8);
        ram[0x386 + o] = (byte)z; ram[0x399 + o] = (byte)(z >> 8);
        ram[0xF0] = (byte)cameraX; ram[0xF1] = (byte)(cameraX >> 8);
        ram[0xF2] = (byte)cameraY; ram[0xF3] = (byte)(cameraY >> 8);
        return ram;
    }

    [Theory]
    // camera X $100 (area 64..703), camera Y 100 (area top 64, page to 355)
    [InlineData(0x100 + 100, 150, 0, true, true, true)]     // inside the original window
    [InlineData(0x100 + 300, 150, 0, false, true, true)]    // Wide's right margin
    [InlineData(0x100 + 420, 150, 0, false, false, true)]   // past Wide, inside the fill area
    [InlineData(0x100 - 150, 150, 0, false, false, true)]
    [InlineData(0x100 + 448, 150, 0, false, false, false)]  // past the fill area (x = 704)
    [InlineData(0x100 - 193, 150, 0, false, false, false)]  // x = 63
    [InlineData(0x100 + 100, 80, 0, false, false, true)]    // 20 lines above the camera's top, inside the area
    [InlineData(0x100 + 100, 64, 0, false, false, true)]    // the area's top line
    [InlineData(0x100 + 100, 63, 0, false, false, false)]
    [InlineData(0x100 + 100, 120, 40, false, false, true)]  // raised above the camera's top, inside the area
    [InlineData(0x100 + 100, 355, 0, true, true, true)]     // the page's last line
    [InlineData(0x100 + 100, 356, 0, false, false, false)]
    public void CullFlagsObjectsByTheRule(int x, int y, int z, bool classic, bool wide, bool fill)
    {
        foreach ((ClassicViewRule rule, bool expected) in new[] { (ClassicViewRule.Classic, classic), (ClassicViewRule.Wide, wide), (ClassicViewRule.Fill, fill) })
        {
            var ram = OneObject(x, y, z, 0x100, 100);
            ClassicSpriteVisibility.Update(ram, rule);
            Assert.True((expected ? 1 : 0) == ram[0xD9 + 3], $"{rule} at ({x}, {y}, {z})");
            Assert.Equal(expected ? 1 : 0, ram[0xF4]);
        }
    }

    /// <summary>A shadow entry ($20) is kept while the object's ground Y is on the page; under Fill the page reaches the
    /// area's top.</summary>
    [Fact]
    public void ShadowsAboveTheCameraAreKeptUnderFill()
    {
        var ram = OneObject(0x180, 80, 0, 0x100, 100, shadow: true);
        ClassicSpriteVisibility.Update(ram, ClassicViewRule.Wide);
        Assert.Equal(0, ram[0xF4]);
        ram = OneObject(0x180, 80, 0, 0x100, 100, shadow: true);
        ClassicSpriteVisibility.Update(ram, ClassicViewRule.Fill);
        Assert.Equal(1, ram[0xF4]);
        Assert.Equal(1, ram[0xD9 + 3]);
    }

    [Fact]
    public void SnapshotsAndHashesCarryTheRule()
    {
        var rom = new ClassicPrgRom(new byte[ClassicPrgRom.Size]);
        var match = new ClassicMatch(rom, new byte[ClassicMatch.StateSize]);
        ulong classic = match.Hash();
        match.ViewRule = ClassicViewRule.Wide;
        ulong wide = match.Hash();
        match.ViewRule = ClassicViewRule.Fill;
        Assert.NotEqual(classic, match.Hash());
        Assert.NotEqual(wide, match.Hash());
        byte[] snapshot = match.SaveState();
        Assert.Equal(8, snapshot[ClassicMatch.StateSize]);

        var other = new ClassicMatch(rom, snapshot);
        Assert.Equal(ClassicViewRule.Fill, other.ViewRule);
        Assert.Equal(match.Hash(), other.Hash());
        other.LoadState(new byte[ClassicMatch.StateSize]);           // bare RAM keeps the rule
        Assert.Equal(ClassicViewRule.Fill, other.ViewRule);
        snapshot[ClassicMatch.StateSize] = 0x0A;                      // Wide and Fill together
        Assert.Throws<ArgumentException>(() => other.LoadState(snapshot));
    }

    /// <summary>Random-pad matches on a wet field: under Fill players outside the 16:9 view are flagged visible and leave
    /// footprints there, every Wide-visible player is Fill-visible at the same step while the runs agree, and Fill runs are
    /// deterministic across save/load.</summary>
    [SkippableFact]
    public void FillMatchesFlagTheAreaAndAreDeterministic()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        const int steps = 4000;
        var pads = new byte[steps][];
        var random = new Random(0xE19);
        for (int i = 0; i < steps; i++) pads[i] = new[] { (byte)random.Next(256), (byte)random.Next(256), (byte)0, (byte)0 };
        int fillFootprints = 0, fillBeyond = 0;
        byte[] start = Array.Empty<byte>();
        for (int ground = 0; ground < 3; ground++)
        {
            var options = new ClassicMatchOptions(0, 11, 0x20, 1, 0x2525, new ClassicMatchEnvironment(0, ground, 0x50, 0, 0, 0, 0, 0));
            start = ClassicMatch.NewMatch(prg, options).SaveState();
            var wide = new ClassicMatch(prg, start) { ViewRule = ClassicViewRule.Wide };
            var fill = new ClassicMatch(prg, start) { ViewRule = ClassicViewRule.Fill };
            int beyond = 0, above = 0, footprints = 0, sameSteps = 0, playSteps = 0, wideNotFill = 0;
            bool same = true;
            for (int i = 0; i < steps; i++)
            {
                wide.Step(pads[i]);
                fill.Step(pads[i]);
                var ram = fill.Ram;
                if (ram[0x58] != 0 || ram[0x59] == 5 || ram[0x59] >= 8) continue;
                playSteps++;
                int cameraX = ram[0xF0] | ram[0xF1] << 8, cameraY = ram[0xF2] | ram[0xF3] << 8;
                for (int o = 0; o < 12; o++)
                {
                    if (ram[0xD9 + o] == 0) continue;
                    int x = ram[0x314 + o] | ram[0x327 + o] << 8, y = ram[0x34D + o] | ram[0x360 + o] << 8;
                    if (x < WideView.Left(cameraX) - 16 || x >= WideView.Left(cameraX) + WideView.Width + 16) beyond++;
                    if (y < cameraY - 16) above++;
                }
                footprints += Beyond(ram, cameraX);
                // Until the runs diverge, the same positions: Wide-visible must be Fill-visible.
                same = same && Positions(wide.Ram, fill.Ram);
                if (same)
                {
                    sameSteps++;
                    for (int o = 0; o < 12; o++) if (wide.Ram[0xD9 + o] != 0 && ram[0xD9 + o] == 0) wideNotFill++;
                }
            }
            output.WriteLine($"ground {ground}: {playSteps} play steps; fill-visible beyond 16:9 {beyond}, above the camera {above}, footprints beyond 16:9 {footprints}; same positions {sameSteps} steps, Wide-visible but not Fill {wideNotFill}");
            Assert.Equal(0, wideNotFill);
            fillBeyond += beyond;
            fillFootprints += footprints;
        }
        Assert.True(fillBeyond > 0);
        Assert.True(fillFootprints > 0);

        var a = new ClassicMatch(prg, start) { ViewRule = ClassicViewRule.Fill };
        for (int i = 0; i < steps / 2; i++) a.Step(pads[i]);
        var b = new ClassicMatch(prg, a.SaveState());
        for (int i = steps / 2; i < steps; i++) { a.Step(pads[i]); b.Step(pads[i]); }
        Assert.Equal(ClassicViewRule.Fill, b.ViewRule);
        Assert.Equal(a.Hash(), b.Hash());
    }

    private static bool Positions(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b) =>
        a.Slice(0x314, 0x13 * 5).SequenceEqual(b.Slice(0x314, 0x13 * 5)) && a.Slice(0xF0, 4).SequenceEqual(b.Slice(0xF0, 4));

    // Footprints queued this step by players more than 16 px outside the 16:9 view.
    private static int Beyond(ReadOnlySpan<byte> ram, int cameraX)
    {
        int n = 0, left = WideView.Left(cameraX);
        for (int slot = 0; slot < ram[0x5F0] && slot < 4; slot++)
        {
            int column = ram[0x5EC + slot] & 0x1F;
            for (int o = 0; o < 12; o++)
            {
                int x = ram[0x314 + o] | ram[0x327 + o] << 8;
                if ((x >> 3 & 0x1F) == column && ram[0xD9 + o] != 0 && (x < left - 16 || x >= left + WideView.Width + 16)) { n++; break; }
            }
        }
        return n;
    }
}
