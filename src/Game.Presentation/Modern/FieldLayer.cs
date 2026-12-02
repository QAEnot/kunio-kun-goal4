using System;
using Kunio.Game.Core;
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
    public sealed class FieldLayer
    {
        public const int Columns = 128, Rows = 46, TopRows = 30, BottomRows = 16;
        public const int Width = Columns * 8, Height = Rows * 8;

        private readonly byte[] _tiles = new byte[Columns * Rows];
        private readonly byte[] _palettes = new byte[Columns * Rows];
        private readonly byte[] _mapTiles = new byte[Columns * Rows];
        private readonly byte[] _mapPalettes = new byte[Columns * Rows];
        private int _viewFirst = -1, _viewLast = -1;
        private byte[] _footprintPages = new byte[4];

        /// <summary>Changes whenever the map is built (load, puddles): the HUD's minimap follows it (E14.f).</summary>
        public int Version { get; private set; }

        /// <summary>True after the first <see cref="Load"/>.</summary>
        public bool Loaded { get; private set; }

        /// <summary>Camera X ($ED:$EC) for writes mapped through the 32-column window.</summary>
        public int CameraX { get; set; }

        public byte Tile(int column, int row) => _tiles[row * Columns + column];

        /// <summary>
        /// The right penalty area's line meets its arc at column 98, row 20, where the map has tile $8F; the field banks hold a small framed
        /// square there (the original shows it too). The left side's junction $8E (column 29, row 20) mirrored is the right one: the line runs
        /// x 0-2, 1-3, 2-4 through the three rows and the arc enters from the left in rows 5-7 (E14.k, developer 2026-12-02: draw the line
        /// right in the 16:9 view). The classic view keeps the original picture.
        /// </summary>
        public const int JunctionColumn = 98, JunctionRow = 20;
        public const byte JunctionTile = 0x8F, JunctionMirror = 0x8E;

        /// <summary>The tile drawn at a cell: <see cref="Tile"/>, except the right junction, drawn as <see cref="JunctionMirror"/> mirrored.</summary>
        public byte ShownTile(int column, int row) => Mirrored(row * Columns + column) ? JunctionMirror : _tiles[row * Columns + column];

        private bool Mirrored(int t) => t == JunctionRow * Columns + JunctionColumn && _tiles[t] == JunctionTile;

        public byte Palette(int column, int row) => _palettes[row * Columns + column];

        /// <summary>The map's tile (as loaded or rebuilt), without the changes written since.</summary>
        public byte MapTile(int column, int row) => _mapTiles[row * Columns + column];

        /// <summary>The pages of the footprints queued by the current step (Core's output).</summary>
        public void SetFootprintPages(byte[] pages) => _footprintPages = pages ?? throw new ArgumentNullException(nameof(pages));

        /// <summary>Builds the field from its map: bank $05F3, variant $05E5, puddle bits $05F1 (07:E3D9, E481, E15B).</summary>
        public void Load(Span<byte> ram, ClassicPrgRom rom)
        {
            BuildMap(ram, rom);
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

        private static int MapKey(ReadOnlySpan<byte> ram) => ram[0x5F3] | ram[0x5E5] << 8 | ram[0x5F1] << 16;

        private void BuildMap(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            _mapKey = MapKey(ram);
            Version++;
            int bank = ram[0x5F3];
            if (bank > 6) throw new NotSupportedException("07:E3E0: field source banks outside 0..6 are not modelled.");
            int variant = ram[0x5E5];
            int tileTable = Word(ram, rom, 0x8014 + 2 * variant, bank);
            int attributeTable = Word(ram, rom, 0x801C + 2 * variant, bank);
            for (int page = 0; page < 8; page++)
            {
                int offset = 2 * page + ((ram[0x5F1] >> page & 1) != 0 ? 0x10 : 0);         // E481 with E15B's puddle bit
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
            int patternBase = (ppu.Control & 0x10) << 8;
            byte backdrop = ppu.PaletteColor(0);
            Span<byte> colour = stackalloc byte[16];
            for (int j = 0; j < height; j++)
            {
                int fy = y + j, row = j * width;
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
                    bool mirror = Mirrored(t);
                    int address = patternBase | ((mirror ? JunctionMirror : _tiles[t]) << 4) | (fy & 7);
                    int low = ppu.ReadChr(address), high = ppu.ReadChr(address | 8);
                    int palette = _palettes[t] << 2;
                    for (int v = 1; v < 4; v++) colour[v] = ppu.PaletteColor(palette | v);
                    for (int k = 0; k < run; k++)
                    {
                        int bit = mirror ? (fx + k) & 7 : 7 - ((fx + k) & 7);
                        int value = ((high >> bit & 1) << 1) | (low >> bit & 1);
                        colours[row + i + k] = value == 0 ? backdrop : colour[value];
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
