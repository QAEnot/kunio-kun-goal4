using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>E11.g: <see cref="ClassicViewRule.Wide"/>, objects inside the 16:9 view count as visible.</summary>
public class WideVisibilityTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(0x040, 0)]     // the camera's left clamp: the view starts at the field's edge
    [InlineData(0x100, 0x0B0)]
    [InlineData(0x2C0, 608)]   // the camera's right clamp: the view ends at the field's edge
    [InlineData(0x000, 0)]
    [InlineData(0x3FF, 608)]
    public void ViewLeftIsTheCameraMinusTheMarginInsideTheField(int camera, int left)
    {
        Assert.Equal(left, WideView.Left(camera));
        Assert.Equal(80, WideView.Margin);
    }

    /// <summary>The wide view contains the original window (screen X 8..$FF) at every camera X the game uses.</summary>
    [Fact]
    public void TheViewContainsTheOriginalWindow()
    {
        for (int camera = 0x40; camera <= 0x2C0; camera++)
        {
            Assert.True(WideView.Contains(camera, camera + 8));
            Assert.True(WideView.Contains(camera, camera + 255));
        }
    }

    private static byte[] OneObject(int x, int camera)
    {
        var ram = new byte[ClassicMatch.StateSize];
        const int o = 3;
        ram[0xF4] = 1;
        ram[0xA1] = o;                              // 07:EB8C: X | $1D, with $1D = 0 for a player
        ram[0x314 + o] = (byte)x; ram[0x327 + o] = (byte)(x >> 8);
        ram[0x34D + o] = 0x80;                      // Y on the page, Z = 0
        ram[0xF0] = (byte)camera; ram[0xF1] = (byte)(camera >> 8);
        return ram;
    }

    [Theory]
    [InlineData(0x100 + 300, false, true)]          // right margin
    [InlineData(0x100 - 40, false, true)]           // left margin
    [InlineData(0x100 + 4, false, true)]            // the original's hidden 8 px column
    [InlineData(0x100 + 100, true, true)]           // inside the original window
    [InlineData(0x100 + 420, false, false)]         // beyond the view
    [InlineData(0x100 - 90, false, false)]
    public void CullFlagsObjectsByTheRule(int x, bool classic, bool wide)
    {
        var ram = OneObject(x, 0x100);
        ClassicSpriteVisibility.Update(ram, ClassicViewRule.Classic);
        Assert.Equal(classic ? 1 : 0, ram[0xD9 + 3]);
        Assert.Equal(classic ? 1 : 0, ram[0xF4]);

        ram = OneObject(x, 0x100);
        ClassicSpriteVisibility.Update(ram, ClassicViewRule.Wide);
        Assert.Equal(wide ? 1 : 0, ram[0xD9 + 3]);
        Assert.Equal(wide ? 1 : 0, ram[0xF4]);
    }

    /// <summary>A visible object leaves a footprint (07:D7FA); in the margin only under Wide. The queue records the
    /// object's page for the presentation.</summary>
    [Fact]
    public void AnObjectInTheMarginLeavesFootprintsUnderWide()
    {
        foreach (var rule in new[] { ClassicViewRule.Classic, ClassicViewRule.Wide })
        {
            var ram = OneObject(0x100 + 300, 0x100);
            ClassicSpriteVisibility.Update(ram, rule);
            ram[0x3F6 + 3] = 1;                     // moving
            ram[0x300] = 0;                          // object 3 is odd: its frame parity
            var state = new ClassicStepState { ViewRule = rule };
            using (ClassicStepState.Enter(state)) ClassicTerrain.Footprint(ram, 3);
            Assert.Equal(rule == ClassicViewRule.Wide ? 1 : 0, ram[0x5F0]);
            if (rule == ClassicViewRule.Wide) Assert.Equal(0x02, state.FootprintPages[0]);
        }
    }

    [Fact]
    public void SnapshotsAndHashesCarryTheRule()
    {
        var match = new ClassicMatch(new ClassicPrgRom(new byte[ClassicPrgRom.Size]), new byte[ClassicMatch.StateSize]);
        ulong classic = match.Hash();
        Assert.Equal(ClassicMatch.Hash(match.Ram), classic);
        match.ViewRule = ClassicViewRule.Wide;
        Assert.NotEqual(classic, match.Hash());
        byte[] snapshot = match.SaveState();
        Assert.Equal(2, snapshot[ClassicMatch.StateSize]);

        var other = new ClassicMatch(new ClassicPrgRom(new byte[ClassicPrgRom.Size]), snapshot);
        Assert.Equal(ClassicViewRule.Wide, other.ViewRule);
        Assert.Equal(match.Hash(), other.Hash());
        other.LoadState(new byte[ClassicMatch.StateSize]);           // bare RAM keeps the rule
        Assert.Equal(ClassicViewRule.Wide, other.ViewRule);
        snapshot[ClassicMatch.StateSize] = 16;
        Assert.Throws<ArgumentException>(() => other.LoadState(snapshot));
        Assert.Throws<ArgumentOutOfRangeException>(() => match.ViewRule = (ClassicViewRule)3);
    }

    /// <summary>A whole match with random pads on a wet field: under Wide some players outside the original window
    /// are flagged visible and leave footprints there; under Classic none are. Wide runs are deterministic across
    /// save/load.</summary>
    [SkippableFact]
    public void WideMatchesFlagTheMarginsAndAreDeterministic()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        const int steps = 4000;
        var pads = new byte[steps][];
        var random = new Random(0xE11);
        for (int i = 0; i < steps; i++) pads[i] = new[] { (byte)random.Next(256), (byte)random.Next(256), (byte)0, (byte)0 };
        int wideFootprints = 0;
        byte[] start = Array.Empty<byte>();
        for (int ground = 0; ground < 3; ground++)
        {
            var options = new ClassicMatchOptions(0, 11, 0x20, 1, 0x2525, new ClassicMatchEnvironment(0, ground, 0x50, 0, 0, 0, 0, 0));
            start = ClassicMatch.NewMatch(prg, options).SaveState();
            foreach (var rule in new[] { ClassicViewRule.Classic, ClassicViewRule.Wide })
            {
                var match = new ClassicMatch(prg, start) { ViewRule = rule };
                int marginVisible = 0, marginFootprints = 0, matchSteps = 0;
                for (int i = 0; i < steps; i++)
                {
                    match.Step(pads[i]);
                    var ram = match.Ram;
                    // Play only: the score sub-screens ($59 = 5 or >= 8) move the camera and keep the last flags.
                    if (ram[0x58] != 0 || ram[0x59] == 5 || ram[0x59] >= 8) continue;
                    matchSteps++;
                    int camera = ram[0xF0] | ram[0xF1] << 8;
                    for (int o = 0; o < 12; o++)
                    {
                        if (ram[0xD9 + o] == 0) continue;
                        int d = (ram[0x314 + o] | ram[0x327 + o] << 8) - camera;
                        if (InMargin(d)) marginVisible++;
                    }
                    marginFootprints += CountMarginFootprints(ram, camera);
                }
                output.WriteLine($"ground {ground} {rule}: {matchSteps} match steps, {marginVisible} margin-visible player steps, {marginFootprints} margin footprints");
                if (rule == ClassicViewRule.Classic) { Assert.Equal(0, marginVisible); Assert.Equal(0, marginFootprints); }
                else { Assert.True(marginVisible > 0); wideFootprints += marginFootprints; }
            }
        }
        Assert.True(wideFootprints > 0);

        var a = new ClassicMatch(prg, start) { ViewRule = ClassicViewRule.Wide };
        for (int i = 0; i < steps / 2; i++) a.Step(pads[i]);
        var b = new ClassicMatch(prg, a.SaveState());
        for (int i = steps / 2; i < steps; i++) { a.Step(pads[i]); b.Step(pads[i]); }
        Assert.Equal(ClassicViewRule.Wide, b.ViewRule);
        Assert.Equal(a.Hash(), b.Hash());
    }

    // Outside the original window by more than 16 px: the camera copy read after the step can differ from the one
    // far $14 used (07:C80B nudges it by 8 px at set pieces).
    private static bool InMargin(int d) => d < 8 - 16 || d > 0xFF + 16;

    // Footprints queued this step by objects outside the original window: the players whose 8 px column matches a
    // slot's column and who are in the margin.
    private static int CountMarginFootprints(ReadOnlySpan<byte> ram, int camera)
    {
        int n = 0;
        for (int slot = 0; slot < ram[0x5F0] && slot < 4; slot++)
        {
            int column = ram[0x5EC + slot] & 0x1F;
            for (int o = 0; o < 12; o++)
            {
                int x = ram[0x314 + o] | ram[0x327 + o] << 8;
                int d = x - camera;
                if ((x >> 3 & 0x1F) == column && ram[0xD9 + o] != 0 && InMargin(d)) { n++; break; }
            }
        }
        return n;
    }
}
