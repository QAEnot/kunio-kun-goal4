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
public sealed class T358PlayersTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static T358SpriteImage? Image()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        return File.Exists(path) ? T358SpriteImage.Parse(T358Sprites.PackFile(File.ReadAllBytes(path))) : null;
    }

    [SkippableFact]
    public void ChargedGroundBallKeepsItsRollWithoutASuperEvenOnTheLastFlash()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var image = Image();
        Skip.If(image == null, "Private T358 ROM not available.");
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var ppu = new PpuState(LocalAssets.Rom.Chr) { Mask = 0x18 };
        var players = new T358Players(image!, new byte[192]);
        var layer = new SpriteLayer { Players = players };
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x59] = 2;
        ram[0x56] = 184;
        ram[0x465] = 0x81;
        ram[0x5FB] = (byte)FieldSurface.Ground;
        ram[0x6D] = rom.ReadByte(ClassicRomAddress.Source(0, 0xBDD5));
        ram[0xF4] = 1;
        ram[0xA1] = 12;
        ram[0x320] = ram[0x3CE] = ram[0x3E1] = 100;
        var pieces = new List<T358Piece>();
        foreach (ShotRule shots in new[] { ShotRule.Original, ShotRule.Hack })
        {
            var state = new ClassicStepState { Rules = new MatchRules(new MatchConfig(team0: 0, team1: 3,
                surface: FieldSurface.Ground, shotRule: shots)) };
            for (byte frame = 0; frame < 4; frame++)
            {
                ram[0x525] = 2;
                ram[0xA0] = frame;
                for (byte tick = 1; tick <= 4; tick++)
                {
                    ram[0x300] = tick;
                    ClassicBallMotion.AnimateRoll(ram, 12, rom);
                    ClassicBallMotion.UpdateElectricTimer(ram, 12);
                    var original = ram.ToArray();
                    players.Update(ram, rom, ppu, state);
                    layer.Build(ram, rom);
                    Assert.Equal(original, ram);
                    Assert.NotEmpty(layer.Parts);
                    if (tick == 4)
                    {
                        Assert.All(layer.Parts, p => Assert.Equal(-1, p.Chr));
                        continue;
                    }
                    bool flash = tick == 1;
                    Assert.True(image!.ObjectFrame(T358SpriteImage.BallType, frame, pieces));
                    Assert.Equal(pieces.AsEnumerable().Reverse().Select(p => image.BallTile(frame, p.Tile, flash)),
                        layer.Parts.Select(p => p.Chr));
                    var rgb = new byte[12];
                    image.BallColours(frame, 0, flash, rgb);
                    Assert.Equal(rgb, players.Colours.Slice(36, 12).ToArray());
                    if (tick == 1)
                    {
                        var legacy = new SpriteLayer();
                        legacy.Build(ram, rom);
                        var plain = new SpriteLayer();
                        original[0x80] = frame;
                        original[0x525] = 0;
                        plain.Build(original, rom);
                        Assert.Equal(plain.Parts.ToArray(), legacy.Parts.ToArray());
                    }
                }
            }
        }
    }

    [SkippableFact]
    public void HackBallUsesFullFramesAndPaletteAcrossPreviewRollbackAndChains()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var image = Image();
        Skip.If(image == null, "Private T358 ROM not available.");
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var ppu = new PpuState(LocalAssets.Rom.Chr) { Mask = 0x18 };
        var players = new T358Players(image!, new byte[192]);
        var layer = new SpriteLayer { Players = players };
        var state = new ClassicStepState { Rules = new MatchRules(new MatchConfig(team0: 0, team1: 3, shotRule: ShotRule.Hack)) };
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x59] = 2;
        ram[0x56] = 184;
        ram[0x465] = 0x85;
        ram[0x6D] = rom.ReadByte(ClassicRomAddress.Source(0, 0xBDD5));
        ram[0xF4] = 1;
        ram[0xA1] = 12;
        ram[0x320] = ram[0x3CE] = ram[0x3E1] = 100;
        var pieces = new List<T358Piece>();
        void Draw(int step, int id, int expected, bool preview = false)
        {
            ram[0x50F] = (byte)(id | 0x80);
            if (preview) players.Preview(ram, rom, state);
            else { players.BeginNetworkStep(step); players.Update(ram, rom, ppu, state); }
            layer.Build(ram, rom);
            if (expected < 0)
            {
                Assert.NotEmpty(layer.Parts);
                Assert.All(layer.Parts, p => Assert.Equal(-1, p.Chr));
                return;
            }
            bool alternate = ram[0x525] != 0 && (ram[0x300] & 1) != 0;
            Assert.True(image!.ObjectFrame(T358SpriteImage.BallType, expected, pieces));
            Assert.Equal(pieces.Count, layer.Parts.Count);
            bool mirror = ram[0x4AF] == 0;
            for (int i = 0; i < pieces.Count; i++)
            {
                var piece = pieces[pieces.Count - 1 - i];
                var part = layer.Parts[i];
                Assert.Equal(image.BallTile(expected, piece.Tile, alternate), part.Chr);
                Assert.Equal(100 + (mirror ? -piece.Dx - 8 : piece.Dx), part.X);
                Assert.Equal(100 + piece.Dy, part.Y);
                Assert.Equal((piece.Attributes ^ (mirror ? 64 : 0)) & 0xE0, part.Attributes);
            }
            var rgb = new byte[12];
            image.BallColours(expected, ram[0x50D], alternate, rgb);
            Assert.Equal(rgb, players.Colours.Slice(36, 12).ToArray());
        }
        Draw(0, 8, 0x86);
        Draw(1, 8, 0x87, true);
        Draw(1, 8, 0x87);
        Draw(2, 8, 0x88);
        Draw(1, 8, 0x87);
        ram[0x4AF] = 0x80;
        Draw(2, 0x2E, 0x90);
        Draw(3, 0x2F, 0xA0);
        Draw(4, 0x30, 0xA3);
        Draw(5, 0x2C, 0x6D);
        ram[0x525] = 0x7F;
        ram[0x300] = 1;
        Draw(6, 0x1E, 0x40);
        ram[0x300] = 2;
        Draw(7, 0x1E, 0x41);
        Draw(8, 0, -1);
        Draw(9, 0x31, -1);
        state.Rules = new MatchRules(new MatchConfig(team0: 0, team1: 3, shotRule: ShotRule.Original));
        Draw(10, 8, -1);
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

    [SkippableTheory]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(60)]
    public void RunningPosesSurviveMirroringKitChangesAndRepeatedSnapshots(int fps)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var image = Image();
        Skip.If(image == null, "Private T358 ROM not available.");
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(0, 0, simulationFps: fps);
        var start = MatchStarter.Start(config, rom, 0x2468);
        var game = start.Match(rom, new MatchRules(config));
        var pads = new byte[start.Extended ? 12 : 4];
        var ppu = new PpuState(LocalAssets.Rom.Chr);
        var local = T358Players.WithDefaultKits(image!, new byte[192]);
        var remote = T358Players.WithDefaultKits(image!, new byte[192]);
        var other = new T358Players(image!, new SpritePalettes(new byte[192])
        {
            Match = KitPick.ToMatchKits(image!, new KitPick(0x32, 0), new KitPick(0x01, 0x11))
        });
        var a = new List<SpritePart>();
        var b = new List<SpritePart>();
        var frames = new Dictionary<(bool Flipped, bool Carrying), HashSet<byte>>();
        var previous = new int[10];
        var facing = new bool[10];
        var history = Enumerable.Range(0, 12).Select(_ => new byte[ClassicMatch.StateSize]).ToArray();
        var ram = new byte[ClassicMatch.StateSize];
        int starts = 0, brakes = 0, turns = 0;
        // A goal replay holds the simulation for a rate-dependent number of steps.
        // Keep checking snapshots during playback, but count only actual match steps.
        int matchSteps = 0, steps = 0;
        for (int step = 0; matchSteps < 1000; step++)
        {
            Assert.True(step < 5000, "Replay never returned to the match.");
            if (!game.Replay.Playing) matchSteps++;
            steps++;
            game.Step(pads);
            game.Ram.CopyTo(ram);
            if (step >= history.Length && step % 37 == 0)
            {
                for (int old = step - history.Length; old < step; old++)
                {
                    remote.BeginNetworkStep(old);
                    var state = history[old % history.Length];
                    if (state[0x59] == 2) remote.Update(state, rom, ppu);
                }
            }
            ram.CopyTo(history[step % history.Length], 0);
            remote.BeginNetworkStep(step);
            if (ram[0x59] != 2 || !T358Players.InPlay(ram)) continue;
            local.Update(ram, rom, ppu);
            other.Update(ram, rom, ppu);
            if (step % 7 == 0)
            {
                // Alternate identical predictions with a corrected movement for player 1.
                byte movement = ram[0x45A];
                if (step % 14 != 0) ram[0x45A] = 1;
                remote.Update(ram, rom, ppu);
                ram[0x45A] = movement;
                remote.BeginNetworkStep(step);
            }
            remote.Update(ram, rom, ppu);
            for (int o = 0; o < 10; o++)
            {
                int movement = ram[0x459 + o] & 0x7F;
                int last = previous[o];
                previous[o] = movement;
                if (movement is 1 or 0x0F && last is 0x20 or 0x21) brakes++;
                if (movement is not (0x20 or 0x21)) continue;
                if (last == 1) starts++;
                var key = (Flipped: T358SpriteImage.Facing(ram, o) != 0, Carrying: (ram[0x486 + o] & 0x40) != 0);
                if (facing[o] != key.Flipped && last is 0x20 or 0x21) turns++;
                facing[o] = key.Flipped;
                if (!frames.TryGetValue(key, out var cycle)) frames[key] = cycle = new HashSet<byte>();
                byte pose = local.Frame(o);
                Assert.True(pose == remote.Frame(o), $"step {step} object {o} movement {movement:X2} subtype {ram[0x46C + o]:X2}, pose {pose:X2} remote {remote.Frame(o):X2}");
                Assert.Equal(pose, other.Frame(o));
                if (!cycle.Add(pose)) continue;
                local.Palettes.Update(ram, rom, ppu);
                other.Palettes.Update(ram, rom, ppu);
                a.Clear();
                b.Clear();
                local.Emit(ram, o, 100, 100, 0xFF, 0, a, true);
                other.Emit(ram, o, 100, 100, 0xFF, 0, b, true);
                Assert.NotEmpty(a);
                Assert.Equal(a, b);
                b.Clear();
                remote.Emit(ram, o, 100, 100, 0xFF, 0, b, true);
                Assert.Equal(a, b);
                ram[0x4A3 + o] ^= 0x80;
                if ((T358SpriteImage.Facing(ram, o) != 0) != key.Flipped)
                {
                    b.Clear();
                    local.Emit(ram, o, 100, 100, 0xFF, 0, b, true);
                    Assert.Equal(a.Count, b.Count);
                    for (int k = 0; k < a.Count; k++)
                    {
                        Assert.Equal(192 - a[k].X, b[k].X);
                        Assert.Equal(a[k].Y, b[k].Y);
                        Assert.Equal(a[k].Chr, b[k].Chr);
                        Assert.Equal(a[k].Attributes ^ 0x40, b[k].Attributes);
                    }
                }
                ram[0x4A3 + o] ^= 0x80;
            }
        }
        output.WriteLine($"{fps} Hz, steps={steps} starts={starts} brakes={brakes} turns={turns}");
        foreach (var (key, cycle) in frames) output.WriteLine($"{key} poses {string.Join(',', cycle.Order())}");
        Assert.True(starts > 0 && brakes > 0 && turns > 0, $"starts={starts} brakes={brakes} turns={turns}");
        Assert.Equal(4, frames.Count);
        Assert.All(frames.Values, cycle => Assert.True(cycle.Count > 1));
    }

    private static byte[] Field(int screen, int sub)
    {
        var ram = new byte[0x800];
        ram[0x58] = (byte)screen;
        ram[0x59] = (byte)sub;
        return ram;
    }
}
