using System;

namespace Kunio.Game.Presentation.Ppu
{
    /// <summary>
    /// Sprites of one scanline, composed over the background already in the frame. OAM entry
    /// (Y, tile, attributes, X): the sprite covers lines Y+1 .. Y+height (so nothing on line 0);
    /// only the first eight entries in OAM order that are in range are drawn (the hardware limit the
    /// game's flicker relies on). Height 16 when PPUCTRL bit 5 is set (tile bit 0 selects the pattern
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
            if (state is null) throw new ArgumentNullException(nameof(state));
            if (frame is null) throw new ArgumentNullException(nameof(frame));
            if ((uint)line >= PpuFrame.Height) throw new ArgumentOutOfRangeException(nameof(line));
            if (!state.SpritesEnabled || line == 0) return;

            bool tall = (state.Control & 0x20) != 0;
            int height = tall ? 16 : 8;
            byte[] oam = state.Oam;
            Span<int> found = stackalloc int[SpritesPerLine];
            int count = 0;
            for (int i = 0; i < 64 && count < SpritesPerLine; i++)
            {
                int row = line - 1 - oam[i * 4];
                if ((uint)row < (uint)height) found[count++] = i;
            }

            Span<bool> claimed = stackalloc bool[PpuFrame.Width];
            claimed.Clear();
            Span<byte> pixels = frame.Pixels.AsSpan(line * PpuFrame.Width, PpuFrame.Width);
            ReadOnlySpan<bool> backgroundOpaque = frame.BackgroundOpaque.AsSpan(line * PpuFrame.Width, PpuFrame.Width);
            bool showLeft = (state.Mask & 0x04) != 0;
            for (int n = 0; n < count; n++)
            {
                int i = found[n] * 4;
                int tile = oam[i + 1], attributes = oam[i + 2], left = oam[i + 3];
                int row = line - 1 - oam[i];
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
                    if (claimed[x] || (x < 8 && !showLeft)) continue;
                    int bit = flip ? dx : 7 - dx;
                    int value = (((high >> bit) & 1) << 1) | ((low >> bit) & 1);
                    if (value == 0) continue;
                    claimed[x] = true;
                    if ((attributes & 0x20) != 0 && backgroundOpaque[x]) continue;
                    pixels[x] = state.PaletteColor(0x10 | ((attributes & 3) << 2) | value);
                }
            }
        }
    }
}
