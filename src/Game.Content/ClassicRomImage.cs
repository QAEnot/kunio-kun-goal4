using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Kunio.Game.Core;

namespace Kunio.Game.Content
{
    /// <summary>Reason a supplied ROM image cannot be used.</summary>
    public enum ClassicRomError
    {
        None,
        NotINes,
        UnsupportedLayout,
        WrongMapper,
        WrongSize,
        WrongChecksum,
    }

    /// <summary>Raised when the player's ROM is not the supported release.</summary>
    public sealed class ClassicRomException : Exception
    {
        public ClassicRomException(ClassicRomError error, string message)
            : base(message) => Error = error;

        public ClassicRomError Error { get; }
    }

    /// <summary>
    /// The player's own copy of the original Japanese ROM, loaded at run time.
    /// The game ships without any ROM data; mechanic tables are read from this
    /// image. The file is only read, never modified or copied elsewhere.
    /// Supported image: iNES/NES 2.0, mapper 4, 128 KiB PRG + 128 KiB CHR,
    /// SHA-256 <see cref="ExpectedSha256"/> (research/notes/ROM_ANALYSIS.md).
    /// </summary>
    public sealed class ClassicRomImage
    {
        public const string ExpectedSha256 =
            "39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661";

        public const int HeaderSize = 16;
        public const int ChrSize = 0x20000;
        public const int FileSize = HeaderSize + ClassicPrgRom.Size + ChrSize;

        private ClassicRomImage(ClassicPrgRom prg, string sha256)
        {
            Prg = prg;
            Sha256 = sha256;
        }

        public ClassicPrgRom Prg { get; }

        /// <summary>Lower-case hex SHA-256 of the whole file.</summary>
        public string Sha256 { get; }

        public static ClassicRomImage Load(string path) => Parse(File.ReadAllBytes(path));

        public static ClassicRomImage Parse(byte[] file) => Parse(file, ExpectedSha256);

        /// <summary>
        /// Validates layout before the checksum so that error messages say what
        /// is wrong. <paramref name="expectedSha256"/> exists for synthetic tests;
        /// game code uses the overload with the supported checksum.
        /// </summary>
        public static ClassicRomImage Parse(byte[] file, string expectedSha256)
        {
            if (file is null) throw new ArgumentNullException(nameof(file));

            if (file.Length < HeaderSize || file[0] != (byte)'N' || file[1] != (byte)'E' ||
                file[2] != (byte)'S' || file[3] != 0x1A)
            {
                throw new ClassicRomException(ClassicRomError.NotINes, "The file is not an iNES/NES 2.0 ROM image.");
            }

            if ((file[6] & 0x04) != 0)
            {
                throw new ClassicRomException(ClassicRomError.UnsupportedLayout, "ROM images with a trainer are not supported.");
            }

            int mapper = (file[6] >> 4) | (file[7] & 0xF0);
            if (mapper != 4)
            {
                throw new ClassicRomException(ClassicRomError.WrongMapper, $"Expected mapper 4 (MMC3), found mapper {mapper}.");
            }

            int prgSize = file[4] * 0x4000;
            int chrSize = file[5] * 0x2000;
            if (prgSize != ClassicPrgRom.Size || chrSize != ChrSize || file.Length != FileSize)
            {
                throw new ClassicRomException(
                    ClassicRomError.WrongSize,
                    $"Expected 128 KiB PRG, 128 KiB CHR and {FileSize} bytes; found {prgSize} PRG, {chrSize} CHR, {file.Length} bytes.");
            }

            string sha = Sha256Hex(file);
            if (!string.Equals(sha, expectedSha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new ClassicRomException(
                    ClassicRomError.WrongChecksum,
                    $"Unsupported ROM version: SHA-256 {sha}, expected {expectedSha256}.");
            }

            byte[] prg = new byte[ClassicPrgRom.Size];
            Buffer.BlockCopy(file, HeaderSize, prg, 0, prg.Length);
            byte[] chr = new byte[ChrSize];
            Buffer.BlockCopy(file, HeaderSize + prg.Length, chr, 0, chr.Length);
            return new ClassicRomImage(new ClassicPrgRom(prg, chr), sha);
        }

        private static string Sha256Hex(byte[] data)
        {
            using SHA256 sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(data);
            var sb = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}
