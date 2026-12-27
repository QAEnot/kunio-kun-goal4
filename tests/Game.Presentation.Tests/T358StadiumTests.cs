using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Kunio.Nes.Oracle.T358;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>
/// E22.c: the presentation's stadium and "GOAL!" band drawn with the pack's stadium image (<see cref="T358Stadium"/>,
/// <see cref="StadiumArt"/>) against the running T358 hack (T358Machine). The hack's RGB colours are the NES colours named in
/// <see cref="T358Stadium"/>. Private ROMs; skipped when absent.
/// </summary>
public sealed class T358StadiumTests(ITestOutputHelper output)
{
    private static readonly Dictionary<(int, int, int), byte> Nes = new()
    {
        [(0, 0, 0)] = 0x0F, [(252, 252, 252)] = 0x30, [(60, 188, 252)] = 0x21, [(0, 112, 236)] = 0x12, [(76, 220, 72)] = 0x2A,
        [(0, 144, 56)] = 0x1A, [(116, 116, 116)] = 0x00, [(252, 152, 56)] = 0x27, [(88, 248, 152)] = 0x2B, [(252, 116, 96)] = 0x26,
        [(252, 216, 168)] = 0x37,
    };

    private static byte[] T358Rom()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Private T358 ROM not available.");
        return File.ReadAllBytes(path);
    }

    private static bool Crowd(int tile) => (tile >= 0xE1 && tile <= 0xF8) || (tile & 0xEC) == 0x60;

    private static StadiumArt Art(byte[] t358)
    {
        byte[] file = T358Stadium.PackFile(t358);
        return new StadiumArt(T358Stadium.Palette(file), T358Stadium.TilePixelValues(file), T358Stadium.HudPixelValues(file));
    }

    private static byte Colour(T358Machine m, int i)
    {
        int c = m.FrameRaw[i];
        var rgb = (m.Colours[3 * c], m.Colours[3 * c + 1], m.Colours[3 * c + 2]);
        Assert.True(Nes.TryGetValue(rgb, out byte nes), $"pixel {i % 256},{i / 256}: colour {rgb} is not one of the stadium's");
        return nes;
    }

    /// <summary>T358: menus to the match, A at the kickoff, the clock set to 0:03 once play runs (a configured experiment), until the
    /// half-time screen 00/08 has run <paramref name="frames"/> frames; background only.</summary>
    private static T358Machine T358HalfTime(byte[] rom, int frames)
    {
        var m = new T358Machine(rom) { LatchedOuter = true, PlanarSprites = true, HideSprites = true };
        T358Menus.ToMatch(m);
        bool poked = false;
        int seen = 0;
        for (long i = 0; i < 3000; i++)
        {
            int now = m.Ram[0x58] << 8 | m.Ram[0x59];
            m.Pads[0] = m.Pads[1] = (byte)(now == 0x0001 && i % 60 < 6 ? T358Menus.A : 0);
            if (!poked && now == 0x0002) { m.Poke(0x5C1, 0); m.Poke(0x5C0, 0); m.Poke(0x5BF, 3); poked = true; }
            m.RunFrame();
            if ((m.Ram[0x58] << 8 | m.Ram[0x59]) == 0x0008 && ++seen == frames) return m;
        }
        throw new InvalidOperationException("T358 did not reach 00/08.");
    }

    /// <summary>
    /// Both runs reach 00/08 with the clock set to 0:03 (a configured experiment) and are compared after <c>Frames</c> frames of it, cell
    /// by cell: where the presentation's tile (the original's name table through <see cref="StadiumArt.Tile"/>) is the hack's, all 64
    /// pixels are equal. The crowd must match too. Only score digits can differ between the two runs.
    /// </summary>
    [SkippableFact]
    public void HalfTimeStadiumIsTheHacks()
    {
        byte[] t358 = T358Rom();
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        const int Frames = 100;
        T358Machine m = T358HalfTime(t358, Frames);

        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(1, 0, MatchMode.Minibattle, false, MatchConfig.MinOvertimeSeconds, false, 0, false, MatchConfig.MinHalfSeconds,
            team0: 13, team1: 12);
        byte[] ram = MatchStarter.Start(config, rom, 7).Ram.ToArray();
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Stadium = Art(t358) };
        p.State.ShowSprites = false;
        p.StepState.Rules = new MatchRules(config);
        p.InterruptsFromState(ram);
        byte[]? picture = null;
        var tiles = new int[30 * 32];
        int seen = 0;
        bool poked = false;
        for (int s = 0; s < 6000 && picture == null; s++)
        {
            int screen = ram[0x58] << 8 | ram[0x59];
            if (!poked && screen == 0x0002) { ram[0x5C1] = 0; ram[0x5C0] = 0; ram[0x5BF] = 3; poked = true; }
            byte pad = (byte)(screen == 0x0001 && s % 60 < 6 ? 0x80 : 0);
            p.Step(ram, rom, new byte[] { pad, 0, 0, 0 }, f =>
            {
                if (picture != null || !p.StadiumRendered || ram[0x59] != 8 || ++seen != Frames) return;
                picture = (byte[])f.Pixels.Clone();
                for (int cell = 0; cell < tiles.Length; cell++)
                {
                    int px = (p.StadiumScrollX + (cell & 31) * 8) & 511, row = cell >> 5;
                    int nt = 0x2000 | (px >= 256 ? 0x400 : 0);
                    tiles[cell] = StadiumArt.Tile(p.State.Vram[p.State.VramIndex(nt | row << 5 | (px & 255) >> 3)], row);
                }
            });
        }
        Assert.NotNull(picture);
        Assert.Equal(0, p.StadiumScrollX & 7);

        int same = 0, crowd = 0, score = 0;
        for (int cell = 0; cell < tiles.Length; cell++)
        {
            int cx = cell & 31, cy = cell >> 5, hackTile = (m.BackgroundChr[cell] - 0xA000) >> 5;
            Assert.InRange(hackTile, 0, 255);
            if (hackTile != tiles[cell])
            {
                bool isCrowd = Crowd(hackTile) && Crowd(tiles[cell]);
                bool isScore = cy >= 9 && cy < 15 && cx >= 8 && cx < 24;
                Assert.True(isCrowd || isScore, $"cell {cx},{cy}: the hack's tile {hackTile:X2}, the presentation's {tiles[cell]:X2}");
                if (isCrowd) crowd++; else score++;
                continue;
            }
            for (int y = cy * 8; y < cy * 8 + 8; y++)
                for (int x = cx * 8; x < cx * 8 + 8; x++)
                {
                    byte hack = Colour(m, y * 256 + x);
                    Assert.True(hack == picture![y * PpuFrame.Width + x], $"pixel {x},{y} (tile {hackTile:X2}): the hack {hack:X2}, the presentation {picture[y * PpuFrame.Width + x]:X2}");
                }
            same++;
        }
        Assert.Equal(0, crowd);
        Assert.True(same > 700, $"only {same} cells compared");
        output.WriteLine($"00/08 frame {Frames}: {same} cells pixel for pixel as T358's; other cells: crowd {crowd}, score {score}.");
    }

    /// <summary>
    /// E22.d: the hack's figure on 00/08 (its object of type 4 shown on screen: $7A00 = 4, $7A40 set; frame $7B60) frame by frame against
    /// <see cref="T358Players.StadiumFrame"/> for a visible figure of sprite set 4.
    /// </summary>
    [SkippableFact]
    public void HalfTimeFigureFramesAreTheHacks()
    {
        byte[] t358 = T358Rom();
        var m = new T358Machine(t358) { LatchedOuter = true, PlanarSprites = true, HideSprites = true };
        T358Menus.ToMatch(m);
        bool poked = false;
        int seen = 0, compared = 0;
        var ram = new byte[0x800];
        ram[0x59] = 8;
        ram[0x61 + 1] = 4;
        for (long i = 0; i < 3000 && seen < 400; i++)
        {
            int now = m.Ram[0x58] << 8 | m.Ram[0x59];
            m.Pads[0] = m.Pads[1] = (byte)(now == 0x0001 && i % 60 < 6 ? T358Menus.A : 0);
            if (!poked && now == 0x0002) { m.Poke(0x5C1, 0); m.Poke(0x5C0, 0); m.Poke(0x5BF, 3); poked = true; }
            m.RunFrame();
            if ((m.Ram[0x58] << 8 | m.Ram[0x59]) != 0x0008) continue;
            if (++seen < 4) continue;                                           // frames 1-3: the objects of play are left
            int figure = Enumerable.Range(0, 16).FirstOrDefault(o => m.Wram[0x1A40 + o] != 0 && m.Wram[0x1A00 + o] == 4, -1);
            if (figure < 0) continue;
            int hack = m.Wram[0x1B60 + figure];
            int ours = T358Players.StadiumFrame(ram, 1, seen);
            Assert.True(hack == 0x7F ? ours < 0 : hack == ours, $"00/08 frame {seen}: the hack's figure {hack:X2}, ours {ours:X2}");
            compared++;
        }
        Assert.True(compared > 380, $"only {compared} frames of {seen}");
        output.WriteLine($"00/08 figure: {compared} frames as T358's.");
    }

    [Fact]
    public void StadiumFiguresTakeTheHacksFrames()
    {
        var ram = new byte[0x800];
        ram[0x59] = 5;
        ram[0x61] = 4;
        Assert.Equal(-1, T358Players.StadiumFrame(ram, 0, 6));
        Assert.Equal(new[] { 0xE1, 0xE1, 0xEC, 0xE2, 0xEC, 0xE1 }, new[] { 7, 15, 16, 25, 34, 43 }.Select(f => T358Players.StadiumFrame(ram, 0, f)));
        ram[0x74] = 0x7F;
        Assert.Equal(-1, T358Players.StadiumFrame(ram, 0, 20));
        ram[0x74] = 0x83;
        ram[0x59] = 0x0A;
        Assert.Equal(-1, T358Players.StadiumFrame(ram, 0, 20));                // set 4 on the victory screen: not a figure
        ram[0x61] = 7;
        Assert.Equal(-1, T358Players.StadiumFrame(ram, 0, 20));
        ram[0x74] = 0x01;
        Assert.Equal(-1, T358Players.StadiumFrame(ram, 0, 20));
        ram[0x59] = 2;
        Assert.Equal(-1, T358Players.StadiumFrame(ram, 0, 20));
    }

    [SkippableTheory]
    [InlineData(5, 1, 5, 20)]
    [InlineData(5, 3, 5, 20)]
    [InlineData(5, 1, 4, 30)]
    [InlineData(5, 1, 4, 60)]
    [InlineData(10, 1, 4, 20)]
    [InlineData(10, 2, 5, 20)]
    [InlineData(10, 3, 5, 20)]
    public void ScoreScreensKeepBothStandsAndOnlyTheScorer(int sub, int gap, int scorer, int fps)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        byte[] hack = T358Rom();
        var image = Core.Sprites.T358SpriteImage.Parse(T358Sprites.PackFile(hack));
        int side = scorer & 1;
        var config = new MatchConfig(1, 0, team0: 0, team1: 3, simulationFps: fps);
        byte[] ram = MatchStarter.Start(config, rom, 7).Ram.ToArray();
        var players = T358Players.WithDefaultKits(image, new byte[192]);
        var p = new ClassicPresentation(LocalAssets.Rom.Chr)
        {
            Stadium = Art(hack), Sprites = new SpriteLayer { Players = players }
        };
        p.StepState.Rules = new MatchRules(config);
        p.InterruptsFromState(ram);
        byte[] pads = new byte[4];
        p.Step(ram, rom, pads, _ => { });
        ram[0x59] = 3;
        ram[0x5C] = 0x42;
        ram[0x4D6] = (byte)scorer;
        ram[0x52A + (side ^ 1)] = 0;
        ram[0x52A + side] = 1;
        ram[0x52E + side] = (byte)gap;
        p.Step(ram, rom, pads, _ => { });
        ram[0x4D6] = 0; // the celebration can already have changed the owner
        ram[0x59] = (byte)(sub - 1);
        ram[0x5C] = 0;
        int seen = 0, visible = 0;
        var scrolls = new HashSet<int>();
        var poses = new HashSet<string>();
        var crowds = new HashSet<string>();
        int frames = 60 / fps, duration = 60 * frames;
        for (int step = 0; step < 60; step++)
            p.Step(ram, rom, pads, picture =>
            {
                if (!p.StadiumRendered || ram[0x59] != sub) return;
                seen++;
                if (seen <= 2 * frames)
                {
                    Assert.DoesNotContain(picture.Pixels, v => v >= T358Players.FirstColour);
                    return;
                }
                if (seen == 2 * frames + 1)
                    for (int page = 0; page < 2; page++)
                        for (int y = 0; y < 18; y++)
                            for (int x = 0; x < 32; x++)
                            {
                                if (page == 1 && y >= 4 && x >= 4 && x < 28) continue; // scoreboard
                                int cell = page * 1024 + y * 32 + x;
                                Assert.Equal(hack[16 + 0x272010 + cell], p.State.Vram[p.State.VramIndex(0x2000 + cell)]);
                            }
                crowds.Add(Convert.ToHexString(p.State.Vram.AsSpan(0, 18 * 32)) +
                    Convert.ToHexString(p.State.Vram.AsSpan(1024, 18 * 32)));
                scrolls.Add(p.StadiumScrollX);
                var pixels = picture.Pixels.Where(v => v >= T358Players.FirstColour).ToArray();
                if (sub == 5 && side == 1 && seen % 25 == 0)
                    Assert.Equal(new[] { 241, 258, 288, 320, 360, 396, 432 }[seen / 25 - 1], p.StadiumScrollX);
                if (sub == 5 && side == 0 && seen == 50 * frames + 1)
                    Assert.Equal(115, p.StadiumScrollX);
                if (pixels.Length == 0) return;
                Assert.Equal(5, sub);
                Assert.Contains(pixels, v => (v - T358Players.FirstColour) / 16 == scorer);
                poses.Add(Convert.ToHexString(pixels));
                visible++;
            });
        output.WriteLine($"frames {seen}, runner {visible}, poses {poses.Count}, scroll {scrolls.Count}, crowd {crowds.Count}");
        Assert.Equal(duration, seen);
        Assert.Equal(sub == 5 ? duration - 2 * frames : 0, visible);
        Assert.Equal(sub == 5, poses.Count >= 3 && scrolls.Count > 10);
        Assert.Equal(gap >= 2, crowds.Count > 1);
    }

    [SkippableFact]
    public void GoalBandIsTheHacks()
    {
        byte[] t358 = T358Rom();
        StadiumArt art = Art(t358);
        var m = new T358Machine(t358) { LatchedOuter = true, PlanarSprites = true, HideSprites = true };
        T358Menus.ToMatch(m);
        int seen = 0, checkedFrames = 0;
        var band = new byte[PpuFrame.Width * StadiumArt.BandLines];
        for (long i = 0; i < 9000 && seen < 195; i++)                       // from frame 196 the hack fades its RGB colours
        {
            int now = m.Ram[0x58] << 8 | m.Ram[0x59];
            m.Pads[0] = m.Pads[1] = (byte)(now == 0x0001 && i % 60 < 6 ? T358Menus.A : 0);
            if (now == 0x0002) m.Pads[0] = (byte)(0x80 | (i % 24 < 4 ? 0x02 : 0));   // run right and shoot (B): a goal
            m.RunFrame();
            if ((m.Ram[0x58] << 8 | m.Ram[0x59]) != 0x0003) continue;
            seen++;
            if (seen < 8) continue;                                               // frames 1-7: the attributes of the HUD's last lines are left
            art.RenderBand(seen, band, PpuFrame.Width, 0, StadiumArt.BandLines);
            for (int y = 0; y < 53; y++)                                          // lines 237-239: the hack's overscan
                for (int x = 0; x < PpuFrame.Width; x++)
                {
                    byte hack = Colour(m, (StadiumArt.BandTop + y) * 256 + x);
                    Assert.True(hack == band[y * PpuFrame.Width + x], $"band frame {seen}, pixel {x},{y}: the hack {hack:X2}, ours {band[y * PpuFrame.Width + x]:X2}");
                }
            checkedFrames++;
        }
        Assert.True(checkedFrames > 150, $"only {checkedFrames} band frames");
        output.WriteLine($"GOAL! band: {checkedFrames} frames equal to T358's.");
    }

    [SkippableFact]
    public void DrawAfterBothOvertimeHalvesUsesTheModernWalkBeforePenalties()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var hack = T358Rom();
        var image = Core.Sprites.T358SpriteImage.Parse(T358Sprites.PackFile(hack));
        var config = new MatchConfig(1, 0, overtime: true, penalties: true);
        byte[] ram = MatchStarter.Start(config, rom, 7).Ram.ToArray();
        var p = new ClassicPresentation(LocalAssets.Rom.Chr)
        {
            Stadium = Art(hack),
            Sprites = new SpriteLayer { Players = T358Players.WithDefaultKits(image, new byte[192]) }
        };
        p.StepState.Rules = new MatchRules(config);
        p.InterruptsFromState(ram);
        var pads = new byte[4];
        p.Step(ram, rom, pads, _ => { });
        ram[0x559] = 3;
        ram[0x52E] = ram[0x52F] = 2;
        ram[0x59] = 3;
        ram[0x5C] = 0x40;
        ram[0x5E2] = 0x40;
        int visible = 0;
        for (int i = 0; i < 360 && (ram[0x57] & 0x20) == 0; i++)
            p.Step(ram, rom, pads, picture =>
            {
                if (ram[0x59] != 0x0C) return;
                Assert.Equal(2, ram[0x52E]);
                Assert.Equal(2, ram[0x52F]);
                if (picture.Pixels.Any(v => v >= T358Players.FirstColour)) visible++;
            });
        Assert.True(visible > 0);
        Assert.NotEqual(0, ram[0x57] & 0x20);
    }
}
