using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Location of a PRG byte as the original code sees it: a physical 8 KiB
    /// MMC3 bank plus a CPU address inside the window that bank is mapped to.
    /// </summary>
    public readonly struct ClassicRomAddress : IEquatable<ClassicRomAddress>
    {
        public const int BankSize = 0x2000;
        public const int PhysicalBankCount = 16;

        private ClassicRomAddress(int physicalBank, ushort cpuAddress)
        {
            PhysicalBank = physicalBank;
            CpuAddress = cpuAddress;
        }

        public int PhysicalBank { get; }

        public ushort CpuAddress { get; }

        /// <summary>Offset inside PRG (whole-file offset minus the 16-byte header).</summary>
        public int PrgOffset => (PhysicalBank * BankSize) + (CpuAddress & (BankSize - 1));

        /// <summary>
        /// Physical 8 KiB bank and CPU address, for example bank 12 / $9B7B.
        /// </summary>
        public static ClassicRomAddress Physical(int physicalBank, ushort cpuAddress)
        {
            if ((uint)physicalBank >= PhysicalBankCount)
                throw new ArgumentOutOfRangeException(nameof(physicalBank));
            if (cpuAddress < 0x8000)
                throw new ArgumentOutOfRangeException(nameof(cpuAddress), "PRG is mapped at $8000-$FFFF.");
            return new ClassicRomAddress(physicalBank, cpuAddress);
        }

        /// <summary>
        /// Address in the notation of the annotated listing, <c>BB:CCCC</c>:
        /// 16 KiB source banks 00..06 at $8000-$BFFF and the fixed source bank
        /// (printed as 07 or FF) at $C000-$FFFF. Example: <c>Source(6, 0x9B7B)</c>.
        /// </summary>
        public static ClassicRomAddress Source(int sourceBank, ushort cpuAddress)
        {
            if (sourceBank == 0xFF) sourceBank = 7;
            if ((uint)sourceBank > 7)
                throw new ArgumentOutOfRangeException(nameof(sourceBank));

            if (sourceBank == 7)
            {
                if (cpuAddress < 0xC000)
                    throw new ArgumentOutOfRangeException(nameof(cpuAddress), "Fixed source bank is mapped at $C000-$FFFF.");
                return new ClassicRomAddress(14 + ((cpuAddress - 0xC000) >> 13), cpuAddress);
            }

            if (cpuAddress < 0x8000 || cpuAddress >= 0xC000)
                throw new ArgumentOutOfRangeException(nameof(cpuAddress), "Switchable source banks are mapped at $8000-$BFFF.");
            return new ClassicRomAddress((sourceBank * 2) + ((cpuAddress - 0x8000) >> 13), cpuAddress);
        }

        /// <summary>
        /// Address <paramref name="delta"/> bytes away inside the same 8 KiB window.
        /// Throws when the result would fall into another window, because the
        /// bank mapped there is not known from this address alone.
        /// </summary>
        public ClassicRomAddress Offset(int delta)
        {
            int windowStart = CpuAddress & ~(BankSize - 1);
            int target = CpuAddress + delta;
            if (target < windowStart || target >= windowStart + BankSize)
                throw new ArgumentOutOfRangeException(nameof(delta), "Address leaves the mapped 8 KiB window.");
            return new ClassicRomAddress(PhysicalBank, (ushort)target);
        }

        public bool Equals(ClassicRomAddress other) =>
            PhysicalBank == other.PhysicalBank && CpuAddress == other.CpuAddress;

        public override bool Equals(object? obj) => obj is ClassicRomAddress other && Equals(other);

        public override int GetHashCode() => (PhysicalBank << 16) | CpuAddress;

        public override string ToString() => $"bank {PhysicalBank} ${CpuAddress:X4} (PRG 0x{PrgOffset:X5})";
    }

    /// <summary>
    /// Read-only view of the original 128 KiB PRG ROM supplied by the player.
    /// Game.Core never embeds ROM data: tables are read through this view at
    /// run time. Loading, header checks and SHA-256 verification live in
    /// Game.Content (<c>ClassicRomImage</c>).
    /// </summary>
    public sealed class ClassicPrgRom
    {
        public const int Size = ClassicRomAddress.PhysicalBankCount * ClassicRomAddress.BankSize;

        /// <summary>CHR ROM size (128 KiB, 1 KiB MMC3 banks $00..$7F).</summary>
        public const int ChrSize = 0x20000;

        private readonly ReadOnlyMemory<byte> _prg;
        private readonly ReadOnlyMemory<byte> _chr;

        public ClassicPrgRom(ReadOnlyMemory<byte> prg) : this(prg, ReadOnlyMemory<byte>.Empty) { }

        /// <summary>
        /// PRG plus the optional CHR ROM. CHR is needed only by code that reads pattern memory
        /// through the PPU (the screen loader 07:E8E6 reads compressed name tables from CHR).
        /// </summary>
        public ClassicPrgRom(ReadOnlyMemory<byte> prg, ReadOnlyMemory<byte> chr)
        {
            if (prg.Length != Size)
                throw new ArgumentException($"Classic PRG ROM must contain {Size} bytes.", nameof(prg));
            if (chr.Length != 0 && chr.Length != ChrSize)
                throw new ArgumentException($"Classic CHR ROM must contain {ChrSize} bytes.", nameof(chr));
            _prg = prg;
            _chr = chr;
        }

        public bool HasChr => _chr.Length != 0;

        /// <summary>The whole CHR ROM (empty when constructed without it), e.g. for the software PPU.</summary>
        public ReadOnlyMemory<byte> Chr => _chr;

        /// <summary>Byte <paramref name="offset"/> of 1 KiB CHR bank <paramref name="bank"/> (bank &amp; $7F as MMC3 wraps).</summary>
        public byte ReadChr(int bank, int offset)
        {
            if (!HasChr) throw new InvalidOperationException("This path reads CHR ROM; construct ClassicPrgRom with the CHR data.");
            return _chr.Span[((bank & 0x7F) << 10) | (offset & 0x3FF)];
        }

        public ReadOnlySpan<byte> Bytes => _prg.Span;

        public byte ReadByte(ClassicRomAddress address) => _prg.Span[address.PrgOffset];

        /// <summary>Little-endian 16-bit word, as read by LDA table,Y / LDA table+1,Y pairs.</summary>
        public ushort ReadWord(ClassicRomAddress address) =>
            (ushort)(ReadByte(address) | (ReadByte(address.Offset(1)) << 8));

        public ReadOnlySpan<byte> Slice(ClassicRomAddress start, int length)
        {
            if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
            if (length > 0) start.Offset(length - 1); // validates the window
            return _prg.Span.Slice(start.PrgOffset, length);
        }
    }
}
