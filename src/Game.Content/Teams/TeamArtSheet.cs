using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        public const byte EmblemIndex = 96, HeadPreview = 112, BodyIndex = 128, Label = 253, Grid = 254;

        /// <summary>E27.b: the v2 template's width in shared cells (<see cref="CellWidth"/> each) and its row header for the character
        /// number.</summary>
        public const int SharedColumns = 13, RowHeader = 6;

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

        /// <summary>E27.k: the frames the art editor lists: <see cref="Frames"/> without those whose body pieces are blank for every
        /// classic team, outfield and goalkeeper (T358's $26: its body tiles $99-$BA in body row 9 are empty in all 14 teams and no
        /// player script, $8200 or $9200, shows it; its head is the head of $27, same group).</summary>
        public static IReadOnlyList<int> EditorFrames(T358SpriteImage image)
        {
            if (image is null) throw new ArgumentNullException(nameof(image));
            var pieces = new List<T358Piece>();
            return Frames(image).Where(m => HasBody(image, m, pieces)).ToList();
        }

        private static bool HasBody(T358SpriteImage image, int m, List<T358Piece> pieces)
        {
            if (!image.PlayerFrame(m, pieces)) return false;
            for (int team = 0; team < T358SpriteImage.Teams; team++)
                foreach (bool keeper in new[] { false, true })
                    foreach (T358Piece p in pieces)
                    {
                        if (p.Tile < 0x80) continue;
                        int chr = image.PlayerTile(team, 0, m, p.Tile, keeper);
                        for (int row = 0; row < 8; row++)
                            for (int column = 0; column < 8; column++)
                                if (image.Pixel(chr, row, column) != 0) return true;
                    }
            return false;
        }

        /// <summary>Frame <paramref name="m"/> of <paramref name="character"/> with <paramref name="art"/>'s heads and the bodies of
        /// classic team <paramref name="bodyTeam"/> (E7.r: a goalkeeper's bodies with <paramref name="keeper"/>; E27.b: the head pieces
        /// alone without <paramref name="bodies"/>, so that no body piece hides a head pixel).</summary>
        public static ArtCell Layout(T358SpriteImage image, TeamArt art, int bodyTeam, int character, int m, bool keeper = false, bool bodies = true)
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
                if (!head && !bodies) continue;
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

        /// <summary>E27.b: the template PNG of <paramref name="art"/> (bodies of classic team <paramref name="bodyTeam"/>), layout v2
        /// (<see cref="Geometry"/>): the shared block, one row of head cells per character, the emblem.</summary>
        public static byte[] Export(T358SpriteImage image, TeamArt art, int bodyTeam)
        {
            TemplateLayout g = Geometry(image);
            var pixels = new byte[g.Width * g.Height];
            for (int i = 0; i < g.Groups.Count; i++)                               // the shared block: bodies, the first character's heads
            {
                ArtCell cell = Layout(image, art, bodyTeam, 0, g.Groups[i].Frame);
                (int left, int top) = g.SharedCell(i);
                for (int y = 0; y < CellHeight; y++)
                    for (int x = 0; x < CellWidth; x++)
                    {
                        byte v = cell.Index[y * CellWidth + x];
                        pixels[(top + y) * g.Width + left + x] = x == 0 || y == 0 ? Grid : v > 0 && v < 16 ? (byte)(HeadPreview + v) : v;
                    }
                DrawHex(pixels, g.Width, left + 2, top + 59, g.Groups[i].Frame);
            }
            for (int c = 0; c < TeamArt.Characters; c++)
            {
                int rowTop = g.HeadCell(c, 0).Top;
                DrawHex(pixels, g.Width, 0, rowTop + 2, c + 1, digits: 1);
                for (int i = 0; i < g.Groups.Count; i++)
                {
                    ArtCell cell = Layout(image, art, bodyTeam, c, g.Groups[i].Frame, bodies: false);
                    (int left, int top) = g.HeadCell(c, i);
                    RectI box = g.Groups[i].Box;
                    for (int y = 0; y < g.HeadCellHeight; y++)
                        for (int x = 0; x < g.HeadCellWidth; x++)
                        {
                            int cx = box.X + x - 1, cy = box.Y + y - 1;
                            pixels[(top + y) * g.Width + left + x] = x == 0 || y == 0 ? Grid
                                : x <= box.Width && y <= box.Height ? cell.Index[cy * CellWidth + cx] : (byte)0;
                        }
                    DrawHex(pixels, g.Width, left + 2, top + g.HeadHeight + 2, g.Groups[i].Frame);
                }
            }
            for (int x = 0; x < g.Width; x++) pixels[g.EmblemTop * g.Width + x] = Grid;
            for (int y = 0; y < TeamArt.EmblemSize; y++)
                for (int x = 0; x < TeamArt.EmblemSize; x++)
                    pixels[(g.EmblemY + y) * g.Width + EmblemX + x] = (byte)(EmblemIndex + art.Emblem[y * TeamArt.EmblemSize + x]);
            return IndexedPng.Encode(g.Width, g.Height, pixels, Palette(image, art));
        }

        /// <summary>The v1 template (E7.u: every frame of every character, <see cref="Width"/> × <see cref="Height"/>); still imported.</summary>
        public static byte[] ExportV1(T358SpriteImage image, TeamArt art, int bodyTeam)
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
                    DrawHex(pixels, Width, left + 2, top + 59, frames[i]);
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
            Array.Copy(pal, 0, pal, HeadPreview * 3, 16 * 3);                      // E27.b: the shared block's heads (character 1)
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
            bool v1 = sheet.Width == Width && sheet.Height == Height;
            TemplateLayout g = Geometry(image);
            if (!v1 && (sheet.Width != g.Width || sheet.Height != g.Height))
            {
                problems.Add(new ArtProblem(ArtProblemKind.BadImage, -1, -1, sheet.Width, sheet.Height,
                    $"the template is {g.Width} x {g.Height} px (or the old {Width} x {Height})"));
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
                // The cell pixels (x0..x1, y0..y1) of frame m read from the sheet at (ox + x, oy + y).
                void Read(ArtCell cell, int ox, int oy, int x0, int y0, int x1, int y1)
                {
                    for (int y = y0; y < y1; y++)
                        for (int x = x0; x < x1; x++)
                        {
                            int head = cell.Head[y * CellWidth + x];
                            if (head < 0) continue;
                            byte v = sheet.Pixels[(oy + y) * sheet.Width + ox + x];
                            int slot = v == 0 ? 0 : v >> 4 == c && (v & 15) != 0 ? v & 15 : -1;
                            if (slot < 0)
                            {
                                problems.Add(new ArtProblem(ArtProblemKind.BadIndex, c, cell.Frame, x, y, $"index {v} is not a colour of this character"));
                                continue;
                            }
                            int tile = head >> 6, row = head >> 3 & 7, column = head & 7;
                            if (slot == baseline.HeadPixel(c, tile, row, column)) continue;
                            if (changed.TryGetValue(head, out var was) && was.Slot != slot)
                                problems.Add(new ArtProblem(ArtProblemKind.Conflict, c, cell.Frame, x, y,
                                    $"tile {tile / 32:X2} pixel ({column}, {row}) is {was.Slot} in frame {was.Frame:X2} and {slot} here"));
                            else changed[head] = (slot, cell.Frame);
                        }
                }
                if (v1)
                    for (int i = 0; i < frames.Count; i++)
                        Read(Layout(image, baseline, bodyTeam, c, frames[i]), i % Columns * CellWidth, c * BlockHeight + i / Columns * CellHeight,
                            1, 1, CellWidth, CellHeight);
                else
                    for (int i = 0; i < g.Groups.Count; i++)
                    {
                        (int left, int top) = g.HeadCell(c, i);
                        RectI box = g.Groups[i].Box;
                        Read(Layout(image, baseline, bodyTeam, c, g.Groups[i].Frame, bodies: false), left + 1 - box.X, top + 1 - box.Y,
                            box.X, box.Y, box.X + box.Width, box.Y + box.Height);
                    }
                foreach (var kv in changed) art.SetHeadPixel(c, kv.Key >> 6, kv.Key >> 3 & 7, kv.Key & 7, kv.Value.Slot);
            }
            for (int y = 0; y < TeamArt.EmblemSize; y++)
                for (int x = 0; x < TeamArt.EmblemSize; x++)
                {
                    byte v = sheet.Pixels[((v1 ? EmblemY : g.EmblemY) + y) * sheet.Width + EmblemX + x];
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

        internal static void DrawHex(byte[] pixels, int width, int x, int y, int value, int digits = 2)
        {
            for (int d = 0; d < digits; d++)
            {
                ushort g = Digits[value >> 4 * (digits - 1 - d) & 15];
                for (int row = 0; row < 5; row++)
                    for (int column = 0; column < 3; column++)
                        if ((g >> (14 - row * 3 - column) & 1) != 0) pixels[(y + row) * width + x + d * 4 + column] = Label;
            }
        }

        /// <summary>
        /// E27.b: the player frames grouped by the head they draw: the same head tiles with the same flips at the same offsets from the
        /// head's corner; a mirrored head (tiles flipped in X, offsets mirrored) joins the group of its first frame. Groups are ordered by
        /// their first frame (136 frames in 26 groups in T358's image). Every head pixel a frame draws is drawn by its group's first frame.
        /// E27.o: <see cref="HeadGroup.Frame"/>, the frame the template draws, is the first frame with a body among those with the first
        /// frame's head unmirrored (the same pieces at the same offsets, so the same <see cref="HeadGroup.Box"/>): group {$26, $27} shows
        /// $27, as $26 has no body (<see cref="EditorFrames"/>).
        /// </summary>
        public static IReadOnlyList<HeadGroup> HeadGroups(T358SpriteImage image)
        {
            if (image is null) throw new ArgumentNullException(nameof(image));
            var groups = new List<HeadGroup>();
            var byKey = new Dictionary<string, HeadGroup>();
            var pieces = new List<T358Piece>();
            var scratch = new List<T358Piece>();
            foreach (int m in Frames(image))
            {
                image.PlayerFrame(m, pieces);
                var heads = pieces.FindAll(p => p.Tile < 0x80);
                int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue;
                foreach (T358Piece p in heads) { minX = Math.Min(minX, p.Dx); minY = Math.Min(minY, p.Dy); maxX = Math.Max(maxX, p.Dx); }
                string Key(bool mirror)
                {
                    var items = new List<(int Y, int X, int Tile, int Flips)>();
                    foreach (T358Piece p in heads)
                        items.Add((p.Dy - minY, mirror ? maxX - p.Dx : p.Dx - minX, image.HeadOffset(m, p.Tile) / 32, (p.Attributes & 0xC0) ^ (mirror ? 0x40 : 0)));
                    items.Sort();
                    return string.Join(";", items);
                }
                string a = Key(false), b = Key(true);
                string key = string.CompareOrdinal(a, b) <= 0 ? a : b;
                if (byKey.TryGetValue(key, out HeadGroup? group))
                {
                    if (!group.HasBody && a == group.HeadKey && HasBody(image, m, scratch)) group.Show(m);
                }
                else
                {
                    int maxY = int.MinValue;
                    foreach (T358Piece p in heads) maxY = Math.Max(maxY, p.Dy);
                    int x0 = Math.Max(1, AnchorX + minX), y0 = Math.Max(1, AnchorY + minY);
                    int x1 = Math.Min(CellWidth, AnchorX + maxX + 8), y1 = Math.Min(CellHeight, AnchorY + maxY + 8);
                    group = new HeadGroup(m, new RectI(x0, y0, x1 - x0, y1 - y0), a, HasBody(image, m, scratch));
                    byKey[key] = group;
                    groups.Add(group);
                }
                group.Add(m);
            }
            return groups;
        }

        /// <summary>E27.b: the v2 template's layout for <paramref name="image"/>'s frames.</summary>
        public static TemplateLayout Geometry(T358SpriteImage image)
        {
            IReadOnlyList<HeadGroup> groups = HeadGroups(image);
            int width = 0, height = 0;
            foreach (HeadGroup g in groups) { width = Math.Max(width, g.Box.Width); height = Math.Max(height, g.Box.Height); }
            return new TemplateLayout(groups, width, height);
        }
    }

    /// <summary>E27.b: frames that draw the same head (<see cref="TeamArtSheet.HeadGroups"/>); <see cref="Frame"/> is the one the template
    /// draws: the first, or the first with a body and the same head (E27.o).</summary>
    public sealed class HeadGroup
    {
        private readonly List<int> _frames = new List<int>();

        internal HeadGroup(int frame, RectI box, string headKey, bool hasBody) { Frame = frame; Box = box; HeadKey = headKey; HasBody = hasBody; }

        public int Frame { get; private set; }

        internal string HeadKey { get; }
        internal bool HasBody { get; private set; }

        internal void Show(int m) { Frame = m; HasBody = true; }

        /// <summary>The cell pixels of the first frame's head pieces (the head cell shows them from its corner).</summary>
        public RectI Box { get; }
        public IReadOnlyList<int> Frames => _frames;

        internal void Add(int m) => _frames.Add(m);
    }

    /// <summary>A rectangle of cell pixels.</summary>
    public readonly struct RectI
    {
        public RectI(int x, int y, int width, int height) { X = x; Y = y; Width = width; Height = height; }
        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }
    }

    /// <summary>
    /// E27.b: the v2 template (research/notes/SPRITE_TEMPLATE.md): <see cref="TeamArtSheet.SharedColumns"/> cells wide; the shared block
    /// (each head group's first frame with the bodies and the first character's heads, locked), then per character the head cells
    /// (the group's first frame, head pieces only, from the corner of <see cref="HeadGroup.Box"/>, a grid line left and on top, the frame
    /// id under it)
    /// after a row header with the character's number, then the emblem block.
    /// </summary>
    public sealed class TemplateLayout
    {
        internal TemplateLayout(IReadOnlyList<HeadGroup> groups, int headWidth, int headHeight)
        {
            Groups = groups;
            HeadWidth = headWidth;
            HeadHeight = headHeight;
            Width = TeamArtSheet.SharedColumns * TeamArtSheet.CellWidth;
            SharedRows = (groups.Count + TeamArtSheet.SharedColumns - 1) / TeamArtSheet.SharedColumns;
            HeadCellWidth = headWidth + 1;
            HeadCellHeight = headHeight + 1 + 7;
            HeadColumns = Math.Max(1, (Width - TeamArtSheet.RowHeader) / HeadCellWidth);
            HeadRows = (groups.Count + HeadColumns - 1) / HeadColumns;
            HeadTop = SharedRows * TeamArtSheet.CellHeight;
            EmblemTop = HeadTop + TeamArt.Characters * HeadRows * HeadCellHeight;
            Height = EmblemTop + TeamArtSheet.CellHeight;
        }

        public IReadOnlyList<HeadGroup> Groups { get; }

        /// <summary>The largest head of the groups (the head cells' drawing area).</summary>
        public int HeadWidth { get; }
        public int HeadHeight { get; }

        public int Width { get; }
        public int Height { get; }
        public int SharedRows { get; }
        public int HeadCellWidth { get; }
        public int HeadCellHeight { get; }
        public int HeadColumns { get; }

        /// <summary>Rows of head cells per character.</summary>
        public int HeadRows { get; }

        public int HeadTop { get; }
        public int EmblemTop { get; }
        public int EmblemY => EmblemTop + 4;

        /// <summary>The sheet position of shared cell <paramref name="group"/>.</summary>
        public (int Left, int Top) SharedCell(int group) =>
            (group % TeamArtSheet.SharedColumns * TeamArtSheet.CellWidth, group / TeamArtSheet.SharedColumns * TeamArtSheet.CellHeight);

        /// <summary>The sheet position of <paramref name="character"/>'s head cell of <paramref name="group"/>.</summary>
        public (int Left, int Top) HeadCell(int character, int group) =>
            (TeamArtSheet.RowHeader + group % HeadColumns * HeadCellWidth,
             HeadTop + (character * HeadRows + group / HeadColumns) * HeadCellHeight);
    }
}
