using System.Security.Cryptography;

namespace Kunio.Nes.Oracle;

/// <summary>Read-only iNES / NES 2.0 image. Never written back to disk.</summary>
public sealed class NesRomImage
{
    /// <summary>SHA-256 of the supported Japanese release (see research/notes/ROM_ANALYSIS.md).</summary>
    public const string ExpectedSha256 = Kunio.Game.Content.ClassicRomImage.ExpectedSha256;

    private NesRomImage(byte[] prg, byte[] chr, int mapper, string sha256)
    {
        Prg = prg;
        Chr = chr;
        Mapper = mapper;
        Sha256 = sha256;
    }

    public byte[] Prg { get; }
    public byte[] Chr { get; }
    public int Mapper { get; }
    public string Sha256 { get; }

    /// <summary>File offset of PRG byte 0 (header size; no trainer in the supported ROM).</summary>
    public const int PrgFileOffset = 0x10;

    public static NesRomImage Load(string path) => Parse(File.ReadAllBytes(path));

    public static NesRomImage Parse(byte[] file)
    {
        if (file.Length < 16 || file[0] != 'N' || file[1] != 'E' || file[2] != 'S' || file[3] != 0x1A)
        {
            throw new InvalidDataException("Not an iNES image.");
        }

        if ((file[6] & 0x04) != 0)
        {
            throw new InvalidDataException("Trainer images are not supported.");
        }

        int prgSize = file[4] * 0x4000;
        int mapper = (file[6] >> 4) | (file[7] & 0xF0);
        if (file.Length < 16 + prgSize)
        {
            throw new InvalidDataException("Image shorter than declared PRG size.");
        }

        byte[] prg = new byte[prgSize];
        Array.Copy(file, 16, prg, 0, prgSize);
        int chrSize = Math.Min(file[5] * 0x2000, file.Length - 16 - prgSize);
        byte[] chr = new byte[chrSize];
        Array.Copy(file, 16 + prgSize, chr, 0, chrSize);
        string sha = Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
        return new NesRomImage(prg, chr, mapper, sha);
    }
}
