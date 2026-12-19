using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;

namespace Kunio.Game.Core.Sprites
{
    /// <summary>
    /// E7.u: a team's own graphics in the T358 tile system (research/notes/SPRITE_TEMPLATE.md): per character 256 head tiles (8 KiB,
    /// 32-byte planar tiles, half h at h × 4 KiB) and five colours (palette slots 7-11, RGB), per team the 56 × 56 emblem (colour slots
    /// 1-15) and its colours (slots 3-15, RGB). Unmodified bodies use the shared T358 pieces. File: "KTEAMAR1", then the six characters (heads,
    /// then 15 colour bytes), the emblem's slots, its 39 colour bytes. Optional per-pose art uses KTEAMAR2.
    /// </summary>
    public sealed class TeamArt
    {
        public const int Characters = 6, HeadBytes = 0x2000, ColourBytes = 15, EmblemSize = T358SpriteImage.EmblemSize,
            EmblemColourBytes = 39, FileSize = 8 + Characters * (HeadBytes + ColourBytes) + EmblemSize * EmblemSize + EmblemColourBytes;

        private static readonly byte[] Magic = { (byte)'K', (byte)'T', (byte)'E', (byte)'A', (byte)'M', (byte)'A', (byte)'R', (byte)'1' };

        public byte[][] Heads { get; } = Enumerable.Range(0, Characters).Select(_ => new byte[HeadBytes]).ToArray();

        public byte[][] Colours { get; } = Enumerable.Range(0, Characters).Select(_ => new byte[ColourBytes]).ToArray();

        public byte[] Emblem { get; } = new byte[EmblemSize * EmblemSize];

        public byte[] EmblemColours { get; } = new byte[EmblemColourBytes];

        /// <summary>Colour slot 0-15 of head byte offset <paramref name="tile"/> (a tile's first byte) of a character.</summary>
        public int HeadPixel(int character, int tile, int row, int column) => T358SpriteImage.PlanarPixel(Heads[character], tile, row, column);

        /// <summary>Sets a head pixel's colour slot.</summary>
        public void SetHeadPixel(int character, int tile, int row, int column, int slot)
        {
            byte[] h = Heads[character];
            int bit = 7 - column, a = tile + row;
            for (int plane = 0; plane < 4; plane++)
            {
                int i = a + 8 * plane;
                h[i] = (byte)((h[i] & ~(1 << bit)) | ((slot >> plane & 1) << bit));
            }
        }

        private const int Badge = Characters * 512;
        private readonly SortedDictionary<int, PixelLayers> _drawings = new SortedDictionary<int, PixelLayers>();
        public PixelLayers BadgeLayers { get; private set; } = new PixelLayers();

        private static int Key(int character, int frame, bool keeper)
        {
            if ((uint)character >= Characters || (uint)frame > 255) throw new ArgumentOutOfRangeException();
            return character * 512 + (keeper ? 256 : 0) + frame;
        }

        public PixelLayers? Drawing(int character, int frame, bool keeper) =>
            _drawings.TryGetValue(Key(character, frame, keeper), out var layers) ? layers : null;

        public PixelLayers EditDrawing(int character, int frame, bool keeper)
        {
            int key = Key(character, frame, keeper);
            if (!_drawings.TryGetValue(key, out var layers)) _drawings.Add(key, layers = new PixelLayers());
            return layers;
        }

        public void Restore(ReadOnlySpan<byte> file)
        {
            var source = Parse(file);
            for (int c = 0; c < Characters; c++)
            {
                source.Heads[c].CopyTo(Heads[c], 0);
                source.Colours[c].CopyTo(Colours[c], 0);
            }
            source.Emblem.CopyTo(Emblem, 0);
            source.EmblemColours.CopyTo(EmblemColours, 0);
            _drawings.Clear();
            foreach (var drawing in source._drawings) _drawings.Add(drawing.Key, drawing.Value);
            BadgeLayers = source.BadgeLayers;
        }

        public static TeamArt Parse(ReadOnlySpan<byte> file)
        {
            if (file.Length < FileSize || !file.Slice(0, 7).SequenceEqual(Magic.AsSpan(0, 7)) ||
                (file.Length == FileSize ? file[7] != '1' : file[7] != '2'))
                throw new FormatException("Not a team art file (KTEAMAR1 or KTEAMAR2).");
            var art = new TeamArt();
            int p = 8;
            for (int c = 0; c < Characters; c++)
            {
                file.Slice(p, HeadBytes).CopyTo(art.Heads[c]); p += HeadBytes;
                file.Slice(p, ColourBytes).CopyTo(art.Colours[c]); p += ColourBytes;
            }
            file.Slice(p, art.Emblem.Length).CopyTo(art.Emblem); p += art.Emblem.Length;
            file.Slice(p, EmblemColourBytes).CopyTo(art.EmblemColours);
            if (art.Emblem.Any(s => s > 15)) throw new FormatException("An emblem pixel is not a colour slot 0-15.");
            file = file.Slice(FileSize);
            if (file.IsEmpty) return art;
            if (file.Length < 2) throw new FormatException("Missing drawing count.");
            int count = file[0] | file[1] << 8;
            if (count < 1 || count > Badge + 1) throw new FormatException("Invalid drawing count.");
            file = file.Slice(2);
            int last = -1;
            for (int i = 0; i < count; i++)
            {
                if (file.Length < 3) throw new FormatException("Truncated team drawing.");
                int key = file[0] | file[1] << 8;
                if (key <= last || key > Badge) throw new FormatException("Invalid team drawing index.");
                last = key;
                file = file.Slice(2);
                var drawing = PixelLayers.Read(ref file, key == Badge ? art.Emblem.Length : PixelLayers.FrameSize);
                if (drawing.Empty || key == Badge && drawing.Base != null) throw new FormatException("Invalid team drawing.");
                if (key == Badge) art.BadgeLayers = drawing;
                else art._drawings.Add(key, drawing);
            }
            if (!file.IsEmpty) throw new FormatException("Trailing data after team drawings.");
            return art;
        }

        public byte[] ToBytes()
        {
            var file = new byte[FileSize];
            Magic.CopyTo(file, 0);
            int p = 8;
            for (int c = 0; c < Characters; c++)
            {
                Heads[c].CopyTo(file, p); p += HeadBytes;
                Colours[c].CopyTo(file, p); p += ColourBytes;
            }
            Emblem.CopyTo(file, p); p += Emblem.Length;
            EmblemColours.CopyTo(file, p);
            if (BadgeLayers.Base != null) throw new FormatException("An emblem already has a base.");
            int count = _drawings.Values.Count(d => !d.Empty) + (BadgeLayers.Empty ? 0 : 1);
            if (count == 0) return file;
            using var buffer = new MemoryStream();
            file[7] = (byte)'2';
            buffer.Write(file);
            buffer.WriteByte((byte)count);
            buffer.WriteByte((byte)(count >> 8));
            void Append(int key, PixelLayers drawing)
            {
                if (drawing.Empty) return;
                buffer.WriteByte((byte)key);
                buffer.WriteByte((byte)(key >> 8));
                drawing.Write(buffer, key == Badge ? Emblem.Length : PixelLayers.FrameSize);
            }
            foreach (var item in _drawings) Append(item.Key, item.Value);
            Append(Badge, BadgeLayers);
            return buffer.ToArray();
        }

        public TeamArt Clone() => Parse(ToBytes());

        /// <summary>The art classic team <paramref name="team"/> (0-13) has in <paramref name="image"/>.</summary>
        public static TeamArt FromImage(T358SpriteImage image, int team)
        {
            if (image is null) throw new ArgumentNullException(nameof(image));
            var art = new TeamArt();
            for (int c = 0; c < Characters; c++)
            {
                image.CopyHeads(team, c, art.Heads[c]);
                image.CharacterColours(team, c, art.Colours[c]);
            }
            if (!image.EmblemSlots(team, art.Emblem, art.EmblemColours)) art.Emblem.AsSpan().Fill(2);
            return art;
        }
    }
}
