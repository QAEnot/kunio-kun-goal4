using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Nes.Oracle.T358;
using Xunit;
using CorePiece = Kunio.Game.Core.Sprites.T358Piece;

namespace Kunio.Nes.Oracle.Tests;

/// <summary>
/// E16.c: the pack's sprite image (<see cref="T358SpriteImage"/>) against the research model (<see cref="T358SpriteData"/>) and the
/// running hack (<see cref="T358Machine"/>): records, tiles, colours, the frame the hack's interpreter writes and the facing it mirrors
/// by. Private ROM; skipped when absent.
/// </summary>
public sealed class T358SpriteImageTests
{
    private static byte[] Rom()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Private T358 ROM not available.");
        return File.ReadAllBytes(path);
    }

    [SkippableFact]
    public void ImageHoldsTheRecordsTilesAndColoursOfEveryPlayer()
    {
        byte[] rom = Rom();
        var d = new T358SpriteData(rom);
        byte[] file = T358Sprites.PackFile(rom);
        T358SpriteImage image = T358SpriteImage.Parse(file);
        var pieces = new List<CorePiece>();
        int frames = 0, tiles = 0;
        for (int m = 0; m < 256; m++)
        {
            var expected = d.PlayerFrame(m);
            Assert.Equal(expected != null, image.PlayerFrame(m, pieces));
            if (expected == null) continue;
            frames++;
            Assert.Equal(expected.Select(p => (p.Tile, p.Attr, p.Dx, p.Dy)), pieces.Select(p => (p.Tile, p.Attributes, p.Dx, p.Dy)));
            foreach (CorePiece p in pieces)
                for (int team = 0; team < T358SpriteImage.Teams; team++)
                    for (int character = 0; character < T358SpriteImage.PlayersPerTeam; character++)
                        foreach (bool keeper in new[] { false, true })
                        {
                            int chr = d.PlayerTileOffset(team, character, m, p.Tile, keeper), own = image.PlayerTile(team, character, m, p.Tile, keeper);
                            Assert.Equal(chr, own);
                            for (int row = 0; row < 8; row += 3)
                                for (int col = 0; col < 8; col += 3)
                                    Assert.Equal(d.Pixel(chr, row, col), image.Pixel(own, row, col));
                            tiles++;
                        }
        }

        Assert.Equal(148, frames);
        Assert.True(tiles > 100000, $"{tiles} tiles compared");
        Span<byte> colours = stackalloc byte[15];
        for (int team = 0; team < T358SpriteImage.Teams; team++)
            for (int character = 0; character < T358SpriteImage.PlayersPerTeam; character++)
            {
                image.CharacterColours(team, character, colours);
                Assert.Equal(d.CharacterColours(team, character), colours.ToArray());
            }

        Assert.Throws<FormatException>(() => T358SpriteImage.Parse(file.AsSpan(0, file.Length - 1)));
        byte[] bad = (byte[])file.Clone();
        bad[0] = (byte)'X';
        Assert.Throws<FormatException>(() => T358SpriteImage.Parse(bad));
    }

    [SkippableTheory]
    [InlineData(13, 12)]   // Korea against Senegal (the developer's case, 2026-12-02)
    [InlineData(0, 1)]     // Japan 1 against Japan 2
    public void ScriptFramesAndFacingMatchTheMachine(int team0, int team1)
    {
        byte[] rom = Rom();
        T358SpriteImage image = T358SpriteImage.Parse(T358Sprites.PackFile(rom));
        var m = new T358Machine(rom);
        T358Menus.ToMatch(m, team0, team1);
        int frames = 0, frameMisses = 0, faced = 0, faceMisses = 0, ballMisses = 0;
        var misses = new List<string>();
        m.OnStep = mm =>
        {
            if (mm.Cpu.PC == 0x9D5E && mm.PrgBank(0) == 0x0C && mm.Cpu.X < 12 && Field(mm))
            {
                // 0C:$9D5E STA $7B70,X: the facing the OAM builder mirrors by.
                faced++;
                int x0 = mm.Cpu.X, state = mm.Ram[0x486 + x0];
                bool ball = (state & 0x40) != 0 && ((state & 0x80) != 0 || (state & 0x08) == 0) && (mm.Ram[0x465] & 0x7F) == 9;
                if ((T358SpriteImage.Facing(mm.Ram, x0) & 0x80) != (mm.Cpu.A & 0x80) && ball) ballMisses++;
                else if ((T358SpriteImage.Facing(mm.Ram, x0) & 0x80) != (mm.Cpu.A & 0x80))
                {
                    faceMisses++;
                    if (misses.Count < 5) misses.Add($"facing of object {mm.Cpu.X}: {mm.Cpu.A:X2}, 486 {mm.Ram[0x486 + mm.Cpu.X]:X2} 465 {mm.Ram[0x465]:X2} 4A3 {mm.Ram[0x4A3 + mm.Cpu.X]:X2}");
                }
            }
            // 1C:$807E STA $7A20,X: the frame the interpreter picked; its step is $94,X.
            if (mm.Cpu.PC != 0x807E || mm.PrgBank(0) != 0x1C || mm.Cpu.X >= 12 || !Field(mm)) return;
            int x = mm.Cpu.X;
            byte expected = image.FrameAt(image.PlayerScript(mm.Ram[0x459 + x], mm.Ram[0x46C + x]), mm.Ram[0x94 + x]);
            frames++;
            if (expected == mm.Cpu.A) return;
            frameMisses++;
            if (misses.Count < 5) misses.Add($"object {x} index {mm.Ram[0x459 + x]:X2} direction {mm.Ram[0x46C + x]} step {mm.Ram[0x94 + x]}: {mm.Cpu.A:X2}, expected {expected:X2}; script ${mm.Ram[0x2D]:X2}{mm.Ram[0x2C]:X2} table ${mm.Ram[0x31]:X2}{mm.Ram[0x30]:X2} ours ${image.PlayerScript(mm.Ram[0x459 + x], mm.Ram[0x46C + x]):X4} 79E {mm.Ram[0x79E]:X2}");
        };
        uint seed = 99;
        for (int f = 0; f < 3000; f++)
        {
            seed = seed * 1103515245 + 12345;
            int phase = f % 40;
            m.Pads[0] = (byte)(phase < 20 ? (seed >> 16 & 0xF0) | (phase % 10 < 3 ? (seed >> 24 & 3) : 0) : 0);
            m.RunFrame();
        }

        Assert.True(frames > 1000, $"{frames} frames written");
        Assert.True(frameMisses == 0, $"{frameMisses} of {frames} frames differ: {string.Join("; ", misses)}");
        Assert.True(faced > 5000, $"{faced} facings written");
        Assert.True(faceMisses == 0, $"{faceMisses} of {faced} facings differ: {string.Join("; ", misses)}");
        // Facing the ball: the hack compares its own copies of the X positions ($78A0/$78C0, $78AC/$78CC); with the ball and the
        // player at almost the same X they can disagree with the original's $0314/$0327 (hypothesis: the copies lag).
        Assert.True(ballMisses * 100 < faced, $"{ballMisses} of {faced} facings towards the ball differ");
    }

    // The match screen in play, where the modern view draws the field (ClassicPresentation.RenderField): the score sub-screens
    // ($59 = 5, >= 8) animate the players with other tables (the hack's $9200 after a goal).
    private static bool Field(T358Machine m) => m.Ram[0x58] == 0 && m.Ram[0x59] != 5 && m.Ram[0x59] < 8;

    [Fact]
    public void EngineTeamsMapBackToTheTeams()
    {
        for (int team = 0; team < MatchConfig.TeamCount; team++)
            for (int character = 0; character < 6; character++)
                Assert.Equal((team, character), Teams.FromEngine(Teams.EngineTeam(team), Teams.FirstCharacter(team) + character));
        Assert.Equal((Teams.Japan1, 2), Teams.FromEngine(4, 2));                // ids 4, 8, 12 repeat Japan's roster
        Assert.Equal((Teams.Japan2, 1), Teams.FromEngine(12, 7));
    }

    /// <summary>
    /// E18.d: every tile the hack uploads for an object on the menus (main menu, team select, settings, presentation, locker room, music)
    /// equals the image's <see cref="T358SpriteImage.ObjectTile"/> of the object's type, frame, team and character, and the tile list equals
    /// <see cref="T358SpriteImage.ObjectFrame"/>'s pieces. Read at 20:$9408, after the copier 20:$9450 put the tile's 32 bytes at $0240.
    /// </summary>
    [SkippableFact]
    public void MenuObjectsMatchTheUploader()
    {
        byte[] rom = Rom();
        T358SpriteImage image = T358SpriteImage.Parse(T358Sprites.PackFile(rom));
        Assert.True(image.HasMenuObjects);
        var m = new T358Machine(rom) { LatchedOuter = true };
        var pieces = new List<CorePiece>();
        var counts = new Dictionary<string, int>();
        var misses = new List<string>();
        m.OnStep = mm =>
        {
            if (mm.Cpu.PC != 0x9408 || mm.PrgBank(0) != 0x20) return;
            int obj = mm.Ram[0x7A1], index = mm.Ram[0x7A3], type = mm.Wram[0x1B50 + obj], frame = mm.Wram[0x1B60 + obj];
            byte tile = mm.Ram[0x200 + index];
            if (type is not (0 or 5 or 7)) return;
            string kind = type == 5 ? (frame < 0x10 ? "menu" : "menu-player") : type == 7 ? "victory" : "player";
            counts[kind] = counts.GetValueOrDefault(kind) + 1;
            if (index == 0 && !image.ObjectFrame(type, frame, pieces) && misses.Count < 5) misses.Add($"type {type} frame {frame:X2} has no record");
            if (index == 0 && pieces.Count > 0 && !pieces.Any(p => p.Tile == tile) && misses.Count < 5) misses.Add($"type {type} frame {frame:X2}: tile {tile:X2} not in the record");
            int offset = image.ObjectTile(type, frame, tile, mm.Ram[0x52C + (obj & 1)], mm.Ram[0x532 + obj], obj >= 10);
            for (int row = 0; row < 8; row++)
                for (int col = 0; col < 8; col++)
                {
                    int bit = 7 - col, a = 0x240 + row;
                    int theirs = (mm.Ram[a] >> bit & 1) | (mm.Ram[a + 8] >> bit & 1) << 1 | (mm.Ram[a + 16] >> bit & 1) << 2 | (mm.Ram[a + 24] >> bit & 1) << 3;
                    if (theirs == image.Pixel(offset, row, col)) continue;
                    if (misses.Count < 5) misses.Add($"{kind} object {obj} type {type} frame {frame:X2} tile {tile:X2}: pixel ({col},{row}) {theirs} vs {image.Pixel(offset, row, col)}");
                    counts["miss"] = counts.GetValueOrDefault("miss") + 1;
                    row = 8;
                    break;
                }
        };
        bool music = false;
        while (m.Frames < 9000 && !(music && m.Ram[0x59] == 0x8B && m.Frames % 600 == 0))
        {
            long f = m.Frames;
            int screen = m.Ram[0x58] << 8 | m.Ram[0x59];
            bool press = f % 60 < 6;
            m.Pads[0] = m.Pads[1] = 0;
            if (f is >= 350 and < 356 || f is >= 450 and < 456) m.Pads[0] = T358Menus.Start;
            else if (screen == 0x0281 && f >= 560 && press) m.Pads[0] = T358Menus.A;
            else if (screen is 0x0285 or 0x0283 && press) m.Pads[0] = m.Pads[1] = T358Menus.A;
            else if (screen == 0x0286 && press) m.Pads[0] = T358Menus.A;
            else if (screen == 0x0284 && press) m.Pads[0] = m.Ram[0x5CA] == 6 ? T358Menus.A : m.Ram[0x5CA] < 3 ? (byte)0x80 : (byte)0x20;
            else if (screen == 0x028B) music = true;
            m.RunFrame();
            if (m.Frames % 30 == 0) Placed(m, image, pieces, counts, misses);
        }

        Assert.True(music, "no music screen");
        Assert.True(misses.Count == 0, $"{counts.GetValueOrDefault("miss")} tiles differ: {string.Join("; ", misses)}");
        foreach (string kind in new[] { "menu", "menu-player", "victory", "player", "placed" })
            Assert.True(counts.GetValueOrDefault(kind) > 0, $"no {kind} tiles uploaded ({string.Join(", ", counts)})");
    }

    // E18.d: the OAM of each shown type-5/7 object (tiles obj × 20 + record index, 20:$9530/$9540) against its record placed as the
    // players' OAM builder places pieces (T358Players.Emit): facing $7B70 bit 7 clear = mirrored, X = -dx - 8 and attribute bit 6 toggled.
    private static void Placed(T358Machine m, T358SpriteImage image, List<CorePiece> pieces, Dictionary<string, int> counts, List<string> misses)
    {
        for (int obj = 0; obj < 13; obj++)
        {
            int type = m.Wram[0x1B50 + obj], frame = m.Wram[0x1B60 + obj];
            if (type is not (5 or 7) || m.Wram[0x1A40 + obj] == 0 || frame == 0x7F || !image.ObjectFrame(type, frame, pieces)) continue;
            bool mirrored = (m.Wram[0x1B70 + obj] & 0x80) == 0;
            var oam = new List<(int Tile, int X, int Y, int Attr)>();
            for (int i = 0; i < 256; i++)
            {
                int tile = m.Oam[0x100 + i];
                if (m.Oam[i] < 0xEF && tile >= obj * 20 && tile < obj * 20 + pieces.Count) oam.Add((tile, m.Oam[0x300 + i], m.Oam[i], m.Oam[0x200 + i]));
            }
            if (oam.Count == 0) continue;
            oam.Sort((a, b) => a.Tile.CompareTo(b.Tile));
            string what = $"type {type} frame {frame:X2} object {obj} facing {m.Wram[0x1B70 + obj]:X2}";
            counts[$"facing {type}/{m.Wram[0x1B70 + obj] & 0x80:X2}"] = counts.GetValueOrDefault($"facing {type}/{m.Wram[0x1B70 + obj] & 0x80:X2}") + 1;
            if (oam.Count != pieces.Count) { counts["ambiguous"] = counts.GetValueOrDefault("ambiguous") + 1; continue; }   // other sprites share the tile numbers
            int? ox = null, oy = null;
            for (int k = 0; k < pieces.Count; k++)
            {
                CorePiece p = pieces[k];
                int dx = mirrored ? -p.Dx - 8 : p.Dx, attr = (p.Attributes ^ (mirrored ? 0x40 : 0)) & 0xC0;
                ox ??= (oam[k].X - dx) & 0xFF;
                oy ??= (oam[k].Y - p.Dy) & 0xFF;
                if (((oam[k].X - dx) & 0xFF) != ox || ((oam[k].Y - p.Dy) & 0xFF) != oy || (oam[k].Attr & 0xC0) != attr)
                {
                    if (misses.Count < 5) misses.Add($"{what} piece {k}: OAM x {oam[k].X} y {oam[k].Y} attr {oam[k].Attr:X2}, dx {dx} dy {p.Dy} attr {attr:X2}");
                    break;
                }
            }
            counts["placed"] = counts.GetValueOrDefault("placed") + 1;
        }
    }

    /// <summary>E14.q: every team's emblem from the image equals the hack's presentation screen (02/83), 240 frames in: the left team's
    /// at (32, 48), the right team's at (160, 48).</summary>
    [SkippableFact]
    public void EmblemsMatchThePresentationScreen()
    {
        byte[] rom = Rom();
        T358SpriteImage image = T358SpriteImage.Parse(T358Sprites.PackFile(rom));
        var own = new byte[T358SpriteImage.EmblemSize * T358SpriteImage.EmblemSize * 3];
        for (int team0 = 0; team0 < T358SpriteImage.Teams; team0 += 2)
        {
            int team1 = team0 + 1;
            var m = new T358Machine(rom) { PlanarSprites = true, LatchedOuter = true };
            bool poked = false;
            long first = -1;
            while (first < 0 || m.Frames < first + 240)
            {
                Assert.True(m.Frames < 6000, "no presentation screen");
                int screen = m.Ram[0x58] << 8 | m.Ram[0x59];
                long f = m.Frames;
                m.Pads[0] = m.Pads[1] = 0;
                if (screen == 0x0286 && !poked) { m.Poke(0x52C, (byte)team0); m.Poke(0x52D, (byte)team1); poked = true; }
                bool press = f % 60 < 6;
                if (f is >= 350 and < 356 || f is >= 450 and < 456) m.Pads[0] = T358Menus.Start;
                else if (screen == 0x0281 && f >= 560 && press) m.Pads[0] = T358Menus.A;
                else if (screen == 0x0285 && press) m.Pads[0] = m.Pads[1] = T358Menus.A;
                else if (screen == 0x0286 && press) m.Pads[0] = T358Menus.A;
                m.RunFrame();
                if (screen == 0x0283 && first < 0) first = m.Frames;
            }

            foreach (var (team, left) in new[] { (team0, 32), (team1, 160) })
            {
                Assert.True(image.Emblem(team, own));
                int bad = 0;
                for (int y = 0; y < T358SpriteImage.EmblemSize; y++)
                    for (int x = 0; x < T358SpriteImage.EmblemSize; x++)
                    {
                        int v = m.FrameRaw[(48 + y) * 256 + left + x];
                        for (int k = 0; k < 3; k++)
                            if (m.Colours[v * 3 + k] != own[(y * T358SpriteImage.EmblemSize + x) * 3 + k]) { bad++; break; }
                    }

                Assert.True(bad == 0, $"team {team}: {bad} pixels differ");
            }
        }
    }
}
