using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E16.d: the T358 players layer survives any animation state (developer, 2026-12-02: "Core stopped at step 397: pointer read
/// $2101" after the first goal of Korea against Senegal: the score sub-screen's movement indices are not the player table's).</summary>
public sealed class T358PlayersTests
{
    private static T358SpriteImage? Image()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        return File.Exists(path) ? T358SpriteImage.Parse(T358Sprites.PackFile(File.ReadAllBytes(path))) : null;
    }

    [SkippableFact]
    public void PaintedBodyAndOverlayMirrorTogetherAndOnlyReplaceTheEditedPoseAndRole()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var image = Image();
        Skip.If(image is null, "Private T358 ROM not available.");
        var art = TeamArt.FromImage(image!, 0);
        var pose = art.EditDrawing(0, 0, false);
        pose.Base = new byte[PixelLayers.FrameSize];
        int foot = SkillPhase.AnchorY * SkillPhase.Width + SkillPhase.AnchorX;
        pose.Base[foot] = 4;
        pose.Base[foot + 1] = 6;
        var stripe = new PixelLayer("Stripe", new byte[PixelLayers.FrameSize]);
        stripe.Pixels[foot + 1] = 9;
        pose.Layers.Add(stripe);
        int team = image.AddArt(TeamArt.Parse(art.ToBytes()), 0);
        Assert.True(image.PaintedFrame(team, 0, 0, true).IsEmpty);
        Assert.True(image.PaintedFrame(team, 1, 0, false).IsEmpty);
        Assert.True(image.PaintedFrame(team, 0, 1, false).IsEmpty);
        Assert.True(image.PaintedFrame(0, 0, 0, false).IsEmpty);
        var players = new T358Players(image, new byte[192]);
        players.SetArtTeam(0, team);
        var ram = new byte[ClassicMatch.StateSize];
        var ppu = new PpuState(LocalAssets.Rom!.Chr) { Mask = 0x18 };
        foreach (byte facing in new byte[] { 0, 128 })
        {
            ram[0x4A3] = facing;
            var parts = new List<SpritePart>();
            players.Emit(ram, 0, 100, 100, 0xFF, 0, parts, true);
            var colours = new byte[256 * 224];
            SpriteLayer.Render(ppu, parts, 0, 256, 224, colours, new bool[colours.Length], false, players);
            Assert.Equal(T358Players.FirstColour + 4, colours[101 * 256 + (facing == 0 ? 99 : 100)]);
            Assert.Equal(T358Players.FirstColour + 9, colours[101 * 256 + (facing == 0 ? 98 : 101)]);
            Assert.Contains(colours, v => v == T358Players.FirstColour + 7);
        }
        image.ClearArt();
        Assert.Equal(team, image.AddArt(new TeamArt(), 0));
        Assert.True(image.PaintedFrame(team, 0, 0, false).IsEmpty);
    }

    [SkippableTheory]
    [InlineData(SkillEffect.None)]
    [InlineData(SkillEffect.Speed)]
    [InlineData(SkillEffect.Spark)]
    [InlineData(SkillEffect.Shield)]
    public void CustomSkillFrameUsesTheCharacterPaletteAndMirrorsAtTheFeet(SkillEffect effect)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var image = Image();
        Skip.If(image is null, "Private T358 ROM not available.");
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(1, 0, team0: 0, team1: 3);
        var teams = MatchStarter.Records(config, rom);
        var pixels = new byte[SkillPhase.Width * SkillPhase.Height];
        pixels[SkillPhase.AnchorY * SkillPhase.Width + SkillPhase.AnchorX] = 7;
        teams[0].SetCustomSkills([new CustomSkill("Dash", 1, 192, 1, true, true, [new(4, 1, 6, pixels: pixels, effect: effect)])]);
        var step = new ClassicStepState { Teams = teams };
        var ram = MatchStarter.Start(config, rom, 0x1234).Ram.ToArray();
        var snapshot = new byte[ClassicMatch.SnapshotSize + CustomSkillState.Size];
        ram.CopyTo(snapshot, 0);
        snapshot[0x59] = 2;
        snapshot[ClassicMatch.SnapshotSize] = 1;
        snapshot[ClassicMatch.SnapshotSize + 24] = 1;
        ClassicMatch.LoadSnapshot(snapshot, ram, step);
        var players = new T358Players(image!, new byte[192]);
        var ppu = new PpuState(LocalAssets.Rom.Chr) { Mask = 0x18 };
        foreach (byte facing in new byte[] { 0, 128 })
        {
            ram[0x4A3] = facing;
            players.Update(ram, rom, ppu, step);
            var parts = new List<SpritePart>();
            players.Emit(ram, 0, 100, 100, 0xFF, 0, parts, true);
            var colours = new byte[256 * 224];
            SpriteLayer.Render(ppu, parts, 0, 256, 224, colours, new bool[colours.Length], false, players);
            var overlay = SkillEffects.Frame(effect, 0).ToArray();
            if (effect != SkillEffect.None)
            {
                Assert.Contains(overlay, c => c != 0);
                Assert.NotEqual(overlay, SkillEffects.Frame(effect, 1).ToArray());
            }
            Assert.Equal(1 + overlay.Count(c => c != 0), colours.Count(c => c != 0));
            Assert.Equal(T358Players.FirstColour + 7, colours[101 * 256 + (facing == 0 ? 99 : 100)]);
        }
    }

    [SkippableFact]
    public void AnyMovementIndexAndDirectionIsDrawnWithoutReadingOutsideTheRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        T358SpriteImage? image = Image();
        Skip.If(image is null, "Private T358 ROM not available.");
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(1, 0, team0: 13, team1: 12);
        byte[] ram = MatchStarter.Start(config, rom, 0x1234).Ram.ToArray();
        var players = new T358Players(image!, new byte[192]);
        var ppu = new PpuState(LocalAssets.Rom!.Chr);
        var parts = new List<SpritePart>();
        foreach (int screen in new[] { 0, 5 })
        {
            ram[0x58] = 0;
            ram[0x59] = (byte)screen;
            for (int index = 0; index < 256; index++)
                foreach (int direction in new[] { 0, 1, 3, 7, 0x80, 0xFF })
                {
                    for (int x = 0; x < T358Players.Objects; x++)
                    {
                        ram[0x459 + x] = (byte)index;
                        ram[0x46C + x] = (byte)direction;
                        ram[0x94 + x] = (byte)(index * 7);
                    }
                    players.Update(ram, rom, ppu);
                    parts.Clear();
                    players.Emit(ram, index % T358Players.Objects, 100, 100, 0xFF, 0, parts);
                }
        }

        Assert.True(T358Players.InPlay(Field(0, 2)));
        Assert.False(T358Players.InPlay(Field(0, 5)));
        Assert.False(T358Players.InPlay(Field(0, 8)));
        Assert.False(T358Players.InPlay(Field(2, 4)));
    }

    private static byte[] Field(int screen, int sub)
    {
        var ram = new byte[0x800];
        ram[0x58] = (byte)screen;
        ram[0x59] = (byte)sub;
        return ram;
    }
}
