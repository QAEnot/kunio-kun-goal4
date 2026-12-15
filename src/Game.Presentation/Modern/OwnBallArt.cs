using System;
using System.Collections.Generic;
using Kunio.Game.Core.Shots;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>E27.i: one pixel in its own RGB colour: an offset from a drawn object's point (art) or a place on a picture.</summary>
    public readonly struct RgbPixel
    {
        public RgbPixel(int x, int y, byte r, byte g, byte b) { X = x; Y = y; R = r; G = g; B = b; }
        public int X { get; }
        public int Y { get; }
        public byte R { get; }
        public byte G { get; }
        public byte B { get; }

        public RgbPixel At(int x, int y) => new RgbPixel(x, y, R, G, B);
    }

    /// <summary>
    /// E27.i: the ball art of custom supers (<see cref="CustomSuper"/>, mods' <c>super-art</c>): per super key the pixels of each look
    /// (offsets from the ball's point, as <see cref="BallSprite"/>'s), in their own RGB colours. While the ball flies a custom id
    /// (<c>$050F &amp; $7F</c> from <see cref="SuperTable.FirstId"/>) whose super has art, the modern view draws the look its script wrote
    /// (<c>$74+12</c>) instead of the ball's metasprite; a look past the art's draws nothing (a vanishing ball). Without art the ball
    /// keeps the original's looks.
    /// </summary>
    public sealed class OwnBallArt
    {
        private readonly Dictionary<string, RgbPixel[][]> _looks = new Dictionary<string, RgbPixel[][]>(StringComparer.Ordinal);

        /// <summary>Gives super <paramref name="key"/> (<see cref="CustomSuper.Key"/>) its looks; null or empty removes them.</summary>
        public void Set(string key, IReadOnlyList<IReadOnlyList<RgbPixel>>? looks)
        {
            if (key is null) throw new ArgumentNullException(nameof(key));
            if (looks == null || looks.Count == 0) { _looks.Remove(key); return; }
            var copy = new RgbPixel[looks.Count][];
            for (int i = 0; i < copy.Length; i++)
            {
                copy[i] = new RgbPixel[looks[i]?.Count ?? 0];
                for (int k = 0; k < copy[i].Length; k++) copy[i][k] = looks[i]![k];
            }
            _looks[key] = copy;
        }

        public int Count => _looks.Count;

        public bool Has(string key) => _looks.ContainsKey(key);

        /// <summary>True when custom id <paramref name="id"/> of <paramref name="table"/> has art; <paramref name="pixels"/> then holds look
        /// <paramref name="look"/> (empty past the art's looks).</summary>
        public bool TryLook(SuperTable? table, int id, int look, out RgbPixel[] pixels)
        {
            pixels = Array.Empty<RgbPixel>();
            if (table == null || id < SuperTable.FirstId || !table.Find(id, out CustomSuper? super, out _) || super == null) return false;
            if (!_looks.TryGetValue(super.Key, out RgbPixel[][]? looks)) return false;
            if (look >= 0 && look < looks.Length) pixels = looks[look];
            return true;
        }
    }

    /// <summary>E27.i: where the ball art of a step lies: the ball's point (sprite space, as <see cref="SpritePart"/>: X from the
    /// camera $F0, Y the lifted line) and the look's pixels.</summary>
    public readonly struct BallArtDraw
    {
        public BallArtDraw(int x, int y, RgbPixel[] pixels) { X = x; Y = y; Pixels = pixels; }
        public int X { get; }
        public int Y { get; }
        public RgbPixel[] Pixels { get; }
    }
}
