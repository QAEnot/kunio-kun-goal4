using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Tests;

public sealed class StadiumCompositionTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TileRunsMatchPerPixelBackgroundAndFrameCopy(bool replacement, bool custom)
    {
        var random = new Random(4321);
        byte[] Pixels(int length, int mask)
        {
            var data = new byte[length];
            random.NextBytes(data);
            for (int i = 0; i < length; i++) data[i] &= (byte)mask;
            return data;
        }

        var state = new PpuState(Pixels(8192, 255));
        random.NextBytes(state.Vram);
        random.NextBytes(state.Palette);
        var frame = new PpuFrame();
        random.NextBytes(frame.Pixels);
        var art = replacement ? new StadiumArt(Pixels(64, 63), Pixels(16384, 15), new byte[16384]) : null;
        StadiumSkin? skin = null;
        if (custom)
        {
            var stands = new byte[StadiumSkin.StandSize];
            for (int i = 0; i < stands.Length; i += 5) stands[i] = 0x31;
            skin = new StadiumSkin(new byte[StadiumSkin.PitchSize], stands, Pixels(6, 63), 0,
                Pixels(StadiumSkin.AtlasWidth * StadiumSkin.AtlasHeight, 63));
            skin.AddMovingPicture(true, 12, 4, 1, 1, new byte[stands.Length], 1, [1], _ => [0x12]);
            skin.SetLayerClock(1, (t, _, _) => ((int)t, (int)t, 0));
        }

        // Reuse a padded canvas across resizes. Both the margins and old pixels must survive outside the viewport.
        const int stride = 673, x0 = 11, y0 = 7;
        var actual = Pixels(stride * 330, 255);
        var expected = (byte[])actual.Clone();
        void Check(int width, int height, int scrollX, int scrollY, byte white, bool preview = false)
        {
            int frameX = x0 + (width - PpuFrame.Width) / 2;
            int frameY = y0 + (height - PpuFrame.Height) / 2;
            state.Palette[1] = white;
            skin?.ShowCloth(scrollX);
            if (preview)
                StadiumArt.RenderWide(state, art, scrollX, scrollY, actual, stride, x0, y0, width, height, frameX, frameY, skin);
            else
                StadiumArt.ComposeWide(state, art, scrollX, scrollY, actual, stride, x0, y0, width, height, frameX, frameY, skin, frame);

            for (int y = y0; y < y0 + height; y++)
            {
                int fy = y - frameY;
                int py = scrollY + fy;
                if (py < 0) py = ((py % 128) + 128) % 128;
                else if (py >= 240) py = 232 + (py & 7);
                for (int x = x0; x < x0 + width; x++)
                {
                    int fx = x - frameX;
                    int px = (scrollX + fx) & 511;
                    byte colour = StadiumArt.Sample(state, art, px, py, out int index);
                    if (skin != null) colour = skin.StandPixel(px, py, colour, white, index);
                    if (!preview && fx >= (replacement ? 0 : 8) && fx < 256 && fy >= 0 && fy < 240)
                        colour = frame[fx, fy];
                    expected[y * stride + x] = colour;
                }
            }
            Assert.Equal(expected, actual);
        }

        Check(512, 240, 128, 0, 0x30, preview: true);
        Check(416, 234, 511, 1, 0x30);
        Check(480, 270, 7, -2, 0x20);
        Check(640, 306, 256, 17, 0x10);
        state.Mirroring = PpuMirroring.Horizontal;
        state.Control = 0x10;
        state.Mask = 1;
        Check(427, 305, 253, 239, 0x00);
        Check(417, 235, 1, -130, 0x0F);
        Check(199, 193, 13, 0, 0x30);
        Check(513, 244, 3, 5, 0x30, preview: true);
    }
}
