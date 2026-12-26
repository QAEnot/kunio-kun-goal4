using Kunio.Client.Video;

namespace Kunio.Game.Presentation.Tests.Client;

public sealed class NesPaletteTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CroppedAndWholePicturesMatchEveryIndex(bool extended)
    {
        byte[] system = new byte[192], colours = new byte[576];
        var random = new Random(358);
        random.NextBytes(system);
        random.NextBytes(colours);
        var palette = new NesPalette(system);
        byte[]? extra = extended ? colours : null;
        byte[] indices = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
        byte[] canvas = new byte[20 * 19];
        for (int y = 0; y < 16; y++)
            indices.AsSpan(16 * y, 16).CopyTo(canvas.AsSpan((y + 2) * 20 + 1));

        byte[] whole = new byte[768], crop = new byte[770];
        Array.Fill(crop, (byte)0xab);
        palette.ToRgb(indices, whole, extra);
        palette.ToRgbRect(canvas, 20, (1, 2, 16, 16), crop.AsSpan(1), extra);
        for (int i = 0; i < 256; i++)
            for (int c = 0; c < 3; c++)
            {
                byte expected = extended && i >= 64 ? colours[(i - 64) * 3 + c] : system[(i & 63) * 3 + c];
                Assert.Equal(expected, whole[i * 3 + c]);
                Assert.Equal(expected, crop[i * 3 + c + 1]);
            }
        Assert.Equal(0xab, crop[0]);
        Assert.Equal(0xab, crop[^1]);
    }

    [Fact]
    public void PartialPalettesUseCurrentValuesAndRejectMissingEntries()
    {
        var palette = new NesPalette(new byte[192]);
        byte[] rgb = new byte[3], extra = [1, 2, 3];
        palette.ToRgb([64], rgb, extra);
        Assert.Equal(extra, rgb);
        extra[1] = 9;
        palette.ToRgb([64], rgb, extra);
        Assert.Equal(extra, rgb);
        Assert.Throws<IndexOutOfRangeException>(() => palette.ToRgb([65], rgb, extra));
        Assert.Throws<ArgumentException>(() => palette.ToRgbRect(new byte[12], 4, (3, 0, 2, 1), new byte[6], null));
        Assert.Throws<ArgumentException>(() => palette.ToRgb([0, 1], rgb));
    }
}
