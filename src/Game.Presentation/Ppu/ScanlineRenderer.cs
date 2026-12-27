using System;

namespace Kunio.Game.Presentation.Ppu
{
    /// <summary>
    /// Renders a frame in NES PPU order. Lines with raster writes run dot by dot so register changes in the middle of a
    /// line or frame take effect where they do on hardware (the HUD split rewrites fine X,
    /// PPUCTRL, v and CHR banks during lines 184/185). A hook is called before every dot of the
    /// pre-render and visible lines; the caller applies its register accesses there.
    ///
    /// Background timing (NESdev "PPU rendering"): the first two tiles of a line are fetched on the
    /// previous line at dots 321-336; during dots 1-256 the tile two ahead is fetched in 8-dot groups
    /// (name table at +2, attribute at +4, low plane at +6, high plane at +8, then coarse X += 1);
    /// pixel x is output at dot x + 1 from the two-tile window shifted by the current fine X; dot 256
    /// increments Y, dot 257 copies the horizontal bits of t, pre-render dots 280-304 the vertical bits.
    /// A t→v copy from $2006 lands <see cref="PpuState.AddressCopyDelay"/> dots after the write.
    /// Sprites of a line are prepared on the previous line at dot 257 (OAM, PPUCTRL, CHR as they are
    /// then) and composed per pixel with the PPUMASK of the output dot. Fetches and increments happen
    /// only with rendering enabled. Not modelled: the exact dot inside a fetch group, sprite-0 hit,
    /// overflow, odd-frame dot skip (none changes the picture of this game, research/notes/PRESENTATION.md).
    /// </summary>
    public sealed class ScanlineRenderer
    {
        /// <summary>Called with the dot (0..340) before the PPU processes it.</summary>
        public delegate void DotHook(int line, int dot);

        private readonly PpuState _state;
        private readonly byte[] _tileLow = new byte[34], _tileHigh = new byte[34], _tilePalette = new byte[34], _tileId = new byte[34], _tileRow = new byte[34];
        private readonly byte[] _sprites = new byte[PpuFrame.Width];
        private int _nextTable, _nextAttribute, _nextLow;

        public ScanlineRenderer(PpuState state) => _state = state ?? throw new ArgumentNullException(nameof(state));

        /// <summary>Lines 0..n−1 are not output (their pixels keep the previous frame's values), and their sprites are not
        /// evaluated. Scroll and fetch state still advance. For a client that draws those lines
        /// from other layers (E11.f). 0 = every line.</summary>
        public int SkipOutputLines { get; set; }

        /// <summary>E22.c: when set, background pixels are this art's tiles and colours (T358's stadium) instead of the CHR's; the
        /// name tables, attributes, scroll and timing stay the PPU's.</summary>
        public Kunio.Game.Presentation.Modern.StadiumArt? Skin { get; set; }

        internal Kunio.Game.Presentation.Modern.StadiumSkin? Stands { get; set; }
        internal int StandX, StandY;

        /// <summary>Renders lines -1 (pre-render) to 239.</summary>
        public void RenderFrame(PpuFrame frame, DotHook? hook) =>
            RenderFrame(frame, hook, -1, PpuFrame.Height - 1);

        // Only a caller that knows every raster access up front may narrow the hook interval.
        internal void RenderFrame(PpuFrame frame, DotHook? hook, int firstHookLine, int lastHookLine)
        {
            if (frame is null) throw new ArgumentNullException(nameof(frame));
            Array.Clear(_sprites, 0, _sprites.Length);
            _state.ResolvePendingV();
            if (hook == null && !_state.RenderingEnabled)
            {
                // Nothing can turn rendering on during the frame without a hook: no fetch, no increment, no sprite;
                // every pixel is the backdrop (E11.f: the frames of screen loads).
                byte backdrop = _state.PaletteColor(0);
                Array.Fill(frame.Pixels, backdrop);
                Array.Clear(frame.BackgroundOpaque, 0, frame.BackgroundOpaque.Length);
                return;
            }
            if (hook == null) firstHookLine = PpuFrame.Height;
            for (int line = -1; line < PpuFrame.Height; line++)
            {
                DotHook? active = line >= firstHookLine && line <= lastHookLine ? hook : null;
                // A late $2006 write can take effect on the next line, beyond the IRQ.
                if (active != null || _state.PendingVDots != 0)
                    RenderLine(frame, line, active);
                else
                    RenderStableLine(frame, line, firstHookLine);
            }
        }

        // No register changes on this line. All 32 fetch groups can complete before
        // output: slots 0 and 1 still hold the previous line's prefetch.
        private void RenderStableLine(PpuFrame frame, int line, int firstHookLine)
        {
            PpuState s = _state;
            int next = line + 1;
            bool output = line >= 0 && line >= SkipOutputLines;
            if (s.RenderingEnabled)
            {
                // Skipped lines never read the tile window. Populate it before a hook
                // can interrupt a later fetch, and preserve the final frame's latches.
                if (output || next >= firstHookLine || next == PpuFrame.Height)
                    for (int slot = 2; slot < 34; slot++) FetchTile(slot);
            }
            if (output)
            {
                int row = line * PpuFrame.Width;
                for (int x = 0; x < PpuFrame.Width; x++) Output(frame, row, x);
            }

            // The dot-257 horizontal copy replaces the coarse X advances. Pre-render
            // also copies all vertical bits, so its final scroll is exactly t.
            if (line < 0) s.BeginFrame();
            else s.EndLine();
            if (next < PpuFrame.Height && next >= SkipOutputLines)
                SpriteRenderer.Evaluate(s, next, _sprites);
            if (s.RenderingEnabled)
            {
                FetchTile(0);
                FetchTile(1);
            }
        }

        private void FetchTile(int slot)
        {
            FetchName();
            FetchAttribute();
            FetchLow();
            FetchHigh(slot);
        }

        private void RenderLine(PpuFrame frame, int line, DotHook? hook)
        {
            PpuState s = _state;
            bool visible = line >= 0;
            int row = visible ? line * PpuFrame.Width : 0;
            for (int dot = 0; dot <= 340; dot++)
            {
                s.TickPendingV();
                hook?.Invoke(line, dot);
                bool rendering = s.RenderingEnabled;
                if (dot >= 1 && dot <= 256)
                {
                    if (visible && line >= SkipOutputLines) Output(frame, row, dot - 1);
                    if (rendering) Fetch(2 + ((dot - 1) >> 3), (dot - 1) & 7);
                    if (dot == 256 && rendering) s.IncrementY();
                }
                else if (dot == 257)
                {
                    if (rendering) s.CopyHorizontal();
                    int next = line + 1;
                    if (next < PpuFrame.Height && next >= SkipOutputLines) SpriteRenderer.Evaluate(s, next, _sprites);
                }
                else if (dot == 280 && !visible)
                {
                    if (rendering) s.V = (s.V & ~0x7BE0) | (s.T & 0x7BE0);
                }
                else if (dot >= 321 && dot <= 336)
                {
                    if (rendering) Fetch((dot - 321) >> 3, (dot - 321) & 7);
                }
            }
        }

        // One dot of an 8-dot fetch group for window slot `slot` (0/1 prefetch, 2..33 during the line).
        private void Fetch(int slot, int phase)
        {
            switch (phase)
            {
                case 1: FetchName(); break;
                case 3: FetchAttribute(); break;
                case 5: FetchLow(); break;
                case 7: FetchHigh(slot); break;
            }
        }

        private void FetchName()
        {
            int v = _state.V;
            _nextTable = _state.Vram[_state.VramIndex(0x2000 | (v & 0x0FFF))];
            if (Skin != null) _nextTable = Kunio.Game.Presentation.Modern.StadiumArt.Tile(_nextTable, (v >> 5) & 0x1F);
        }

        private void FetchAttribute()
        {
            int v = _state.V;
            int attribute = _state.Vram[_state.VramIndex(0x23C0 | (v & 0x0C00) | ((v >> 4) & 0x38) | ((v >> 2) & 7))];
            _nextAttribute = (attribute >> (((v >> 4) & 4) | (v & 2))) & 3;
        }

        private int PatternAddress => ((_state.Control & 0x10) << 8) | (_nextTable << 4) | ((_state.V >> 12) & 7);

        private void FetchLow() => _nextLow = _state.ReadChr(PatternAddress);

        private void FetchHigh(int slot)
        {
            int v = _state.V;
            _tileLow[slot] = (byte)_nextLow;
            _tileHigh[slot] = _state.ReadChr(PatternAddress | 8);
            _tilePalette[slot] = (byte)_nextAttribute;
            _tileId[slot] = (byte)_nextTable;
            _tileRow[slot] = (byte)((v >> 12) & 7);
            _state.V = (v & 0x1F) == 0x1F ? (v & ~0x1F) ^ 0x0400 : v + 1;
        }

        private void Output(PpuFrame frame, int row, int x)
        {
            PpuState s = _state;
            int value = 0, palette = 0, tilePixel = -1;
            if (s.BackgroundEnabled && (x >= 8 || (s.Mask & 0x02) != 0 || Skin != null))   // T358 does not hide the left 8 pixels
            {
                int position = (x & 7) + s.FineX;
                int slot = (x >> 3) + (position >> 3);
                int bit = 7 - (position & 7);
                value = Skin != null ? Skin.Value(_tileId[slot], _tileRow[slot], position & 7)
                    : (((_tileHigh[slot] >> bit) & 1) << 1) | ((_tileLow[slot] >> bit) & 1);
                palette = _tilePalette[slot];
                if (Stands != null) tilePixel = Kunio.Game.Presentation.Modern.StadiumArt.AtlasIndex(
                    _tileId[slot], palette, position, _tileRow[slot]);
            }

            bool opaque = value != 0;
            frame.BackgroundOpaque[row + x] = opaque;
            byte colour = !opaque ? s.PaletteColor(0) : Skin != null ? Skin.Colour(palette, value, s.Palette[1]) : s.PaletteColor((palette << 2) | value);
            if (Stands != null && s.BackgroundEnabled)
                colour = Stands.StandPixel(StandX + x, StandY + row / PpuFrame.Width, colour, s.Palette[1], tilePixel);
            if (s.SpritesEnabled && s.ShowSprites && (x >= 8 || (s.Mask & 0x04) != 0))
            {
                byte sprite = SpriteRenderer.Pixel(s, _sprites[x], opaque);
                if (sprite != 0xFF) colour = sprite;
            }

            frame.Pixels[row + x] = colour;
        }
    }
}
