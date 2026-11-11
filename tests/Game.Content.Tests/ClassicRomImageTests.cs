using System.Security.Cryptography;
using Kunio.Game.Content;
using Kunio.Game.Core;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Content.Tests;

public class ClassicRomImageTests
{
    /// <summary>Synthetic image with the supported layout; PRG byte = low byte of (offset * 7 + offset / 256).</summary>
    private static byte[] SyntheticImage()
    {
        byte[] file = new byte[ClassicRomImage.FileSize];
        file[0] = (byte)'N'; file[1] = (byte)'E'; file[2] = (byte)'S'; file[3] = 0x1A;
        file[4] = 8;      // 8 x 16 KiB PRG
        file[5] = 16;     // 16 x 8 KiB CHR
        file[6] = 0x40;   // mapper low nibble 4
        file[7] = 0x08;   // NES 2.0 marker, mapper high nibble 0
        for (int i = 0; i < ClassicPrgRom.Size; i++)
        {
            file[ClassicRomImage.HeaderSize + i] = (byte)((i * 7) + (i >> 8));
        }

        return file;
    }

    private static string Sha(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    [Fact]
    public void AcceptsSupportedLayoutWithMatchingChecksum()
    {
        byte[] file = SyntheticImage();
        ClassicRomImage image = ClassicRomImage.Parse(file, Sha(file));
        Assert.Equal(Sha(file), image.Sha256);
        Assert.Equal(file.AsSpan(16, ClassicPrgRom.Size).ToArray(), image.Prg.Bytes.ToArray());
    }

    [Fact]
    public void RejectsOtherChecksumsWithReadableReason()
    {
        var ex = Assert.Throws<ClassicRomException>(() => ClassicRomImage.Parse(SyntheticImage()));
        Assert.Equal(ClassicRomError.WrongChecksum, ex.Error);
        Assert.Contains(ClassicRomImage.ExpectedSha256, ex.Message);
    }

    [Theory]
    [InlineData(0, (byte)'X', ClassicRomError.NotINes)]
    [InlineData(6, 0x44, ClassicRomError.UnsupportedLayout)] // trainer bit
    [InlineData(6, 0x00, ClassicRomError.WrongMapper)]       // mapper 0
    [InlineData(4, 4, ClassicRomError.WrongSize)]            // 64 KiB PRG
    [InlineData(5, 8, ClassicRomError.WrongSize)]            // 64 KiB CHR
    public void RejectsUnsupportedHeaders(int index, byte value, ClassicRomError expected)
    {
        byte[] file = SyntheticImage();
        file[index] = value;
        var ex = Assert.Throws<ClassicRomException>(() => ClassicRomImage.Parse(file, Sha(file)));
        Assert.Equal(expected, ex.Error);
    }

    [Fact]
    public void RejectsTruncatedFile()
    {
        byte[] file = SyntheticImage()[..^1];
        var ex = Assert.Throws<ClassicRomException>(() => ClassicRomImage.Parse(file, Sha(file)));
        Assert.Equal(ClassicRomError.WrongSize, ex.Error);
    }

    [Fact]
    public void ParseDoesNotModifyInput()
    {
        byte[] file = SyntheticImage();
        byte[] copy = (byte[])file.Clone();
        ClassicRomImage.Parse(file, Sha(file));
        Assert.Equal(copy, file);
    }
}

public class ClassicRomAddressTests
{
    [Theory]
    [InlineData(6, 0x9B7B, 12, 0x19B7B)] // sub_9B60 table, source 06:9B7B, file 0x19B8B
    [InlineData(6, 0xA000, 13, 0x1A000)]
    [InlineData(4, 0xB737, 9, 0x13737)]  // tbl_B737, file 0x013747
    [InlineData(0, 0x8000, 0, 0x00000)]
    [InlineData(7, 0xC000, 14, 0x1C000)]
    [InlineData(0xFF, 0xFFFA, 15, 0x1FFFA)]
    public void SourceNotationMapsToPhysicalBank(int sourceBank, int cpu, int physicalBank, int prgOffset)
    {
        ClassicRomAddress a = ClassicRomAddress.Source(sourceBank, (ushort)cpu);
        Assert.Equal(physicalBank, a.PhysicalBank);
        Assert.Equal(prgOffset, a.PrgOffset);
        Assert.Equal(a, ClassicRomAddress.Physical(physicalBank, (ushort)cpu));
    }

    [Theory]
    [InlineData(6, 0xC000)]
    [InlineData(7, 0xBFFF)]
    [InlineData(8, 0x8000)]
    [InlineData(0, 0x7FFF)]
    public void RejectsAddressesOutsideTheSourceBankWindow(int sourceBank, int cpu)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ClassicRomAddress.Source(sourceBank, (ushort)cpu));
    }

    [Fact]
    public void OffsetStaysInsideOneWindow()
    {
        ClassicRomAddress a = ClassicRomAddress.Physical(12, 0x9FFE);
        Assert.Equal(0x9FFF, a.Offset(1).CpuAddress);
        Assert.Throws<ArgumentOutOfRangeException>(() => a.Offset(2));
    }

    [Fact]
    public void ReadWordIsLittleEndian()
    {
        byte[] prg = new byte[ClassicPrgRom.Size];
        prg[0x19B7B] = 0x34;
        prg[0x19B7C] = 0x12;
        var rom = new ClassicPrgRom(prg);
        Assert.Equal(0x1234, rom.ReadWord(ClassicRomAddress.Source(6, 0x9B7B)));
        Assert.Equal(new byte[] { 0x34, 0x12 }, rom.Slice(ClassicRomAddress.Source(6, 0x9B7B), 2).ToArray());
    }
}

/// <summary>Checks against the private local ROM; skipped when it is absent.</summary>
public class ClassicRomImageLocalTests
{
    [SkippableFact]
    public void LoadedPrgMatchesOracleCpuReadsForEveryBank()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        ClassicRomImage image = ClassicRomImage.Load(LocalAssets.RomPath);
        Assert.Equal(ClassicRomImage.ExpectedSha256, image.Sha256);

        var bus = new NesBus(LocalAssets.Rom!);
        for (int bank = 0; bank < 14; bank++)
        {
            // Map the bank into $8000 (R6, mode 0) and $A000 (R7) and compare CPU reads.
            bus.Mapper.SetState(bankSelect: 0, r6: bank, r7: bank);
            for (int cpu = 0x8000; cpu < 0xC000; cpu += 0x41)
            {
                var a = ClassicRomAddress.Physical(bank, (ushort)cpu);
                Assert.Equal(bus.Read((ushort)cpu), image.Prg.ReadByte(a));
            }
        }

        for (int cpu = 0xC000; cpu <= 0xFFFF; cpu += 0x3F)
        {
            Assert.Equal(bus.Read((ushort)cpu), image.Prg.ReadByte(ClassicRomAddress.Source(7, (ushort)cpu)));
        }

        Assert.False(bus.UnknownRead);
    }

    [SkippableFact]
    public void ListingTableAddressesResolveToSameBytesAsOracle()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        ClassicRomImage image = ClassicRomImage.Load(LocalAssets.RomPath);
        var bus = new NesBus(LocalAssets.Rom!);

        // tbl_9B7B (06:9B7B): source bank 06 -> physical 12/13.
        bus.Mapper.SetState(bankSelect: 0, r6: 12, r7: 13);
        for (int i = 0; i < 24; i++)
        {
            ushort cpu = (ushort)(0x9B7B + i);
            Assert.Equal(bus.Read(cpu), image.Prg.ReadByte(ClassicRomAddress.Source(6, cpu)));
        }

        // tbl_B737 (04:B737): source bank 04 -> physical 8/9, $A000 window = R7.
        bus.Mapper.SetState(bankSelect: 0, r6: 8, r7: 9);
        for (int i = 0; i < 14; i += 2)
        {
            ushort cpu = (ushort)(0xB737 + i);
            ushort expected = (ushort)(bus.Read(cpu) | (bus.Read((ushort)(cpu + 1)) << 8));
            Assert.Equal(expected, image.Prg.ReadWord(ClassicRomAddress.Source(4, cpu)));
        }
    }
}
