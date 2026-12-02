using System;
using System.Security.Cryptography;
using Kunio.Game.Core.Sprites;

namespace Kunio.Game.Content.Packs
{
    /// <summary>
    /// E16.c: the players' graphics of the T358 hack (developer, 2026-12-02: players drawn as in T358), read from the developer's own T358
    /// ROM by the pack builder into the local pack as a sprite image (kind <c>sprite-image</c>, docs/CONTENT_PACKS.md §3.13). The format
    /// and the reading are <see cref="T358SpriteImage"/>; research/notes/T358-SPRITES.md has the evidence.
    /// </summary>
    public static class T358Sprites
    {
        public const string Path = "graphics/t358-sprites.bin";
        private const int Header = 16, Prg = 0x200000;

        /// <summary>The sprite image file of <paramref name="t358"/>. Throws <see cref="ArgumentException"/> for another file.</summary>
        public static byte[] PackFile(byte[] t358)
        {
            if (t358 is null) throw new ArgumentNullException(nameof(t358));
            string sha = Convert.ToHexString(SHA256.HashData(t358)).ToLowerInvariant();
            if (sha != T358Font.Sha256) throw new ArgumentException($"Not the T358 ROM the sprite offsets belong to (SHA-256 {sha}, expected {T358Font.Sha256}).", nameof(t358));
            return T358SpriteImage.Build(t358.AsSpan(Header, Prg).ToArray(), t358.AsSpan(Header + Prg).ToArray());
        }

        /// <summary>Checks a sprite image file.</summary>
        public static T358SpriteImage Parse(byte[] bytes, string packId, string path)
        {
            if (bytes is null) throw new ArgumentNullException(nameof(bytes));
            try { return T358SpriteImage.Parse(bytes); }
            catch (FormatException e) { throw new PackValidationException(PackError.InvalidValue, packId, path, e.Message); }
        }
    }
}
