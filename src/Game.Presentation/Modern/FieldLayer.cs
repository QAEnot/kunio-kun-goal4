using System;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Port;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>
    /// The whole field as tiles and palettes (128 × 46 tiles = 1024 × 368 px), rendered for any view rectangle
    /// (E11.b, research/notes/MODERN_VIEW.md §1). The console keeps only a 32-column window of it in VRAM; this layer
    /// keeps all of it:
    /// <list type="bullet">
    /// <item><see cref="Load"/> builds it from the field map (the data 07:E3D9 uploads), at every full upload.</item>
    /// <item>Name-table writes are mirrored into field coordinates by their writer (<see cref="PpuBus.Source"/>):
    /// the scroll stream rewrites map tiles and is replaced by <see cref="EnterView"/>; a footprint takes its page from
    /// Core (<see cref="ClassicStepState.FootprintPages"/>); any other write lands in the 32-column window at the camera
    /// of the moment.</item>
    /// <item><see cref="EnterView"/>: columns that enter the view are reset to the map, as the stream does when a
    /// column enters the original window (footprints vanish once off view).</item>
    /// </list>
    /// </summary>
    public sealed partial class FieldLayer
    {
        public const int Columns = 128, Rows = 46, TopRows = 30, BottomRows = 16;
        public const int Width = Columns * 8, Height = Rows * 8;

        public StadiumSkin? Skin { get; set; }

        private readonly byte[] _tiles = new byte[Columns * Rows];
        private readonly byte[] _palettes = new byte[Columns * Rows];
        private readonly byte[] _mapTiles = new byte[Columns * Rows];
        private readonly byte[] _mapPalettes = new byte[Columns * Rows];
        private int _viewFirst = -1, _viewLast = -1;
        private byte[] _footprintPages = new byte[4];

        /// <summary>Changes whenever the map is built (load, puddles).</summary>
        public int Version { get; private set; }

        /// <summary>The playing surface, independent of the wetness in the high nibble of $05FB.</summary>
        public FieldSurface Surface { get; private set; }

        /// <summary>True after the first <see cref="Load"/>.</summary>
        public bool Loaded { get; private set; }

        /// <summary>Camera X ($ED:$EC) for writes mapped through the 32-column window.</summary>
        public int CameraX { get; set; }

        public byte Tile(int column, int row) => _tiles[row * Columns + column];

        /// <summary>
        /// The penalty areas' lines meet their arcs at row 20: column 29 has tile $8E, column 98 tile $8F. The field's CHR bank follows the
        /// camera: in the bank of the left half $8E is the left junction and $8F a small framed square, in the bank of the right half $8F is
        /// the right junction. The console only shows the half it has the bank for; the 16:9 view draws the whole field with the current
        /// bank, so a junction in the margin came out as the square (developer 2026-12-02). A junction cell whose tile is a frame in the
        /// current bank is drawn as the other junction mirrored ($8E and $8F are mirror images: the line x 0-2 / 1-3 / 2-4 down the cell,
        /// the arc entering from the side in rows 5-7; E14.k, E14.l).
        /// </summary>
        public const int JunctionRow = 20, LeftJunctionColumn = 29, RightJunctionColumn = 98;
        public const byte LeftJunctionTile = 0x8E, RightJunctionTile = 0x8F;

        /// <summary>The pattern drawn at a cell with the current CHR: <see cref="Tile"/>, or the other junction mirrored (see above).</summary>
        public byte ShownTile(int column, int row, PpuState ppu)
        {
            if (ppu is null) throw new ArgumentNullException(nameof(ppu));
            return (byte)Shown(row * Columns + column, ppu, (ppu.Control & 0x10) << 8, out _);
        }

        private int Shown(int t, PpuState ppu, int patternBase, out bool mirror)
        {
            mirror = false;
            int tile = _tiles[t], other;
            if (t == JunctionRow * Columns + RightJunctionColumn && tile == RightJunctionTile) other = LeftJunctionTile;
            else if (t == JunctionRow * Columns + LeftJunctionColumn && tile == LeftJunctionTile) other = RightJunctionTile;
            else return tile;
            if (!IsFrame(ppu, patternBase, tile) || IsFrame(ppu, patternBase, other)) return tile;
            mirror = true;
            return other;
        }

        /// <summary>A pattern whose outer rows and columns are each one value, with another value inside: a framed square.</summary>
        public static bool IsFrame(PpuState ppu, int patternBase, int tile)
        {
            if (ppu is null) throw new ArgumentNullException(nameof(ppu));
            Span<byte> v = stackalloc byte[64];
            for (int row = 0; row < 8; row++)
            {
                int address = patternBase | tile << 4 | row;
                int low = ppu.ReadChr(address), high = ppu.ReadChr(address | 8);
                for (int x = 0; x < 8; x++) v[row * 8 + x] = (byte)((high >> (7 - x) & 1) << 1 | (low >> (7 - x) & 1));
            }
            byte edge = v[0];
            for (int i = 0; i < 8; i++)
                if (v[i] != edge || v[56 + i] != edge || v[i * 8] != edge || v[i * 8 + 7] != edge) return false;
            for (int i = 9; i < 55; i++) if (v[i] != edge && (i & 7) != 0 && (i & 7) != 7) return true;
            return false;
        }

        public byte Palette(int column, int row) => _palettes[row * Columns + column];

        /// <summary>The map's tile (as loaded or rebuilt), without the changes written since.</summary>
        public byte MapTile(int column, int row) => _mapTiles[row * Columns + column];

        /// <summary>The pages of the footprints queued by the current step (Core's output).</summary>
        public void SetFootprintPages(byte[] pages) => _footprintPages = pages ?? throw new ArgumentNullException(nameof(pages));

        /// <summary>Builds the field from its map: bank $05F3, variant $05E5, puddle bits $05F1 (07:E3D9, E481, E15B).</summary>
        public void Load(Span<byte> ram, ClassicPrgRom rom)
        {
            BuildMap(ram, rom);
            Surface = (FieldSurface)(new ClassicMatchState(ram).Surface & 3);
            Array.Copy(_mapTiles, _tiles, _tiles.Length);
            Array.Copy(_mapPalettes, _palettes, _palettes.Length);
            Loaded = true;
        }

        /// <summary>Rebuilds the map when its selectors changed since the last build (the puddle bits $05F1 change in a
        /// match without a full upload; the stream then brings the new variant into the window column by column). The
        /// tiles shown stay until their column enters the view.</summary>
        public void UpdateMap(Span<byte> ram, ClassicPrgRom rom)
        {
            if (Loaded && MapKey(ram) != _mapKey) BuildMap(ram, rom);
        }

        private int _mapKey = -1;

        private static int MapKey(ReadOnlySpan<byte> ram)
        {
            var image = new ClassicImageReader(ram);
            return image.FieldBank | image.FieldVariant << 8 | image.Puddles << 16;
        }

        private void BuildMap(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            _mapKey = MapKey(ram);
            Version++;
            var image = new ClassicImageReader(ram);
            int bank = image.FieldBank;
            if (bank > 6) throw new NotSupportedException("07:E3E0: field source banks outside 0..6 are not modelled.");
            int variant = image.FieldVariant;
            int tileTable = Word(ram, rom, 0x8014 + 2 * variant, bank);
            int attributeTable = Word(ram, rom, 0x801C + 2 * variant, bank);
            for (int page = 0; page < 8; page++)
            {
                int offset = 2 * page + ((image.Puddles >> page & 1) != 0 ? 0x10 : 0);         // E481 with E15B's puddle bit
                int tiles = Word(ram, rom, tileTable + offset, bank);
                int attributes = Word(ram, rom, attributeTable + offset, bank);
                bool top = page < 4;
                int rows = top ? TopRows : BottomRows, firstRow = top ? 0 : TopRows, firstColumn = (page & 3) * 32;
                for (int r = 0; r < rows; r++)
                {
                    int row = Word(ram, rom, tiles + 2 * r, bank);                          // E4C2-E4CD
                    for (int c = 0; c < 32; c++)
                    {
                        int attribute = Read(ram, rom, attributes + (r >> 2) * 8 + (c >> 2), bank);   // E54B: 8 bytes per row
                        int i = (firstRow + r) * Columns + firstColumn + c;
                        _mapTiles[i] = Read(ram, rom, row + c, bank);
                        _mapPalettes[i] = (byte)(attribute >> (((r & 2) << 1) | (c & 2)) & 3);
                    }
                }
            }
        }

        /// <summary>A name-table byte written by <paramref name="source"/> (<see cref="PpuBus.NameTableWritten"/>).</summary>
        public void Write(int address, byte value, NameTableSource source, int sourceIndex)
        {
            if (!Loaded || source == NameTableSource.Stream || source == NameTableSource.FullUpload) return;
            bool bottom = (address & 0x0800) != 0;                                  // horizontal mirroring
            int offset = address & 0x3FF;
            int window = (CameraX >> 3) & 0x7F;
            if (offset < 0x3C0)
            {
                int row = offset >> 5, c = offset & 31;
                if (bottom ? row >= BottomRows : row >= TopRows) return;           // the HUD rows of $2800
                int column = source == NameTableSource.Footprint ? (_footprintPages[sourceIndex & 3] & 3) * 32 + c
                    : source == NameTableSource.Goal ? (sourceIndex & 3) * 32 + c
                    : (window + ((c - window) & 31)) & 0x7F;
                _tiles[((bottom ? TopRows : 0) + row) * Columns + column] = value;
                return;
            }
            int a = offset - 0x3C0, attributeRow = a >> 3, block = a & 7;
            if (bottom && attributeRow >= 4) return;                                // HUD attributes
            int first = window >> 2;
            int blockColumn = ((first + ((block - first) & 7)) & 0x1F) * 4;
            for (int r = attributeRow * 4; r < attributeRow * 4 + 4; r++)
            {
                if (r >= (bottom ? BottomRows : TopRows)) break;
                for (int c = 0; c < 4; c++)
                    _palettes[((bottom ? TopRows : 0) + r) * Columns + blockColumn + c] = (byte)(value >> (((r & 2) << 1) | (c & 2)) & 3);
            }
        }

        /// <summary>The view now covers field X <paramref name="left"/>..+<paramref name="width"/>: columns that were not in
        /// the previous view are reset to the map.</summary>
        public void EnterView(int left, int width)
        {
            int first = left < 0 ? 0 : left >> 3, last = (left + width - 1) >> 3;
            if (last > Columns - 1) last = Columns - 1;
            if (_viewFirst >= 0)
                for (int c = first; c <= last; c++)
                {
                    if (c >= _viewFirst && c <= _viewLast) continue;
                    for (int r = 0; r < Rows; r++)
                    {
                        _tiles[r * Columns + c] = _mapTiles[r * Columns + c];
                        _palettes[r * Columns + c] = _mapPalettes[r * Columns + c];
                    }
                }
            _viewFirst = first;
            _viewLast = last;
        }

        /// <summary>Forgets the previous view (after a full upload every column is the map's).</summary>
        public void ResetView() => _viewFirst = _viewLast = -1;

        /// <summary>Renders field pixels (<paramref name="x"/>, <paramref name="y"/>)..+(<paramref name="width"/>,
        /// <paramref name="height"/>) with the PPU's current pattern table, CHR banks and palette. Outside the field the
        /// backdrop is drawn. <paramref name="opaque"/> (optional) gets the non-zero colour indices.</summary>
        public void Render(PpuState ppu, int x, int y, int width, int height, Span<byte> colours, Span<bool> opaque = default)
        {
            if (ppu is null) throw new ArgumentNullException(nameof(ppu));
            if (colours.Length < width * height) throw new ArgumentException("Too small.", nameof(colours));
            RenderRegion(ppu, x, y, width, height, width, colours, opaque);
        }

        private void RenderRegion(PpuState ppu, int x, int y, int width, int height, int stride,
            Span<byte> colours, Span<bool> opaque)
        {
            int patternBase = (ppu.Control & 0x10) << 8;
            byte backdrop = ppu.PaletteColor(0);
            var skin = Skin;
            // Each palette's transparent pattern uses the same backdrop. Rebuild once
            // per call so palette writes and grayscale changes take effect immediately.
            Span<byte> colour = stackalloc byte[16];
            for (int slot = 0; slot < colour.Length; slot++)
                colour[slot] = (slot & 3) == 0 ? backdrop : ppu.PaletteColor(slot);
            for (int j = 0; j < height; j++)
            {
                int fy = y + j, row = j * stride;
                bool inside = (uint)fy < Height;
                int i = 0;
                while (i < width)
                {
                    int fx = x + i;
                    int run = 8 - (fx & 7);                                     // the rest of this tile's 8 pixels
                    if (run > width - i) run = width - i;
                    if (!inside || (uint)fx >= Width)
                    {
                        colours.Slice(row + i, run).Fill(backdrop);
                        if (!opaque.IsEmpty) opaque.Slice(row + i, run).Clear();
                        i += run;
                        continue;
                    }
                    int t = (fy >> 3) * Columns + (fx >> 3);
                    int shown = Shown(t, ppu, patternBase, out bool mirror);
                    int address = patternBase | (shown << 4) | (fy & 7);
                    int low = ppu.ReadChr(address), high = ppu.ReadChr(address | 8);
                    int palette = _palettes[t] << 2;
                    bool paint = skin != null && _tiles[t] == _mapTiles[t];
                    // Flat rows are common on grass. Opacity depends on the pattern,
                    // even if the palette maps a solid tile to the backdrop colour.
                    if (!paint && (low == 0 || low == 255) && (high == 0 || high == 255))
                    {
                        int value = (high & 2) | (low & 1);
                        // Extend across equal map cells, stopping before either goal junction
                        // where the same tile number may select a mirrored pattern.
                        if (skin == null && shown != LeftJunctionTile && shown != RightJunctionTile)
                        {
                            int next = t + 1;
                            while (run < width - i && fx + run < Width && _tiles[next] == shown && _palettes[next] == _palettes[t])
                            {
                                int remaining = width - i - run;
                                run += remaining < 8 ? remaining : 8;
                                next++;
                            }
                        }
                        colours.Slice(row + i, run).Fill(colour[palette | value]);
                        if (!opaque.IsEmpty) opaque.Slice(row + i, run).Fill(value != 0);
                        i += run;
                        continue;
                    }
                    for (int k = 0; k < run; k++)
                    {
                        int bit = mirror ? (fx + k) & 7 : 7 - ((fx + k) & 7);
                        int value = ((high >> bit & 1) << 1) | (low >> bit & 1);
                        byte original = colour[palette | value];
                        colours[row + i + k] = paint
                            ? skin!.FieldPixel(fx + k, fy, value == 0 ? 0 : palette | value, original, colour[13], backdrop, colour[3])
                            : original;
                        if (!opaque.IsEmpty) opaque[row + i + k] = value != 0;
                    }
                    i += run;
                }
            }
        }

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address, int bank) => ClassicCpuSpace.Read(ram, rom, address, bank);

        private static int Word(Span<byte> ram, ClassicPrgRom rom, int address, int bank) =>
            Read(ram, rom, address, bank) | Read(ram, rom, address + 1, bank) << 8;
    }
}
