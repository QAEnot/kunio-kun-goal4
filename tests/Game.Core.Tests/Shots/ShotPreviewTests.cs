using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Shots;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Core.Tests.Shots;

/// <summary>E7.q: the editor's super preview runs the shot handler of Core (research/notes/SHOT_DATA.md §4).</summary>
public sealed class ShotPreviewTests
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static string Chain(ShotPath p) => string.Join(",", p.Chain.Select(c => c.ToString("X2")));

    [SkippableTheory]
    [InlineData(ShotRule.Original)]
    [InlineData(ShotRule.Hack)]
    public void EverySuperRunsToItsEnd(ShotRule rule)
    {
        ClassicPrgRom rom = Rom();
        for (int s = 0; s <= 0x30; s++)
        {
            if (!ShotPreview.IsSuper(rule, s)) { Assert.Throws<ArgumentOutOfRangeException>(() => ShotPreview.Run(rom, rule, (byte)s)); continue; }
            ShotPath p = ShotPreview.Run(rom, rule, (byte)s);
            Assert.True(p.End is ShotEnd.Goal or ShotEnd.Landed or ShotEnd.Missed, $"super {s:X2}: {p.End} after {p.Frames.Count} frames");
            Assert.Equal((byte)s, p.Chain[0]);
            Assert.InRange(p.Frames.Count, 10, 200);
        }
        Assert.False(ShotPreview.IsSuper(ShotRule.Original, 0x2C));
        Assert.False(ShotPreview.IsSuper(ShotRule.Hack, 0x2D));
    }

    [SkippableFact]
    public void ClassicTeamSupersDifferFromTheOrdinaryShot()
    {
        ClassicPrgRom rom = Rom();
        ShotPath ordinary = ShotPreview.Run(rom, ShotRule.Original, 0);
        Assert.Equal(ShotEnd.Landed, ordinary.End);                                     // falls short: no super power
        for (int row = 0; row < 0x1C; row++)
        {
            byte super = rom.ReadByte(ClassicRomAddress.Source(4, (ushort)(0xBD12 + 2 * row)));
            ShotPath p = ShotPreview.Run(rom, ShotRule.Original, super);
            Assert.NotEqual(ordinary.Frames.Count, p.Frames.Count);
            Assert.Equal(ShotEnd.Goal, p.End);                                           // every team's super reaches the goal from mid-field
        }
    }

    [SkippableFact]
    public void ChainsAndShapesFollowTheTables()
    {
        ClassicPrgRom rom = Rom();
        Assert.Equal("09,11,12,13", Chain(ShotPreview.Run(rom, ShotRule.Original, 0x09)));
        Assert.Equal("09,11,2F,30", Chain(ShotPreview.Run(rom, ShotRule.Hack, 0x09)));
        Assert.Equal("08,04", Chain(ShotPreview.Run(rom, ShotRule.Original, 0x08)));
        Assert.Equal("08,2E", Chain(ShotPreview.Run(rom, ShotRule.Hack, 0x08)));
        Assert.StartsWith("0D,15,0D,15", Chain(ShotPreview.Run(rom, ShotRule.Original, 0x0D)));

        ShotPath delayed = ShotPreview.Run(rom, ShotRule.Original, 0x08);              // subtype 5 holds the ball 32 frames
        Assert.All(delayed.Frames.Take(30), f => Assert.Equal(ShotPreview.KickX, f.X));
        ShotPath skimmer = ShotPreview.Run(rom, ShotRule.Original, 0x07);              // subtype 1 drives the ball to the ground
        Assert.All(skimmer.Frames.Skip(5), f => Assert.Equal(0, f.Z));
        ShotPath rocket = ShotPreview.Run(rom, ShotRule.Original, 0x03);               // subtype 3 climbs over the bar
        Assert.Equal(ShotEnd.Missed, rocket.End);
        Assert.True(rocket.Frames[^1].Z > 100);
    }

    // E27.d: the links the export describes are the chain the preview runs (next of each link, T358's table for the hack).
    [SkippableTheory]
    [InlineData(ShotRule.Original)]
    [InlineData(ShotRule.Hack)]
    public void LinksFollowTheChain(ShotRule rule)
    {
        ClassicPrgRom rom = Rom();
        Assert.Equal(0x2E, ShotPreview.Link(rom, ShotRule.Hack, 0x08).Next & 0x7F);
        for (int id = 0; id <= 0x30; id++)
        {
            if (!ShotPreview.IsSuper(rule, id)) continue;
            ShotPath path = ShotPreview.Run(rom, rule, (byte)id);
            for (int k = 0; k + 1 < path.Chain.Count; k++)
                Assert.Equal(path.Chain[k + 1], ShotPreview.Link(rom, rule, path.Chain[k]).Next & 0x7F);
            Assert.All(path.Chain, c => Assert.InRange(ShotPreview.Link(rom, rule, c).Subtype, 0, 9));
        }
    }
}
