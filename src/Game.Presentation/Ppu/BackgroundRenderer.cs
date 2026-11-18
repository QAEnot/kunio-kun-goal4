using System;

namespace Kunio.Game.Presentation.Ppu
{
    /// <summary>
    /// Background of one scanline from the loopy v / fine x state, as the PPU fetches it: tile from
    /// $2000 | (v &amp; $0FFF), attribute from $23C0 | (v &amp; $0C00) | ((v &gt;&gt; 4) &amp; $38) | ((v &gt;&gt; 2) &amp; 7),
    /// pattern table from PPUCTRL bit 4, fine Y from v bits 12-14; coarse X wraps into the next
    /// horizontal name table. PPUMASK bit 1 hides the leftmost 8 pixels. With rendering off every
    /// pixel is the backdrop $3F00 (the "v points into palette RAM" case is not modelled; the game
    /// does not draw with rendering off). The caller advances v with <see cref="PpuState.EndLine"/>.
    /// </summary>
    public static class BackgroundRenderer
    {
        public static void RenderLine(PpuState state, PpuFrame frame, int line)
        {
            if (state is null) throw new ArgumentNullException(nameof(state));
            if (frame is null) throw new ArgumentNullException(nameof(frame));
            if ((uint)line >= PpuFrame.Height) throw new ArgumentOutOfRangeException(nameof(line));

            Span<byte> pixels = frame.Line(line);
            Span<bool> opaque = frame.BackgroundOpaque.AsSpan(line * PpuFrame.Width, PpuFrame.Width);
            byte backdrop = state.PaletteColor(0);
            if (!state.BackgroundEnabled)
            {
                pixels.Fill(backdrop);
                opaque.Clear();
                return;
            }

            bool showLeft = (state.Mask & 0x02) != 0;
            int patternBase = (state.Control & 0x10) << 8;
            int v = state.V;
            int fineY = (v >> 12) & 7;
            int bit = state.FineX;
            int low = 0, high = 0, palette = 0;
            FetchTile(state, v, patternBase, fineY, ref low, ref high, ref palette);
            for (int x = 0; x < PpuFrame.Width; x++)
            {
                int value = (((high << bit) >> 6) & 2) | (((low << bit) >> 7) & 1);
                if (x < 8 && !showLeft) value = 0;
                opaque[x] = value != 0;
                pixels[x] = value == 0 ? backdrop : state.PaletteColor((palette << 2) | value);
                if (++bit == 8)
                {
                    bit = 0;
                    v = (v & 0x1F) == 0x1F ? (v & ~0x1F) ^ 0x0400 : v + 1;
                    FetchTile(state, v, patternBase, fineY, ref low, ref high, ref palette);
                }
            }
        }

        private static void FetchTile(PpuState state, int v, int patternBase, int fineY, ref int low, ref int high, ref int palette)
        {
            int tile = state.Vram[state.VramIndex(0x2000 | (v & 0x0FFF))];
            int attribute = state.Vram[state.VramIndex(0x23C0 | (v & 0x0C00) | ((v >> 4) & 0x38) | ((v >> 2) & 0x07))];
            int shift = ((v >> 4) & 0x04) | (v & 0x02);
            palette = (attribute >> shift) & 3;
            int address = patternBase | (tile << 4) | fineY;
            low = state.ReadChr(address);
            high = state.ReadChr(address | 8);
        }
    }
}
