using System;
using System.Collections.Generic;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>
    /// E16.b: replacement art for the players' CHR tiles in the modern view (docs/CONTENT_PACKS.md §3.15). A tile is 8 × 8 indices:
    /// 0 transparent, 1-8 the kit roles (<see cref="KitRole"/> + 1), 9-15 the sheets' own colours (<see cref="OwnColours"/>).
    /// A player part whose CHR tile has art here is drawn from it with the object's colour row (<see cref="SpritePalettes"/>, slot =
    /// index); other tiles keep the CHR and the kit. Not used while T358's players are drawn (developer, 2026-12-03).
    /// </summary>
    public sealed class SpriteSheets
    {
        public const int Roles = Kit.Roles, OwnColourCount = 7, MaxIndex = Roles + OwnColourCount;
        private readonly Dictionary<int, byte[]> _tiles = new Dictionary<int, byte[]>();
        private readonly byte[] _colours = new byte[OwnColourCount * 3];

        /// <summary>Tiles with art.</summary>
        public int Count => _tiles.Count;

        /// <summary>RGB of indices 9-15 (the last sheet added gives them).</summary>
        public ReadOnlySpan<byte> OwnColours => _colours;

        /// <summary>Adds <paramref name="count"/> tiles from CHR tile <paramref name="firstTile"/> (CHR offset / 16): 64 indices each in
        /// <paramref name="pixels"/>, and the RGB of indices 9-15 (21 bytes). A later sheet's tile replaces an earlier one's.</summary>
        public void Add(int firstTile, int count, ReadOnlySpan<byte> pixels, ReadOnlySpan<byte> ownColours)
        {
            if (firstTile < 0 || count < 0) throw new ArgumentOutOfRangeException(nameof(firstTile));
            if (pixels.Length != count * 64) throw new ArgumentException("64 indices per tile.", nameof(pixels));
            if (ownColours.Length != _colours.Length) throw new ArgumentException("7 RGB colours.", nameof(ownColours));
            for (int i = 0; i < pixels.Length; i++)
                if (pixels[i] > MaxIndex) throw new ArgumentException($"Index {pixels[i]} is above {MaxIndex}.", nameof(pixels));
            for (int t = 0; t < count; t++) _tiles[firstTile + t] = pixels.Slice(t * 64, 64).ToArray();
            ownColours.CopyTo(_colours);
        }

        /// <summary>The art of CHR tile <paramref name="tile"/> (64 indices, row by row), if any.</summary>
        public bool TryTile(int tile, out byte[] pixels) => _tiles.TryGetValue(tile, out pixels!);
    }
}
