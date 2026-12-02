using System;
using System.Security.Cryptography;

namespace Kunio.Game.Content.Packs
{
    /// <summary>
    /// E14.h.5: the music of the T358 hack (developer, 2026-12-02: "the music from T358"), read from the developer's own T358 ROM by the
    /// pack builder into the local pack as a sound image (kind <c>sound-image</c>, docs/CONTENT_PACKS.md §3.12); only where it lies is in
    /// the repository. T358 runs the original's bank-00 sound driver from PRG banks $10/$11 at $8000-$BFFF with its sound table at $BDAF,
    /// and copies bank $3D to $6000-$7FFF at boot (tune $56 lies there). Evidence: tasks/E14-new-ui/h-lineup-screen/5-music/NOTES.md.
    /// <para>File: the table address (2 bytes, little endian), then the 24 KiB the CPU sees at $6000-$BFFF.</para>
    /// </summary>
    public static class T358Music
    {
        public const ushort Table = 0xBDAF;
        public const int ImageSize = 0x6000, FileSize = 2 + ImageSize;
        private const int Header = 16, Bank = 0x2000;

        /// <summary>The T358 music list (02/8B, the table at $FFE0 of its fixed bank): the sound of each row, left column (Рандом, Ромхак1-5)
        /// then right column top to bottom; row 0 plays the locker room's tune.</summary>
        public static readonly byte[] List = { 0x02, 0x51, 0x52, 0x53, 0x54, 0x55, 0x04, 0x06, 0x03, 0x05, 0x0D, 0x01, 0x07, 0x56 };

        /// <summary>The sound image file of <paramref name="t358"/>. Throws <see cref="ArgumentException"/> for another file.</summary>
        public static byte[] PackFile(byte[] t358)
        {
            if (t358 is null) throw new ArgumentNullException(nameof(t358));
            string sha = Convert.ToHexString(SHA256.HashData(t358)).ToLowerInvariant();
            if (sha != T358Font.Sha256) throw new ArgumentException($"Not the T358 ROM the music offsets belong to (SHA-256 {sha}, expected {T358Font.Sha256}).", nameof(t358));
            var file = new byte[FileSize];
            file[0] = Table & 0xFF;
            file[1] = Table >> 8;
            t358.AsSpan(Header + 0x3D * Bank, Bank).CopyTo(file.AsSpan(2));                 // $6000-$7FFF
            t358.AsSpan(Header + 0x10 * Bank, 2 * Bank).CopyTo(file.AsSpan(2 + Bank));        // $8000-$BFFF
            return file;
        }

        /// <summary>Checks a sound image file; returns the table address.</summary>
        public static ushort Parse(byte[] bytes, string packId, string path)
        {
            if (bytes is null) throw new ArgumentNullException(nameof(bytes));
            if (bytes.Length != FileSize) throw new PackValidationException(PackError.InvalidValue, packId, path, $"a sound image is {FileSize} bytes");
            ushort table = (ushort)(bytes[0] | bytes[1] << 8);
            if (table < 0x6000 || table > 0xBF00) throw new PackValidationException(PackError.InvalidValue, packId, path, "the sound table must lie in $6000-$BF00");
            return table;
        }
    }
}
