using Kunio.Game.Content.Packs;
using Kunio.Nes.Oracle.T358;
using Xunit;

namespace Kunio.Nes.Oracle.Tests;

/// <summary>
/// E18.p: the pack's title picture (<see cref="T358Title"/>) against the running hack: T358Machine from power-on, Start at frames
/// 350-355 (01/03 → 01/08, 01/09, 01/0A at frame 425), the frame of 449 without sprites. Every pixel's colour (palette RAM value → RGB as
/// defined through $401B) is the NES colour the picture chose for it. Private ROM; skipped when absent.
/// </summary>
public sealed class T358TitleTests
{
    private static byte[] Rom()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Private T358 ROM not available.");
        return File.ReadAllBytes(path);
    }

    [SkippableFact]
    public void PictureIsTheHacksTitleFrameWithoutSprites()
    {
        byte[] rom = Rom();
        byte[] picture = T358Title.Pixels(T358Title.PackFile(rom));
        var m = new T358Machine(rom) { LatchedOuter = true, PlanarSprites = true, HideSprites = true };
        while (m.Frames < 449)
        {
            m.Pads[0] = (byte)(m.Frames is >= 350 and < 356 ? T358Menus.Start : 0);
            m.RunFrame();
        }
        Assert.Equal(0x010A, m.Ram[0x58] << 8 | m.Ram[0x59]);
        var nes = new Dictionary<(int, int, int), byte> { [(0, 112, 236)] = 0x12, [(252, 252, 252)] = 0x30, [(228, 0, 88)] = 0x15, [(0, 0, 0)] = 0x0F };
        var counts = new Dictionary<byte, int>();
        for (int i = 0; i < T358Title.Width * T358Title.Height; i++)
        {
            int c = m.FrameRaw[i];
            var rgb = (m.Colours[3 * c], m.Colours[3 * c + 1], m.Colours[3 * c + 2]);
            Assert.True(nes.TryGetValue(rgb, out byte expected), $"pixel {i % 256},{i / 256}: colour {rgb} is not one of the title's four");
            Assert.True(expected == picture[i], $"pixel {i % 256},{i / 256}: NES {picture[i]:X2}, the hack shows {rgb}");
            counts[expected] = counts.TryGetValue(expected, out int n) ? n + 1 : 1;
        }
        Assert.Equal(4, counts.Count);                                          // blue, white, red and black all appear
    }

    [SkippableFact]
    public void PressStartBlinksAsTheHack()
    {
        byte[] rom = Rom();
        var m = new T358Machine(rom) { LatchedOuter = true, PlanarSprites = true };
        long open = -1;
        int checkedFrames = 0;
        while (m.Frames < 700)
        {
            m.Pads[0] = (byte)(m.Frames is >= 350 and < 356 ? T358Menus.Start : 0);
            m.RunFrame();
            if (open < 0 && (m.Ram[0x58] << 8 | m.Ram[0x59]) == 0x010A) open = m.Frames;
            if (open < 0) continue;
            bool shown = (m.BackgroundChr[T358Title.PressStartRow * 32 + T358Title.PressStartFirstColumn] & 0x1FE0) != 0;
            Assert.True(shown == T358Title.PressStartShown(m.Frames - open), $"frame {m.Frames - open} after 01/0A opened");
            checkedFrames++;
        }
        Assert.True(checkedFrames > 200);
    }
}
