using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Shots;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E27.c: the ball of the supers preview is drawn as the match draws it.</summary>
public sealed class BallSpriteTests
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    // The preview's fixed values are the match's (400 steps into a match): sprites from pattern table $1000 with R2-R5 there,
    // $05B8 = 8, the ball's sprite set, and the ball's palette row.
    [SkippableFact]
    public void PreviewSetupIsTheMatchs()
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(1, 0, team0: 0, team1: 5);
        ClassicMatch match = MatchStarter.Start(config, rom, 0x1234).Match(rom, new MatchRules(config));
        var pads = new byte[4];
        for (int s = 0; s < 400; s++) match.Step(pads);
        byte[] ram = match.Ram.ToArray();
        Assert.NotEqual(0, ram[0x4C] & 0x08);                                    // PPUCTRL shadow: sprites at $1000
        Assert.Equal(0, ram[0x4E] & 0x80);                                       // bank select shadow: R2-R5 at $1000-$1FFF
        Assert.Equal(8, ram[0x5B8]);
        ShotPath path = ShotPreview.Run(rom, ShotRule.Original, 0x03);
        Assert.Equal(ram[0x61 + 12], path.Frames[0].SpriteSet);
        var ball = new BallSprite(rom, LocalAssets.Rom!.Chr);
        int row = rom.ReadByte(ClassicRomAddress.Source(4, 0x83BC + 12)) & 3;
        Assert.Equal(ram.AsSpan(0x6DC + 0x10 + row * 4 + 1, 3).ToArray(), ball.Colours.Slice(0x10 + row * 4 + 1, 3).ToArray());
    }

    // Some links show an empty ball sprite: frame $45 is tile $D2, blank in CHR bank $0E (supers $05 via link $2A and $19: the ball is
    // not drawn there, the shadow stays; hypothesis to check in an emulator). So every super draws the ball in some of its frames.
    [SkippableTheory]
    [InlineData(ShotRule.Original)]
    [InlineData(ShotRule.Hack)]
    public void EverySuperDrawsTheBall(ShotRule rule)
    {
        ClassicPrgRom rom = Rom();
        var ball = new BallSprite(rom, LocalAssets.Rom!.Chr);
        var pixels = new List<ObjectPixel>();
        var looks = new HashSet<(byte, byte)>();
        for (int id = 0; id <= 0x30; id++)
        {
            if (!ShotPreview.IsSuper(rule, id)) continue;
            ShotPath path = ShotPreview.Run(rom, rule, (byte)id);
            int drawn = 0;
            foreach (ShotFrame f in path.Frames)
            {
                ball.Pixels(f.Animation, f.SpriteSet, f.Bank, pixels);
                drawn += pixels.Count > 0 ? 1 : 0;
                Assert.All(pixels, p => Assert.InRange(p.Y, -64, 8));
                looks.Add((f.Animation, f.Bank));
            }
            Assert.True(drawn > 0, $"super ${id:X2}: no frame draws the ball");
        }
        Assert.True(looks.Count > 10, $"{looks.Count} ball looks");
    }
}
