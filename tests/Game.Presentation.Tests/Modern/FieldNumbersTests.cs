using System;
using System.Linq;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Xunit;

namespace Kunio.Game.Presentation.Tests.Modern;

/// <summary>E25.k: the humans' numbers over their players in the field view.</summary>
public sealed class FieldNumbersTests
{
    private const int W = 128, H = 96;

    private static byte[] Ram(int obj, int x, int y, int z)
    {
        var ram = new byte[0x800];
        ram[0x314 + obj] = (byte)x; ram[0x327 + obj] = (byte)(x >> 8);
        ram[0x34D + obj] = (byte)y; ram[0x360 + obj] = (byte)(y >> 8);
        ram[0x386 + obj] = (byte)z; ram[0x399 + obj] = (byte)(z >> 8);
        return ram;
    }

    // The digit (scaled) at (x, y), -1 when none matches.
    private static int Digit(byte[] view, int x, int y, int scale = FieldNumbers.Scale)
    {
        var rows = new byte[Hud.TinyHeight];
        for (int r = 0; r < Hud.TinyHeight; r++)
            for (int c = 0; c < Hud.TinyWidth; c++)
                if (view[(y + r * scale) * W + x + c * scale] == Hud.Text) rows[r] |= (byte)(1 << (Hud.TinyWidth - 1 - c));
        return Array.FindIndex(Hud.TinyDigits, d => d.SequenceEqual(rows));
    }

    [Fact]
    public void EachHumanGetsItsNumberWhereTheMarkerFloats()
    {
        var humans = new HumanControl();
        humans.SetObject(7, 3);
        humans.SetObject(12, 4);
        byte[] ram = Ram(3, 40, 80, 0);
        ram[0x314 + 4] = 90; ram[0x34D + 4] = 90; ram[0x386 + 4] = 8;
        var view = new byte[W * H];
        FieldNumbers.Draw(ram, humans, view, W, H, 0, 0);
        // object 3: lifted 80, the marker's last line 80 − $20 − 11 + 8 = 45; the digit 10 lines tall from 36, 6 wide centred on x 40.
        Assert.Equal(7, Digit(view, 37, 36));
        Assert.Equal(Hud.Backdrop, view[35 * W + 37]);                          // the outline above
        // object 4: "12" (14 px) centred on x 90, lifted 90 − 8 = 82: rows 38-47.
        Assert.Equal(1, Digit(view, 83, 38));
        Assert.Equal(2, Digit(view, 91, 38));
    }

    [Fact]
    public void OnlineNumbersUseFiveRowsAndTheMinimapMapping()
    {
        var ram = Ram(3, 40, 80, 0);
        ram[0x568] = 3;
        var view = new byte[W * H];
        FieldNumbers.Draw(ram, null, view, W, H, 0, 0, new byte[] { 2, 0, 0, 0 }, compact: true);
        Assert.Equal(2, Digit(view, 39, 41, 1));
        Assert.Equal(Hud.Backdrop, view[40 * W + 39]);
        var humans = new HumanControl();
        humans.SetObject(12, 3);
        Array.Clear(view);
        FieldNumbers.Draw(ram, humans, view, W, H, 0, 0, compact: true);
        Assert.Equal(1, Digit(view, 37, 41, 1));
        Assert.Equal(2, Digit(view, 41, 41, 1));
        Assert.DoesNotContain(Hud.Text, view.Take(41 * W));
    }

    [Fact]
    public void HiddenObjectsAndBotsGetNone()
    {
        var humans = new HumanControl();
        humans.SetObject(1, 0);
        byte[] ram = Ram(0, 40, 80, 0);
        ram[0x74] = 0x7F;
        var view = new byte[W * H];
        FieldNumbers.Draw(ram, humans, view, W, H, 0, 0);
        Assert.All(view, b => Assert.Equal(0, b));
    }
}
