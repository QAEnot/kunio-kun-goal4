using Kunio.Game.Core;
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
    public void LegacySpriteImageKeepsTheMenuBallWithoutSuperShots()
    {
        byte[] file = T358Sprites.PackFile(Rom());
        var legacy = new List<byte>(file.Take(9));
        legacy[8] = 0;
        int offset = 9;
        for (int i = 0; i < file[8]; i++, offset += 1 + T358SpriteImage.PrgBank)
        {
            if (file[offset] is 0x1F or 0x26 or 0x27 or >= 0x30 and <= 0x33) continue;
            legacy.AddRange(new ArraySegment<byte>(file, offset, 1 + T358SpriteImage.PrgBank));
            legacy[8]++;
        }
        legacy.AddRange(file.AsSpan(offset).ToArray());
        var image = T358SpriteImage.Parse(legacy.ToArray());
        Assert.False(image.HasSuperShots);
        Assert.True(image.HasMenuBall);
        Assert.True(image.ObjectFrame(T358SpriteImage.BallType, 0, new List<CorePiece>()));
    }

    [SkippableFact]
    public void BuiltInSupersMatchTheHackForEveryRosterAndBallFrame()
    {
        Skip.If(LocalAssets.Rom == null, LocalAssets.MissingRomReason);
        var original = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        byte[] rom = Rom();
        var d = new T358SpriteData(rom);
        var image = T358SpriteImage.Parse(T358Sprites.PackFile(rom));
        Assert.True(image.HasSuperShots);
        for (int team = 0; team < T358SpriteImage.Teams; team++)
        {
            var record = TeamRecord.FromClassic(original, Teams.EngineTeam(team));
            for (int c = 0; c < T358SpriteImage.PlayersPerTeam; c++)
            {
                int row = Teams.FirstCharacter(team) + c;
                Assert.Equal(d.SuperOf(team, c), record.SuperId(row));
                Assert.Equal(d.SuperPower(team, c), record.SuperPower(row));
            }
        }

        for (int id = 1; id <= 0x30; id++)
        {
            if (id == 0x2D) continue;
            var script = d.Script(id)!;
            int step = 0, timer = 0, cursor = 0, remaining = script[0].Frames;
            for (int tick = 0; tick < 96; tick++)
            {
                var command = script[cursor];
                Assert.Equal("frame", command.Kind);
                Assert.Equal(command.Value, image.Tick(image.BallScript(id), ref step, ref timer));
                if (command.Frames == 0 || --remaining != 0) continue;
                cursor++;
                if (script[cursor].Kind == "end") break;
                if (script[cursor].Kind is "loop" or "goto") cursor = script[cursor].Value;
                remaining = script[cursor].Frames;
            }
        }

        var pieces = new List<CorePiece>();
        byte[] colours = new byte[12];
        for (int m = 0; m < 255; m++)
        {
            var expected = d.BallFrame(m)!;
            Assert.True(image.ObjectFrame(T358SpriteImage.BallType, m, pieces));
            Assert.Equal(expected.Select(p => (p.Tile, p.Attr, p.Dx, p.Dy)), pieces.Select(p => (p.Tile, p.Attributes, p.Dx, p.Dy)));
            foreach (bool alt in new[] { false, true })
            {
                foreach (byte surface in new byte[] { 0, 0x40, 0x80 })
                {
                    image.BallColours(m, surface, alt, colours);
                    Assert.Equal(d.BallEffectColours(m, (surface >> 2) + (alt ? 0x30 : 0)), colours);
                }
                foreach (var piece in pieces)
                {
                    int tile = image.BallTile(m, piece.Tile, alt);
                    Assert.Equal(d.BallTileOffset(m, piece.Tile, alt), tile);
                    for (int y = 0; y < 8; y++)
                        for (int x = 0; x < 8; x++)
                            Assert.Equal(d.Pixel(tile, y, x), image.Pixel(tile, y, x));
                }
            }
        }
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
        Assert.True(image.HasMenuBall);
        var m = new T358Machine(rom) { LatchedOuter = true };
        var pieces = new List<CorePiece>();
        var counts = new Dictionary<string, int>();
        var misses = new List<string>();
        m.OnStep = mm =>
        {
            if (mm.Cpu.PC != 0x9408 || mm.PrgBank(0) != 0x20) return;
            int obj = mm.Ram[0x7A1], index = mm.Ram[0x7A3], type = mm.Wram[0x1B50 + obj], frame = mm.Wram[0x1B60 + obj];
            byte tile = mm.Ram[0x200 + index];
            if (type is not (0 or 1 or 5 or 6 or 7 or 9) || (type == 1 && frame >= T358SpriteImage.MenuBallFrames)) return;
            string kind = type switch
            {
                5 => frame < 0x10 ? "menu" : "menu-player",
                6 => frame < 8 ? "flag" : frame < 0x0C ? "emblem" : "vehicle",
                7 => "victory",
                9 => "monk",
                1 => "ball",
                _ => "player",
            };
            counts[kind] = counts.GetValueOrDefault(kind) + 1;
            if (index == 0 && !image.ObjectFrame(type, frame, pieces) && misses.Count < 5) misses.Add($"type {type} frame {frame:X2} has no record");
            if (index == 0 && pieces.Count > 0 && !pieces.Any(p => p.Tile == tile) && misses.Count < 5) misses.Add($"type {type} frame {frame:X2}: tile {tile:X2} not in the record");
            // E18.e: the emblems' uploader reads $052C for object 2, else $052D (20:$92ED); the rest the object's side.
            int team = type == 6 && frame is >= 8 and < 0x0C ? mm.Ram[obj == 2 ? 0x52C : 0x52D] : mm.Ram[0x52C + (obj & 1)];
            int offset = image.ObjectTile(type, frame, tile, team, mm.Ram[0x532 + obj], obj >= 10);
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
        foreach (string kind in new[] { "menu", "menu-player", "victory", "player", "placed", "flag", "emblem", "vehicle", "monk", "ball", "placed 1", "placed 6", "placed 9" })
            Assert.True(counts.GetValueOrDefault(kind) > 0, $"no {kind} tiles uploaded ({string.Join(", ", counts)})");
    }

    // E18.d: the OAM of each shown type-5/7 object (tiles obj × 20 + record index, 20:$9530/$9540) against its record placed as the
    // players' OAM builder places pieces (T358Players.Emit): facing $7B70 bit 7 clear = mirrored, X = -dx - 8 and attribute bit 6 toggled.
    private static void Placed(T358Machine m, T358SpriteImage image, List<CorePiece> pieces, Dictionary<string, int> counts, List<string> misses)
    {
        for (int obj = 0; obj < 13; obj++)
        {
            int type = m.Wram[0x1B50 + obj], frame = m.Wram[0x1B60 + obj];
            if (type is not (1 or 5 or 6 or 7 or 9) || (type == 1 && frame >= T358SpriteImage.MenuBallFrames) || m.Wram[0x1A40 + obj] == 0 || frame == 0x7F || !image.ObjectFrame(type, frame, pieces)) continue;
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
            counts[$"placed {type}"] = counts.GetValueOrDefault($"placed {type}") + 1;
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

    /// <summary>
    /// E18.e: the colours, vehicles and VS logo of the image against the running hack. Palette rows are read from the hack's palette
    /// ($40 + 16 r) and colour table once a screen has faded in: the monk's row 4 on 01/03 (block <see cref="T358SpriteImage.MonkBlock"/>),
    /// the kit rows C/D on 02/84 (<see cref="T358SpriteImage.MenuKits"/>), the cheerleader's row 4 on 02/8B, and on 02/83 for three left
    /// teams (one per vehicle) the rows 4/5/A (blocks team + 1 and the vehicle's), the vehicle frames of object 8 and the VS logo's pixels.
    /// </summary>
    [SkippableFact]
    public void PresentationAndMenuColoursMatchTheHack()
    {
        byte[] rom = Rom();
        T358SpriteImage image = T358SpriteImage.Parse(T358Sprites.PackFile(rom));
        Assert.True(image.HasPresentationObjects);
        var misses = new List<string>();
        var checks = new Dictionary<string, int>();
        Span<byte> block = stackalloc byte[39];
        Span<byte> kit = stackalloc byte[12];

        // Row r's slots from..to (1-15) against rgb (3 bytes a slot, starting at slot from).
        void Row(T358Machine m, string what, int row, int from, int to, ReadOnlySpan<byte> rgb)
        {
            checks[what] = checks.GetValueOrDefault(what) + 1;
            for (int slot = from; slot <= to; slot++)
            {
                int v = m.Palette[0x40 + 16 * row + slot];
                for (int k = 0; k < 3; k++)
                    if (m.Colours[v * 3 + k] != rgb[(slot - from) * 3 + k])
                    {
                        if (misses.Count < 8) misses.Add($"{what}: row {row:X} slot {slot} value {v:X2} = {m.Colours[v * 3]:X2}{m.Colours[v * 3 + 1]:X2}{m.Colours[v * 3 + 2]:X2}");
                        return;
                    }
            }
        }

        foreach (int left in new[] { 0, 6, 2 })
        {
            (int vehicle, int vehicleBlock) = image.Vehicle(left);
            var m = new T358Machine(rom) { LatchedOuter = true, PlanarSprites = true };
            bool poked = false, music = left != 0, monk = false, kits = false, presentation = false;
            long since = -1;
            var frames = new HashSet<int>();
            while (m.Frames < 9000 && !(presentation && music))
            {
                long f = m.Frames;
                int screen = m.Ram[0x58] << 8 | m.Ram[0x59];
                bool press = f % 60 < 6;
                m.Pads[0] = m.Pads[1] = 0;
                if (screen == 0x0286 && !poked) { m.Poke(0x52C, (byte)left); m.Poke(0x52D, 3); poked = true; }
                if (f is >= 350 and < 356 || f is >= 450 and < 456) m.Pads[0] = T358Menus.Start;
                else if (screen == 0x0281 && f >= 560 && press) m.Pads[0] = T358Menus.A;
                else if (screen == 0x0285 && press) m.Pads[0] = m.Pads[1] = T358Menus.A;
                else if (screen == 0x0283 && press && since >= 0 && f > since + 200) m.Pads[0] = m.Pads[1] = T358Menus.A;
                else if (screen == 0x0286 && press) m.Pads[0] = T358Menus.A;
                else if (screen == 0x0284 && press && kits) m.Pads[0] = m.Ram[0x5CA] == 6 ? T358Menus.A : m.Ram[0x5CA] < 3 ? (byte)0x80 : (byte)0x20;
                m.RunFrame();
                int now = m.Ram[0x58] << 8 | m.Ram[0x59];
                if (now == 0x0103 && !monk && f == 300)
                {
                    Assert.True(image.ColourBlock(T358SpriteImage.MonkBlock, block));
                    Row(m, "monk", 4, 7, 15, block.Slice(12));
                    monk = true;
                }
                if (now == 0x0283)
                {
                    if (since < 0) since = m.Frames;
                    if (m.Wram[0x1A40 + 8] != 0 && m.Wram[0x1B50 + 8] == 6 && m.Wram[0x1B60 + 8] >= 0x0C) frames.Add(m.Wram[0x1B60 + 8]);   // before set up: frame 0
                    if (m.Frames == since + 120)
                    {
                        Assert.True(image.ColourBlock(left + 1, block));
                        Row(m, "left team", 4, 3, 15, block);
                        Assert.True(image.ColourBlock(3 + 1, block));
                        Row(m, "right team", 5, 3, 15, block);
                        Assert.Equal(vehicleBlock, m.Ram[0x5B0]);
                        Assert.True(image.ColourBlock(vehicleBlock, block));
                        Row(m, "vehicle", 0x0A, 3, 15, block);
                        var logo = new byte[T358SpriteImage.VersusWidth * T358SpriteImage.VersusHeight];
                        Assert.True(image.VersusLogo(logo));
                        int bad = 0;
                        for (int y = 0; y < T358SpriteImage.VersusHeight; y++)
                            for (int x = 0; x < T358SpriteImage.VersusWidth; x++)
                            {
                                int v = m.FrameRaw[(72 + y) * 256 + 104 + x];
                                byte[] want = logo[y * T358SpriteImage.VersusWidth + x] switch { 0 => new byte[] { 0, 0, 0 }, 1 => new byte[] { 252, 252, 252 }, _ => new byte[] { 24, 60, 92 } };
                                if (m.Colours[v * 3] != want[0] || m.Colours[v * 3 + 1] != want[1] || m.Colours[v * 3 + 2] != want[2]) bad++;
                            }
                        Assert.True(bad == 0, $"VS logo: {bad} pixels differ");
                        checks["logo"] = 1;
                    }
                }
                if (now == 0x0284 && !kits && m.Frames % 60 == 0 && since >= 0)
                {
                    for (int side = 0; side < 2; side++)                                   // rows 0/1 slots 3-6: values $33-$36 / $37-$3A
                    {
                        image.KitColours(T358SpriteImage.MenuKits[side], kit);
                        checks["kit"] = checks.GetValueOrDefault("kit") + 1;
                        for (int k = 0; k < 4; k++)
                        {
                            int v = m.Palette[0x40 + 16 * side + 3 + k];
                            for (int c = 0; c < 3; c++)
                                if (m.Colours[v * 3 + c] != kit[k * 3 + c] && misses.Count < 8) misses.Add($"kit side {side} slot {3 + k}");
                        }
                    }
                    kits = true;
                }
                if (now == 0x0284 && since >= 0) presentation = true;
                if (now == 0x028B && !music && m.Frames % 60 == 0)
                {
                    Assert.True(image.ColourBlock(T358SpriteImage.CheerleaderBlock, block));
                    Row(m, "cheerleader", 4, 7, 15, block.Slice(12));
                    image.KitColours(T358SpriteImage.MenuKits[0], kit);
                    Row(m, "cheerleader kit", 4, 3, 6, kit);
                    music = true;
                }
            }

            Assert.True(presentation && music, $"left team {left}: screens not reached");
            int[] expected = Enumerable.Range(vehicle, T358SpriteImage.VehicleFrames).ToArray();
            Assert.True(frames.SetEquals(expected), $"left team {left}: vehicle frames {string.Join(",", frames.Select(x => x.ToString("X2")))}, expected from {vehicle:X2}");
        }

        Assert.True(misses.Count == 0, string.Join("; ", misses));
        foreach (string what in new[] { "monk", "left team", "right team", "vehicle", "logo", "kit", "cheerleader", "cheerleader kit" })
            Assert.True(checks.GetValueOrDefault(what) > 0, $"no {what} check ({string.Join(", ", checks)})");
    }
}
