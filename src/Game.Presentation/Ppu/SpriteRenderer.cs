using System;

namespace Kunio.Game.Presentation.Ppu
{
    /// <summary>
    /// Sprites of one scanline, composed over the background already in the frame. OAM entry
    /// (Y, tile, attributes, X): the sprite covers lines Y+1 .. Y+height (so nothing on line 0);
    /// only the first eight entries in OAM order that are in range are drawn (the hardware limit the
    /// game's flicker relies on; <see cref="PpuState.SpriteLimit"/> off draws all of them). Height 16 when PPUCTRL bit 5 is set (tile bit 0 selects the pattern
    /// table, tile &amp; $FE is the top half), else 8 with the table from PPUCTRL bit 3. Attributes:
    /// bits 0-1 palette 4..7, bit 5 behind the background, bit 6 horizontal and bit 7 vertical flip.
    /// Among overlapping sprites the first opaque pixel in OAM order wins, and if that sprite is
    /// behind the background an opaque background pixel hides it even when a later sprite is in
    /// front (hardware priority). PPUMASK bit 2 hides the leftmost 8 pixels. Sprite-0 hit and the
    /// overflow flag are not produced: the game never reads them (research/notes/PRESENTATION.md).
    /// </summary>
    public static class SpriteRenderer
    {
        public const int SpritesPerLine = 8;

        public static void RenderLine(PpuState state, PpuFrame frame, int line)
        {
            if (frame is null) throw new ArgumentNullException(nameof(frame));
            if ((uint)line >= PpuFrame.Height) throw new ArgumentOutOfRangeException(nameof(line));
            Span<byte> sprites = stackalloc byte[PpuFrame.Width];
            Evaluate(state, line, sprites);
            Compose(state, frame, line, sprites);
        }

        /// <summary>
        /// The sprite pixels of <paramref name="line"/> as the PPU prepares them (on hardware during the
        /// previous line, dots 257-320): per x, 0 = none, else $80 | ($40 when behind the background) |
        /// the 5-bit palette index $10..$1F. Uses OAM, PPUCTRL, PPUMASK and the CHR banks as they are now.
        /// </summary>
        public static void Evaluate(PpuState state, int line, Span<byte> sprites)
        {
            if (state is null) throw new ArgumentNullException(nameof(state));
            if (sprites.Length != PpuFrame.Width) throw new ArgumentException("One entry per pixel.", nameof(sprites));
            sprites.Clear();
            if (!state.SpritesEnabled || line <= 0 || line >= PpuFrame.Height) return;

            bool tall = (state.Control & 0x20) != 0;
            int height = tall ? 16 : 8;
            byte[] oam = state.Oam;
            int count = 0;
            bool showLeft = (state.Mask & 0x04) != 0;
            int limit = state.SpriteLimit ? SpritesPerLine : 64;
            for (int i = 0; i < 64 && count < limit; i++)
            {
                int row = line - 1 - oam[i * 4];
                if ((uint)row >= (uint)height) continue;
                count++;
                int tile = oam[i * 4 + 1], attributes = oam[i * 4 + 2], left = oam[i * 4 + 3];
                if ((attributes & 0x80) != 0) row = height - 1 - row;
                int address = tall
                    ? ((tile & 1) << 12) | ((tile & 0xFE) << 4) | ((row & 8) << 1) | (row & 7)
                    : ((state.Control & 0x08) << 9) | (tile << 4) | row;
                int low = state.ReadChr(address), high = state.ReadChr(address | 8);
                bool flip = (attributes & 0x40) != 0;
                for (int dx = 0; dx < 8; dx++)
                {
                    int x = left + dx;
                    if (x >= PpuFrame.Width) break;
                    if (sprites[x] != 0 || (x < 8 && !showLeft)) continue;
                    int bit = flip ? dx : 7 - dx;
                    int value = (((high >> bit) & 1) << 1) | ((low >> bit) & 1);
                    if (value == 0) continue;
                    sprites[x] = (byte)(0x80 | (attributes & 0x20) << 1 | 0x10 | ((attributes & 3) << 2) | value);
                }
            }
        }

        /// <summary>Puts evaluated sprite pixels over the line's background (priority as described above).</summary>
        public static void Compose(PpuState state, PpuFrame frame, int line, ReadOnlySpan<byte> sprites)
        {
            if (state is null) throw new ArgumentNullException(nameof(state));
            if (frame is null) throw new ArgumentNullException(nameof(frame));
            int row = line * PpuFrame.Width;
            for (int x = 0; x < PpuFrame.Width; x++)
            {
                byte pixel = Pixel(state, sprites[x], frame.BackgroundOpaque[row + x]);
                if (pixel != 0xFF) frame.Pixels[row + x] = pixel;
            }
        }

        /// <summary>Colour of an evaluated sprite pixel over a background pixel, or $FF when the background shows.</summary>
        internal static byte Pixel(PpuState state, byte sprite, bool backgroundOpaque)
        {
            if (sprite == 0 || ((sprite & 0x40) != 0 && backgroundOpaque)) return 0xFF;
            return state.PaletteColor(sprite & 0x1F);
        }
    }
}
