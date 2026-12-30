using System;
using Kunio.Game.Core;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>
    /// E22.c: the stadium screens and the "GOAL!" band as the T358 hack draws them (tasks/E22-screen-polish/c-goal-screen/NOTES.md).
    /// <list type="bullet">
    /// <item>Stadium (00/05, 00/08, 00/0A, 00/0C): the hack keeps the original's name tables and attributes; its tiles are 16-colour, its
    /// colours <see cref="StadiumArt(ReadOnlySpan{byte}, ReadOnlySpan{byte}, ReadOnlySpan{byte})"/>'s palette rows, and on the ground rows
    /// 24-29 it writes tiles $10, $20, $02, $02, $20, $20 where the original has $11, $21 ×5 (striped grass).</item>
    /// <item>Band: during sub-screen 3 after a goal (<c>$5C</c> bit 1) the HUD lines 184-236 (the HUD name table's pixel lines 187-239; in
    /// lines 237-239 the hack shows attribute bytes as tiles, overscan, drawn black here) are black with "GOAL!" (HUD tiles, palette
    /// row 2: $37 / $27); the letters appear in the band's 11th frame; from the 16th a white shine (palette row 3) runs over the 32-pixel
    /// attribute groups, three frames each: 1-7 once (group 7 then stays), from frame 43 groups 1-6 every 24 frames (T358Machine,
    /// frames since the sub-screen began). From frame 196 the hack fades its RGB colours to black; the band here ends with the
    /// sub-screen instead.</item>
    /// </list>
    /// The fade of these screens is the original's: the colours dim with the original's palette (entry 1, white $30 when lit).
    /// </summary>
    public sealed class StadiumArt
    {
        public const int BandTop = 184, BandLines = 56;

        // Screen line 184 shows the HUD name table's pixel line 187 (row 23, line 3): T358Machine.
        private const int HudScroll = 187;
        private const int Tiles = 256, TilePixels = 64;

        private readonly byte[] _colours, _tiles, _hud;

        // Band palette rows 0 (row 23), 2 (the letters) and 3 (the shine), colour numbers 0-3; 4-15 black.
        private static readonly byte[][] BandRows =
        {
            new byte[] { 0x2A, 0x30, 0x0F, 0x1A }, new byte[] { 0x2A, 0x30, 0x0F, 0x1A },
            new byte[] { 0x2A, 0x37, 0x0F, 0x27 }, new byte[] { 0x2A, 0x30, 0x0F, 0x30 },
        };

        // Band name table rows 23-29 (T358's HUD table after a goal; rows 24-29 are shown); 0x0F black, 0x02 the band.
        private static readonly byte[] Band = BuildBand();

        /// <param name="palette">4 rows × 16 NES colours.</param>
        /// <param name="tiles">256 stadium tiles × 64 colour numbers.</param>
        /// <param name="hud">256 HUD tiles × 64 colour numbers.</param>
        /// <param name="rom">The local pack's match data, including the status layouts at 07:E219.</param>
        public StadiumArt(ReadOnlySpan<byte> palette, ReadOnlySpan<byte> tiles, ReadOnlySpan<byte> hud, ClassicPrgRom? rom = null)
        {
            if (palette.Length != 64) throw new ArgumentException("Four rows of 16 colours.", nameof(palette));
            if (tiles.Length != Tiles * TilePixels) throw new ArgumentException("256 tiles of 64 pixels.", nameof(tiles));
            if (hud.Length != Tiles * TilePixels) throw new ArgumentException("256 tiles of 64 pixels.", nameof(hud));
            _colours = palette.ToArray();
            _tiles = tiles.ToArray();
            _hud = hud.ToArray();
            if (rom != null)
                for (int kind = 0; kind < _messages.Length; kind++)
                    if (kind != (int)MatchBanner.Goal) _messages[kind] = ReadMessage(rom, kind);
        }

        private readonly byte[]?[] _messages = new byte[6][];
        internal ReadOnlySpan<byte> Message(MatchBanner kind) => _messages[(int)kind];

        // 07:E170 writes 21, 20 and 21 tiles, starting at the same column (ClassicStatusBar).
        // Trim the blank ends before fitting the lettering to the map. Keep short messages at native size.
        private byte[]? ReadMessage(ClassicPrgRom rom, int kind)
        {
            const int stride = 21 * 8;
            Span<byte> source = stackalloc byte[stride * Hud.BannerHeight];
            source.Fill(Hud.Backdrop);
            int left = stride, right = -1;
            try
            {
                ushort pointer = rom.ReadWord(ClassicRomAddress.Source(7, (ushort)(0xE219 + kind * 2)));
                var tiles = rom.Slice(ClassicRomAddress.Source(7, pointer), 0x3E);
                for (int i = 0; i < tiles.Length; i++)
                {
                    int row = i < 0x15 ? 0 : i < 0x29 ? 1 : 2;
                    int column = i - (row == 0 ? 0 : row == 1 ? 0x15 : 0x29);
                    for (int p = 0; p < TilePixels; p++)
                    {
                        int value = _hud[tiles[i] * TilePixels + p];
                        if (value != 1 && value != 3) continue;
                        int x = column * 8 + p % 8;
                        source[(row * 8 + p / 8) * stride + x] = BandRows[2][value];
                        if (x < left) left = x;
                        if (x > right) right = x;
                    }
                }
            }
            catch (ClassicDataMissingException) { return null; } // Sparse pack. Hud uses the interface font.
            if (right < left) return null;
            int length = right - left + 1, width = length < Hud.MapWidth - 8 ? length : Hud.MapWidth - 8;
            var result = new byte[Hud.MapWidth * Hud.BannerHeight];
            result.AsSpan().Fill(Hud.Backdrop);
            for (int y = 0; y < Hud.BannerHeight; y++)
                for (int x = 0; x < width; x++)
                    result[y * Hud.MapWidth + (Hud.MapWidth - width) / 2 + x] =
                        source[y * stride + left + (2 * x + 1) * length / (2 * width)];
            return result;
        }

        /// <summary>Sub-screens drawn with the stadium: 00/05, 00/08, 00/0A, 00/0C.</summary>
        public static bool IsStadium(ReadOnlySpan<byte> ram)
        {
            var image = new ClassicMatchState(ram);
            int sub = image.Subscreen;
            return image.Screen == 0 && (sub == 0x05 || sub == 0x08 || sub == 0x0A || sub == 0x0C);
        }

        /// <summary>Sub-screen 3 after a goal (<c>$5C</c> = $42; $40 at the end of a half).</summary>
        public static bool IsGoal(ReadOnlySpan<byte> ram)
        {
            var image = new ClassicMatchState(ram);
            return image.Screen == 0 && image.Subscreen == 3 && (image.Flags & 0x02) != 0;
        }

        /// <summary>The tile T358 shows for the original's <paramref name="tile"/> at name table row <paramref name="row"/>.</summary>
        public static int Tile(int tile, int row)
        {
            if (row < 24 || row > 29) return tile;
            if (tile == 0x11) return 0x10;
            if (tile == 0x21) return row == 26 || row == 27 ? 0x02 : 0x20;
            return tile;
        }

        /// <summary>Colour number (0-15) of pixel (<paramref name="x"/>, <paramref name="y"/>) of stadium tile <paramref name="tile"/>.</summary>
        public int Value(int tile, int y, int x) => _tiles[tile * TilePixels + y * 8 + x];

        /// <summary>NES colour of colour number <paramref name="value"/> in palette row <paramref name="row"/>, dimmed to the original's
        /// brightness <paramref name="white"/> (its palette entry 1).</summary>
        public byte Colour(int row, int value, byte white) => Dim(_colours[(row & 3) * 16 + value], white);

        /// <summary>The NES fade: the original's white entry $30 / $20 / $10 / $00 / $0F gives 0-4 steps of −$10 (below $00: black).</summary>
        public static byte Dim(byte colour, byte white)
        {
            int level = white >> 4, steps = white == 0x0F ? 4 : 3 - (level > 3 ? 3 : level);
            if (steps == 0 || colour == 0x0F) return colour;
            int c = colour - steps * 0x10;
            return c < 0 ? (byte)0x0F : (byte)c;
        }

        /// <summary>
        /// Background colour of name table pixel (<paramref name="px"/>, <paramref name="py"/>) (0-511 × 0-239, the two name tables side by
        /// side): through this art, or through the PPU's own tiles and palette when <paramref name="art"/> is null.
        /// </summary>
        public static byte Sample(PpuState s, StadiumArt? art, int px, int py) => Sample(s, art, px, py, out _);

        // Four 128 x 128 palette pages, each with 16 x 16 tiles in hardware order.
        public static int AtlasIndex(int tile, int palette, int x, int y) =>
            ((tile >> 4) * 8 + (y & 7)) * StadiumSkin.AtlasWidth + palette * 128 + (tile & 15) * 8 + (x & 7);

        internal static byte Sample(PpuState s, StadiumArt? art, int px, int py, out int index)
        {
            int tile = ResolveTile(s, art, px, py, out int row);
            index = AtlasIndex(tile, row, px, py);
            return TileColour(s, art, tile, row, px, py);
        }

        private static int ResolveTile(PpuState s, StadiumArt? art, int px, int py, out int row)
        {
            int tx = (px >> 3) & 63, ty = py >> 3;
            int nt = 0x2000 | (tx >= 32 ? 0x400 : 0);
            int tile = s.Vram[s.VramIndex(nt | ty << 5 | (tx & 31))];
            int attribute = s.Vram[s.VramIndex(nt | 0x3C0 | (ty >> 2) << 3 | (tx & 31) >> 2)];
            row = (attribute >> (((ty & 2) << 1) | (tx & 2))) & 3;
            return art == null ? tile : Tile(tile, ty);
        }

        private static int PatternAddress(PpuState s, int tile, int py) =>
            ((s.Control & 0x10) << 8) | (tile << 4) | (py & 7);

        internal static byte TileColour(PpuState s, StadiumArt? art, int tile, int row, int px, int py)
        {
            if (art != null)
            {
                int value = art.Value(tile, py & 7, px & 7);
                return value == 0 ? s.PaletteColor(0) : art.Colour(row, value, s.Palette[1]);
            }
            int address = PatternAddress(s, tile, py), bit = 7 - (px & 7);
            int v = ((s.ReadChr(address) >> bit) & 1) | (((s.ReadChr(address | 8) >> bit) & 1) << 1);
            return v == 0 ? s.PaletteColor(0) : s.PaletteColor((row << 2) | v);
        }

        /// <summary>
        /// Renders the stadium background wider and taller than the console frame: <paramref name="width"/> × <paramref name="height"/>
        /// canvas pixels whose console-frame pixel (0, 0) is at (<paramref name="frameX"/>, <paramref name="frameY"/>), scrolled as the
        /// frame (<paramref name="scrollX"/> 0-511, <paramref name="scrollY"/>). Left and right the name tables wrap; above the
        /// frame the crowd repeats (rows 0-15), below it the ground's last row.
        /// </summary>
        public static void RenderWide(PpuState s, StadiumArt? art, int scrollX, int scrollY, Span<byte> canvas, int canvasWidth, int x0, int y0,
            int width, int height, int frameX, int frameY, StadiumSkin? skin = null) =>
            ComposeWide(s, art, scrollX, scrollY, canvas, canvasWidth, x0, y0, width, height, frameX, frameY, skin, null);

        // The editor needs the entire background. During a match only the exposed margins need rendering.
        internal static void ComposeWide(PpuState s, StadiumArt? art, int scrollX, int scrollY, Span<byte> canvas, int canvasWidth,
            int x0, int y0, int width, int height, int frameX, int frameY, StadiumSkin? skin, PpuFrame? frame)
        {
            Span<byte> colours = stackalloc byte[64];
            byte backdrop = s.PaletteColor(0);
            int stride = art == null ? 4 : 16;
            for (int row = 0; row < 4; row++)
            {
                colours[row * stride] = backdrop;
                for (int i = 1; i < stride; i++)
                    colours[row * stride + i] = art == null ? s.PaletteColor(row * 4 + i) : art.Colour(row, i, s.Palette[1]);
            }

            // Without replacement art the PPU masks the first eight pixels. Keep the name table visible there.
            int left = frameX - x0 + (art == null ? 8 : 0);
            int right = frameX - x0 + PpuFrame.Width;
            if (left < 0) left = 0;
            if (right > width) right = width;
            int startX = scrollX + x0 - frameX;
            for (int y = y0; y < y0 + height; y++)
            {
                int fy = y - frameY;
                int py = scrollY + fy;
                if (py < 0) py &= 127;
                else if (py >= PpuFrame.Height) py = PpuFrame.Height - 8 + (py & 7);
                Span<byte> line = canvas.Slice(y * canvasWidth + x0, width);
                if (frame == null || (uint)fy >= PpuFrame.Height || left >= right)
                {
                    RenderRow(s, art, skin, colours, startX, py, line);
                    continue;
                }
                RenderRow(s, art, skin, colours, startX, py, line.Slice(0, left));
                frame.Line(fy).Slice(x0 + left - frameX, right - left).CopyTo(line.Slice(left));
                RenderRow(s, art, skin, colours, startX + right, py, line.Slice(right));
            }
        }

        private static void RenderRow(PpuState s, StadiumArt? art, StadiumSkin? skin, ReadOnlySpan<byte> colours,
            int startX, int py, Span<byte> line)
        {
            // Each run ends at the next tile boundary, including the wrap between name tables.
            for (int x = 0; x < line.Length;)
            {
                int px = (startX + x) & 511;
                int tile = ResolveTile(s, art, px, py, out int row);
                int offset = px & 7;
                int count = 8 - offset;
                if (count > line.Length - x) count = line.Length - x;
                if (art != null)
                {
                    int source = tile * TilePixels + (py & 7) * 8 + offset;
                    for (int i = 0; i < count; i++)
                        line[x + i] = colours[row * 16 + art._tiles[source + i]];
                }
                else
                {
                    int address = PatternAddress(s, tile, py);
                    int low = s.ReadChr(address), high = s.ReadChr(address | 8);
                    for (int i = 0; i < count; i++)
                    {
                        int bit = 7 - offset - i;
                        int value = ((low >> bit) & 1) | (((high >> bit) & 1) << 1);
                        line[x + i] = colours[row * 4 + value];
                    }
                }
                if (skin != null)
                {
                    int index = AtlasIndex(tile, row, px, py);
                    for (int i = 0; i < count; i++)
                        line[x + i] = skin.StandPixel(px + i, py, line[x + i], s.Palette[1], index + i);
                }
                x += count;
            }
        }

        /// <summary>
        /// The band in frame <paramref name="frame"/> (1 = the sub-screen's first) into <paramref name="target"/>: band lines
        /// <paramref name="firstLine"/>.. (0 = screen line 184), <paramref name="lines"/> of them, centred in <paramref name="width"/>
        /// pixels (outside the band's 256: black).
        /// </summary>
        public void RenderBand(int frame, Span<byte> target, int width, int firstLine, int lines)
        {
            int side = (width - PpuFrame.Width) / 2;
            int shine = frame < 16 ? -1 : frame < 43 ? (frame - 16 < 21 ? (frame - 16) / 3 + 1 : -1)
                : (frame - 43) % 24 < 18 ? (frame - 43) % 24 / 3 + 1 : -1;
            for (int l = 0; l < lines; l++)
            {
                int y = HudScroll + firstLine + l, ty = y >> 3;
                Span<byte> line = target.Slice(l * width, width);
                line.Fill(0x0F);
                if (ty > 29) continue;                                          // the hack's overscan lines: attribute bytes as tiles
                for (int x = 0; x < PpuFrame.Width; x++)
                {
                    int tx = x >> 3, tile = Band[(ty - 23) * 32 + tx];
                    if (frame < 11 && ty >= 24 && ty <= 26 && tile != 0x0F && tile != 0x02) tile = 0x02;
                    int row = ty < 24 ? 0 : ty >= 28 ? 2 : tx >> 2 == shine || (frame >= 34 && tx >> 2 == 7) ? 3 : 2;
                    int value = _hud[tile * TilePixels + (y & 7) * 8 + (x & 7)];
                    int px = side + x;
                    if ((uint)px < (uint)width) line[px] = value > 3 ? (byte)0x0F : BandRows[row][value];
                }
            }
        }

        private static byte[] BuildBand()
        {
            var cells = new byte[7 * 32];
            cells.AsSpan().Fill(0x0F);
            void Run(int row, int column, int first, int count, int step)
            {
                for (int i = 0; i < count; i++) cells[(row - 23) * 32 + column + i] = (byte)(first + i * step);
            }
            for (int r = 24; r <= 26; r++) Run(r, 6, 0x02, 4, 0);
            Run(24, 10, 0x04, 11, 1); Run(24, 21, 0x4C, 1, 0); Run(24, 22, 0x02, 5, 0);
            Run(25, 10, 0x14, 9, 1); Run(25, 19, 0x02, 1, 0); Run(25, 20, 0x1E, 2, 1); Run(25, 22, 0x02, 4, 0);
            Run(26, 10, 0x24, 12, 1); Run(26, 22, 0x02, 5, 0);
            return cells;
        }
    }
}
