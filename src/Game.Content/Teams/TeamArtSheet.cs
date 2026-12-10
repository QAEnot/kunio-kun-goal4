using System;
using System.Collections.Generic;
using System.IO;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Sprites;

namespace Kunio.Game.Content.TeamFiles
{
    /// <summary>E7.u: a problem of an imported team art template (research/notes/SPRITE_TEMPLATE.md, "Import rules").</summary>
    public enum ArtProblemKind { BadImage, BadIndex, Conflict }

    /// <summary>E7.u: one problem: the character (-1 the emblem or the whole image), the frame id and the pixel in the cell.</summary>
    public sealed class ArtProblem
    {
        public ArtProblem(ArtProblemKind kind, int character, int frame, int x, int y, string detail)
        {
            Kind = kind; Character = character; Frame = frame; X = x; Y = y; Detail = detail;
        }

        public ArtProblemKind Kind { get; }
        public int Character { get; }
        public int Frame { get; }
        public int X { get; }
        public int Y { get; }
        public string Detail { get; }

        public override string ToString() => $"{Kind} character {Character} frame {Frame:X2} ({X}, {Y}): {Detail}";
    }

    /// <summary>
    /// E7.u: one player frame of a character laid out in a template cell (<see cref="TeamArtSheet.CellWidth"/> ×
    /// <see cref="TeamArtSheet.CellHeight"/>, the object position at (<see cref="TeamArtSheet.AnchorX"/>, <see cref="TeamArtSheet.AnchorY"/>)):
    /// per pixel the sheet index drawn and, for a pixel owned by a head piece, the head pixel it edits
    /// (byte offset of the tile × 64 + row × 8 + column, else -1). A pixel belongs to the topmost piece that is opaque there, else to
    /// the topmost piece covering it.
    /// </summary>
    public sealed class ArtCell
    {
        internal ArtCell(int frame) { Frame = frame; }

        public int Frame { get; }
        public byte[] Index { get; } = new byte[TeamArtSheet.CellWidth * TeamArtSheet.CellHeight];
        public int[] Head { get; } = Fill(TeamArtSheet.CellWidth * TeamArtSheet.CellHeight);

        private static int[] Fill(int n)
        {
            var a = new int[n];
            a.AsSpan().Fill(-1);
            return a;
        }
    }

    /// <summary>
    /// E7.u: the PNG template of a team's art (research/notes/SPRITE_TEMPLATE.md): six character blocks of the frames with heads, then
    /// the emblem; indices 16c + s head pixels of character c, 96 + s the emblem, 128 + s bodies (locked), 253 labels, 254 grid.
    /// </summary>
    public static class TeamArtSheet
    {
        public const int CellWidth = 72, CellHeight = 64, AnchorX = 32, AnchorY = 48, Columns = 12, RowsPerCharacter = 12,
            Width = CellWidth * Columns, BlockHeight = CellHeight * RowsPerCharacter, EmblemTop = BlockHeight * TeamArt.Characters,
            Height = EmblemTop + CellHeight, EmblemX = 4, EmblemY = EmblemTop + 4;

        public const byte EmblemIndex = 96, BodyIndex = 128, Label = 253, Grid = 254;

        /// <summary>The player frames that have head pieces, ascending (136 in T358's image).</summary>
        public static IReadOnlyList<int> Frames(T358SpriteImage image)
        {
            if (image is null) throw new ArgumentNullException(nameof(image));
            var frames = new List<int>();
            var pieces = new List<T358Piece>();
            for (int m = 0; m < 256; m++)
                if (image.PlayerFrame(m, pieces) && pieces.Exists(p => p.Tile < 0x80)) frames.Add(m);
            return frames;
        }

        /// <summary>Frame <paramref name="m"/> of <paramref name="character"/> with <paramref name="art"/>'s heads and the bodies of
        /// classic team <paramref name="bodyTeam"/> (E7.r: a goalkeeper's bodies with <paramref name="keeper"/>).</summary>
        public static ArtCell Layout(T358SpriteImage image, TeamArt art, int bodyTeam, int character, int m, bool keeper = false)
        {
            if (image is null) throw new ArgumentNullException(nameof(image));
            if (art is null) throw new ArgumentNullException(nameof(art));
            var cell = new ArtCell(m);
            var pieces = new List<T358Piece>();
            if (!image.PlayerFrame(m, pieces)) return cell;
            var opaque = new bool[cell.Index.Length];
            for (int i = pieces.Count - 1; i >= 0; i--)    // topmost first: the first opaque piece owns the pixel
            {
                T358Piece p = pieces[i];
                bool head = p.Tile < 0x80;
                int chr = head ? image.HeadOffset(m, p.Tile) : image.PlayerTile(bodyTeam, character, m, p.Tile, keeper);
                for (int row = 0; row < 8; row++)
                    for (int column = 0; column < 8; column++)
                    {
                        int x = AnchorX + p.Dx + column, y = AnchorY + p.Dy + row;
                        if (x < 1 || y < 1 || x >= CellWidth || y >= CellHeight) continue;
                        int k = y * CellWidth + x;
                        if (opaque[k]) continue;
                        int tr = (p.Attributes & 0x80) != 0 ? 7 - row : row, tc = (p.Attributes & 0x40) != 0 ? 7 - column : column;
                        int slot = head ? art.HeadPixel(character, chr, tr, tc) : image.Pixel(chr, tr, tc);
                        if (head && cell.Head[k] < 0 && cell.Index[k] == 0) cell.Head[k] = chr << 6 | tr << 3 | tc;
                        if (slot == 0) continue;
                        opaque[k] = true;
                        cell.Head[k] = head ? chr << 6 | tr << 3 | tc : -1;
                        cell.Index[k] = (byte)(head || slot >= 7 && slot <= 11 ? 16 * character + slot : BodyIndex + slot);
                    }
            }

            return cell;
        }

        /// <summary>The template PNG of <paramref name="art"/> (bodies of classic team <paramref name="bodyTeam"/>).</summary>
        public static byte[] Export(T358SpriteImage image, TeamArt art, int bodyTeam)
        {
            var pixels = new byte[Width * Height];
            IReadOnlyList<int> frames = Frames(image);
            for (int c = 0; c < TeamArt.Characters; c++)
                for (int i = 0; i < frames.Count; i++)
                {
                    ArtCell cell = Layout(image, art, bodyTeam, c, frames[i]);
                    int left = i % Columns * CellWidth, top = c * BlockHeight + i / Columns * CellHeight;
                    for (int y = 0; y < CellHeight; y++)
                        for (int x = 0; x < CellWidth; x++)
                            pixels[(top + y) * Width + left + x] = x == 0 || y == 0 ? Grid : cell.Index[y * CellWidth + x];
                    DrawHex(pixels, left + 2, top + 59, frames[i]);
                }
            for (int x = 0; x < Width; x++) pixels[EmblemTop * Width + x] = Grid;
            for (int y = 0; y < TeamArt.EmblemSize; y++)
                for (int x = 0; x < TeamArt.EmblemSize; x++)
                    pixels[(EmblemY + y) * Width + EmblemX + x] = (byte)(EmblemIndex + art.Emblem[y * TeamArt.EmblemSize + x]);
            return IndexedPng.Encode(Width, Height, pixels, Palette(image, art));
        }

        /// <summary>The template's 256 RGB entries: previews, the characters' colours (16c + 7..11), the emblem's (99..111).</summary>
        public static byte[] Palette(T358SpriteImage image, TeamArt art)
        {
            var pal = new byte[256 * 3];
            var kit = new byte[12];
            image.KitColours(T358SpriteImage.MenuKits[0], kit);
            byte[] black = new byte[3], white = new byte[3];
            if (!image.StageColour(0x31, black)) black = new byte[3];
            if (!image.StageColour(0x32, white)) white = new byte[] { 255, 255, 255 };
            void Set(int i, ReadOnlySpan<byte> rgb) => rgb.Slice(0, 3).CopyTo(pal.AsSpan(i * 3, 3));
            void Shared(int b)
            {
                Set(b + 1, black); Set(b + 2, white);
                for (int s = 0; s < 4; s++) Set(b + 3 + s, kit.AsSpan(3 * s));
                for (int s = 12; s < 16; s++) Set(b + s, new byte[] { (byte)(s * 12), (byte)(s * 12), (byte)(s * 12) });
            }
            Set(0, new byte[] { 48, 52, 64 });
            for (int c = 0; c < TeamArt.Characters; c++)
            {
                Shared(16 * c);
                for (int s = 0; s < 5; s++) Set(16 * c + 7 + s, art.Colours[c].AsSpan(3 * s));
            }
            Shared(BodyIndex);
            Set(EmblemIndex, new byte[] { 48, 52, 64 });
            Set(EmblemIndex + 1, black); Set(EmblemIndex + 2, white);
            for (int s = 0; s < 13; s++) Set(EmblemIndex + 3 + s, art.EmblemColours.AsSpan(3 * s));
            Set(Label, new byte[] { 255, 220, 64 });
            Set(Grid, new byte[] { 24, 26, 32 });
            return pal;
        }

        /// <summary>
        /// Reads a template back over <paramref name="baseline"/> (the art it was exported from): head pixels changed in a frame write the
        /// tile; copies of a tile pixel that differ from the baseline must agree (<see cref="ArtProblemKind.Conflict"/>); colours from the
        /// palette entries. The result is null when there is a problem.
        /// </summary>
        public static TeamArt? Import(T358SpriteImage image, TeamArt baseline, int bodyTeam, byte[] png, List<ArtProblem> problems)
        {
            if (problems is null) throw new ArgumentNullException(nameof(problems));
            problems.Clear();
            IndexedPng sheet;
            try { sheet = IndexedPng.Decode(png, 8192); }
            catch (InvalidDataException e) { problems.Add(new ArtProblem(ArtProblemKind.BadImage, -1, -1, 0, 0, e.Message)); return null; }
            if (sheet.Width != Width || sheet.Height != Height)
            {
                problems.Add(new ArtProblem(ArtProblemKind.BadImage, -1, -1, sheet.Width, sheet.Height, $"the template is {Width} x {Height} px"));
                return null;
            }
            TeamArt art = baseline.Clone();
            byte Entry(int i, int k) => i * 3 + k < sheet.Palette.Length ? sheet.Palette[i * 3 + k] : (byte)0;
            for (int c = 0; c < TeamArt.Characters; c++)
                for (int k = 0; k < 15; k++) art.Colours[c][k] = Entry(16 * c + 7 + k / 3, k % 3);
            for (int k = 0; k < 39; k++) art.EmblemColours[k] = Entry(EmblemIndex + 3 + k / 3, k % 3);

            IReadOnlyList<int> frames = Frames(image);
            for (int c = 0; c < TeamArt.Characters; c++)
            {
                var changed = new Dictionary<int, (int Slot, int Frame)>();
                for (int i = 0; i < frames.Count; i++)
                {
                    ArtCell cell = Layout(image, baseline, bodyTeam, c, frames[i]);
                    int left = i % Columns * CellWidth, top = c * BlockHeight + i / Columns * CellHeight;
                    for (int y = 1; y < CellHeight; y++)
                        for (int x = 1; x < CellWidth; x++)
                        {
                            int head = cell.Head[y * CellWidth + x];
                            if (head < 0) continue;
                            byte v = sheet.Pixels[(top + y) * Width + left + x];
                            int slot = v == 0 ? 0 : v >> 4 == c && (v & 15) != 0 ? v & 15 : -1;
                            if (slot < 0)
                            {
                                problems.Add(new ArtProblem(ArtProblemKind.BadIndex, c, frames[i], x, y, $"index {v} is not a colour of this character"));
                                continue;
                            }
                            int tile = head >> 6, row = head >> 3 & 7, column = head & 7;
                            if (slot == baseline.HeadPixel(c, tile, row, column)) continue;
                            if (changed.TryGetValue(head, out var was) && was.Slot != slot)
                                problems.Add(new ArtProblem(ArtProblemKind.Conflict, c, frames[i], x, y,
                                    $"tile {tile / 32:X2} pixel ({column}, {row}) is {was.Slot} in frame {was.Frame:X2} and {slot} here"));
                            else changed[head] = (slot, frames[i]);
                        }
                }
                foreach (var kv in changed) art.SetHeadPixel(c, kv.Key >> 6, kv.Key >> 3 & 7, kv.Key & 7, kv.Value.Slot);
            }
            for (int y = 0; y < TeamArt.EmblemSize; y++)
                for (int x = 0; x < TeamArt.EmblemSize; x++)
                {
                    byte v = sheet.Pixels[(EmblemY + y) * Width + EmblemX + x];
                    int slot = v == 0 ? 0 : v >= EmblemIndex && v < EmblemIndex + 16 ? v - EmblemIndex : -1;
                    if (slot < 0) problems.Add(new ArtProblem(ArtProblemKind.BadIndex, -1, -1, x, y, $"index {v} is not an emblem colour"));
                    else art.Emblem[y * TeamArt.EmblemSize + x] = (byte)slot;
                }
            return problems.Count == 0 ? art : null;
        }

        // 3 × 5 hex digits, rows top to bottom, 3 bits each (bit 2 the left column).
        private static readonly ushort[] Digits =
        {
            0x7B6F, 0x2C97, 0x73E7, 0x73CF, 0x5BC9, 0x79CF, 0x79EF, 0x7249, 0x7BEF, 0x7BCF, 0x7BED, 0x6BAE, 0x7927, 0x6B6E, 0x79A7, 0x79A4,
        };

        private static void DrawHex(byte[] pixels, int x, int y, int value)
        {
            for (int d = 0; d < 2; d++)
            {
                ushort g = Digits[d == 0 ? value >> 4 & 15 : value & 15];
                for (int row = 0; row < 5; row++)
                    for (int column = 0; column < 3; column++)
                        if ((g >> (14 - row * 3 - column) & 1) != 0) pixels[(y + row) * Width + x + d * 4 + column] = Label;
            }
        }
    }
}
