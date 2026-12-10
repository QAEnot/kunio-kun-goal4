using System;
using System.Linq;

namespace Kunio.Game.Core.Sprites
{
    /// <summary>
    /// E7.u: a team's own graphics in the T358 tile system (research/notes/SPRITE_TEMPLATE.md): per character 256 head tiles (8 KiB,
    /// 32-byte planar tiles, half h at h × 4 KiB) and five colours (palette slots 7-11, RGB), per team the 56 × 56 emblem (colour slots
    /// 1-15) and its colours (slots 3-15, RGB). Bodies are the shared T358 bodies. File: "KTEAMAR1", then the six characters (heads,
    /// then 15 colour bytes), the emblem's slots, its 39 colour bytes.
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

        public static TeamArt Parse(ReadOnlySpan<byte> file)
        {
            if (file.Length != FileSize || !file.Slice(0, 8).SequenceEqual(Magic)) throw new FormatException("Not a team art file (KTEAMAR1).");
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
            return file;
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
