using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Sprites;
using Kunio.Nes.Oracle.T358;
using Xunit;
using CorePiece = Kunio.Game.Core.Sprites.T358Piece;

namespace Kunio.Nes.Oracle.Tests;

/// <summary>
/// E18.q: the pack's intro (<see cref="T358Intro"/>) against the running hack from power-on: every frame's background (pictures, colour
/// sets, fades, the logo's shine), the boy's and the monk's frames, tiles, places and colours, and Start on the story page (fade out,
/// the title fading in). Private ROM; skipped when absent.
/// </summary>
public sealed class T358IntroTests
{
    private const int Opened = 31;                                              // the frame 01/01 opens after power-on

    private static byte[] Rom()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Private T358 ROM not available.");
        return File.ReadAllBytes(path);
    }

    private static int Screen(T358Machine m) => m.Ram[0x58] << 8 | m.Ram[0x59];

    // Pixels of the frame (without sprites) that differ from the expected RGB.
    private static int Differ(T358Machine m, Func<int, int, (byte R, byte G, byte B)> expected, out string first)
    {
        int bad = 0;
        first = "";
        for (int y = 0; y < T358Intro.Height; y++)
            for (int x = 0; x < T358Intro.Width; x++)
            {
                int v = m.FrameRaw[y * 256 + x];
                (byte r, byte g, byte b) = expected(x, y);
                if (m.Colours[3 * v] == r && m.Colours[3 * v + 1] == g && m.Colours[3 * v + 2] == b) continue;
                if (bad++ == 0) first = $"({x},{y}) hack {m.Colours[3 * v]:X2}{m.Colours[3 * v + 1]:X2}{m.Colours[3 * v + 2]:X2}, ours {r:X2}{g:X2}{b:X2}";
            }
        return bad;
    }

    private static Func<int, int, (byte, byte, byte)> Background(T358Intro.Image image, long t, int? level = null)
    {
        var attributes = new byte[64];
        T358Intro.Attributes(image, t, attributes);
        (int set, int own) = T358Intro.Colours(t);
        int l = level ?? own;
        bool story = T358Intro.IsStory(t);
        return (x, y) =>
        {
            int p = T358Intro.Position(image, story, attributes, x, y);
            return (T358Intro.Dim(image.Rgb(set, p, 0), l), T358Intro.Dim(image.Rgb(set, p, 1), l), T358Intro.Dim(image.Rgb(set, p, 2), l));
        };
    }

    [SkippableFact]
    public void EveryFrameOfTheBackgroundIsTheHacks()
    {
        byte[] rom = Rom();
        T358Intro.Image image = T358Intro.Read(T358Intro.PackFile(rom));
        var m = new T358Machine(rom) { LatchedOuter = true, PlanarSprites = true, HideSprites = true };
        var misses = new List<string>();
        int frames = 0;
        while (true)
        {
            m.RunFrame();
            long t = m.Frames - Opened;
            if (t < 0) continue;
            if (t == T358Intro.StoryEnd) break;
            Assert.True(Screen(m) is 0x0101 or 0x0102 or 0x010B or 0x0103, $"t {t}: screen {Screen(m):X4}");
            int bad = Differ(m, Background(image, t), out string first);
            if (bad > 0 && misses.Count < 6) misses.Add($"t {t} (screen {Screen(m):X4}): {bad} pixels, first {first}");
            frames++;
        }
        Assert.True(misses.Count == 0, string.Join("; ", misses));
        Assert.Equal(T358Intro.StoryEnd, frames);
        Assert.NotEqual(0x0103, Screen(m));                                     // the hack leaves for its demo
    }

    [SkippableFact]
    public void TheBoyAndTheMonkAreTheHacks()
    {
        byte[] rom = Rom();
        T358SpriteImage image = T358SpriteImage.Parse(T358Sprites.PackFile(rom));
        Assert.True(image.HasLogo);
        var m = new T358Machine(rom) { LatchedOuter = true, PlanarSprites = true };
        var misses = new List<string>();
        int tiles = 0, placed = 0;
        var pieces = new List<CorePiece>();
        m.OnStep = mm =>
        {
            if (mm.Cpu.PC != 0x9408 || mm.PrgBank(0) != 0x20) return;
            int obj = mm.Ram[0x7A1], index = mm.Ram[0x7A3], type = mm.Wram[0x1B50 + obj], frame = mm.Wram[0x1B60 + obj];
            if (type != T358SpriteImage.LogoType) return;
            int offset = image.ObjectTile(type, frame, mm.Ram[0x200 + index], 0, 0, false);
            for (int row = 0; row < 8; row++)
                for (int col = 0; col < 8; col++)
                {
                    int bit = 7 - col, a = 0x240 + row;
                    int theirs = (mm.Ram[a] >> bit & 1) | (mm.Ram[a + 8] >> bit & 1) << 1 | (mm.Ram[a + 16] >> bit & 1) << 2 | (mm.Ram[a + 24] >> bit & 1) << 3;
                    if (theirs != image.Pixel(offset, row, col) && misses.Count < 6) misses.Add($"boy frame {frame} tile {mm.Ram[0x200 + index]:X2} pixel ({col},{row})");
                }
            tiles++;
        };
        Span<byte> block = stackalloc byte[39];
        bool boyColours = false, monkSeen = false;
        while (m.Frames < Opened + T358Intro.StoryEnd)
        {
            m.RunFrame();
            long t = m.Frames - Opened;
            if (t < 0) continue;
            int boy = T358Intro.BoyFrame(t), monk = T358Intro.MonkFrame(t);
            bool boyOn = m.Wram[0x1A40] != 0 && m.Wram[0x1B50] == T358SpriteImage.LogoType;
            if (Screen(m) is 0x0101 && (boyOn != (boy >= 0) || boyOn && m.Wram[0x1B60] != boy) && misses.Count < 6)
                misses.Add($"t {t}: boy {(boyOn ? m.Wram[0x1B60] : -1)}, ours {boy}");
            if (boyOn && (m.Wram[0x18A0] != T358Intro.BoyX || m.Wram[0x1900] != T358Intro.BoyY)) misses.Add($"t {t}: boy at {m.Wram[0x18A0]},{m.Wram[0x1900]}");
            bool monkOn = m.Wram[0x1A40 + 1] != 0 && m.Wram[0x1B50 + 1] == T358SpriteImage.MonkType;
            if (t > T358Intro.StoryOpen && (monkOn != (monk >= 0) || monkOn && m.Wram[0x1B60 + 1] != monk) && misses.Count < 6)
                misses.Add($"t {t}: monk {(monkOn ? m.Wram[0x1B60 + 1] : -1)}, ours {monk}");
            if (monkOn && (m.Wram[0x18A0 + 1] != T358Intro.MonkX || m.Wram[0x1900 + 1] != T358Intro.MonkY)) misses.Add($"t {t}: monk at {m.Wram[0x18A0 + 1]},{m.Wram[0x1900 + 1]}");
            monkSeen |= monkOn;

            // The boy's pieces in the OAM (tiles 0 + record index, object 0) placed as the menu objects.
            if (boyOn && t % 4 == 0 && image.ObjectFrame(T358SpriteImage.LogoType, m.Wram[0x1B60], pieces))
            {
                for (int k = 0; k < pieces.Count; k++)
                {
                    int i = Enumerable.Range(0, 256).FirstOrDefault(i => m.Oam[i] < 0xEF && m.Oam[0x100 + i] == k, -1);
                    int x = (T358Intro.BoyX - pieces[k].Dx - 8) & 0xFF, y = (T358Intro.BoyY + pieces[k].Dy) & 0xFF;
                    if (i < 0 || m.Oam[0x300 + i] != x || m.Oam[i] != y) { if (misses.Count < 6) misses.Add($"t {t}: boy piece {k} at OAM {(i < 0 ? "none" : $"{m.Oam[0x300 + i]},{m.Oam[i]}")}, ours {x},{y}"); break; }
                }
                placed++;
            }

            // Row 4 (the boy's attribute $54), slots 3-15, at full brightness: the colour block $30 (kit slots too, $7B3B = 1).
            if (t == 100)
            {
                Assert.Equal(T358Intro.BoyBlock, m.Ram[0x5AE]);
                Assert.True(image.ColourBlock(T358Intro.BoyBlock, block));
                for (int slot = 3; slot <= 15; slot++)
                {
                    int v = m.Palette[0x40 + 16 * 4 + slot];
                    for (int c = 0; c < 3; c++)
                        if (m.Colours[3 * v + c] != block[(slot - 3) * 3 + c] && misses.Count < 6) misses.Add($"boy colour slot {slot}");
                }
                boyColours = true;
            }
        }
        Assert.True(misses.Count == 0, string.Join("; ", misses));
        Assert.True(tiles > 100 && placed > 20 && boyColours && monkSeen, $"tiles {tiles}, placed {placed}");
    }

    /// <summary>Start on the story page (frames 350-355, the screen 01/03): it fades out, 01/08 is black, 01/09 fades the title in, 01/0A
    /// opens 75 frames after the press.</summary>
    [SkippableFact]
    public void StartFadesTheStoryOutAndTheTitleIn()
    {
        byte[] rom = Rom();
        T358Intro.Image image = T358Intro.Read(T358Intro.PackFile(rom));
        byte[] title = T358Title.Pixels(T358Title.PackFile(rom));
        var rgb = new Dictionary<byte, (byte, byte, byte)> { [0x12] = (0, 112, 236), [0x30] = (252, 252, 252), [0x15] = (228, 0, 88), [0x0F] = (0, 0, 0) };
        var m = new T358Machine(rom) { LatchedOuter = true, PlanarSprites = true, HideSprites = true };
        const int pressed = 350;
        var misses = new List<string>();
        while (m.Frames < pressed + T358Intro.OutFrames + 1 + T358Intro.TitleFadeFrames + 1)
        {
            m.Pads[0] = (byte)(m.Frames is >= pressed and < pressed + 6 ? T358Menus.Start : 0);
            m.RunFrame();
            long after = m.Frames - pressed;
            if (after < 1) continue;
            Func<int, int, (byte, byte, byte)> expected;
            if (after <= T358Intro.OutFrames) expected = Background(image, m.Frames - Opened, T358Intro.OutLevel(after));
            else
            {
                long f = after - T358Intro.OutFrames - 1;
                if (f == 0) Assert.Equal(0x0109, Screen(m));
                if (f == T358Intro.TitleFadeFrames) Assert.Equal(0x010A, Screen(m));
                expected = (x, y) =>
                {
                    bool pressStart = y >> 3 == T358Title.PressStartRow && x >> 3 >= T358Title.PressStartFirstColumn && x >> 3 <= T358Title.PressStartLastColumn;
                    (byte r, byte g, byte b) = rgb[pressStart ? T358Title.Backdrop : title[y * 256 + x]];   // hidden in 01/09 (and 01/0A's frame 0)
                    return (T358Intro.TitleDim(r, f), T358Intro.TitleDim(g, f), T358Intro.TitleDim(b, f));
                };
            }
            int bad = Differ(m, expected, out string first);
            if (bad > 0 && misses.Count < 6) misses.Add($"{after} after the press (screen {Screen(m):X4}): {bad} pixels, first {first}");
        }
        Assert.True(misses.Count == 0, string.Join("; ", misses));
    }
}
