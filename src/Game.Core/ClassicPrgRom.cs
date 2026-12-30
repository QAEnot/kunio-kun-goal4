using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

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
        // Most table lookups use a constant source bank. Inlining lets the
        // JIT fold the bank selection while retaining the window checks.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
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

        /// <summary>Observer kind: one PRG byte (argument = PRG offset).</summary>
        internal const int ReadPrg = 0;
        /// <summary>Observer kind: one CHR byte (argument = CHR offset).</summary>
        internal const int ReadChrByte = 1;
        /// <summary>Observer kind: the whole PRG span was handed out (<see cref="Bytes"/>); argument 0.</summary>
        internal const int ReadWholePrg = 2;
        /// <summary>Observer kind: the whole CHR span was handed out (<see cref="Chr"/>); argument 0.</summary>
        internal const int ReadWholeChr = 3;

        /// <summary>
        /// Research hook (E8.a, ROM read inventory): called with (kind, offset) on every read path, kinds
        /// <see cref="ReadPrg"/>, <see cref="ReadChrByte"/>, <see cref="ReadWholePrg"/>, <see cref="ReadWholeChr"/>.
        /// Null in the game; reads do not depend on it. Process-wide: an observer sees every thread.
        /// </summary>
        internal static Action<int, int>? ReadObserver;

        private readonly ReadOnlyMemory<byte> _prg;
        private readonly ReadOnlyMemory<byte> _chr;

        // Sparse mode (E8.b, FromRanges): one bit per byte that the content pack holds; null for a full ROM.
        private readonly ulong[]? _prgPresent;
        private readonly ulong[]? _chrPresent;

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

        private ClassicPrgRom(byte[] prg, byte[] chr, ulong[] prgPresent, ulong[] chrPresent, bool hasChr)
        {
            _prg = prg;
            _chr = hasChr ? chr : ReadOnlyMemory<byte>.Empty;
            _prgPresent = prgPresent;
            _chrPresent = chrPresent;
        }

        /// <summary>Range kind for <see cref="FromRanges"/>: PRG ROM (offset = iNES file offset minus 16).</summary>
        public const int RangePrg = 0;

        /// <summary>Range kind for <see cref="FromRanges"/>: CHR ROM.</summary>
        public const int RangeChr = 1;

        /// <summary>
        /// A sparse ROM that holds only the given byte ranges (the classic content pack, epic E8): kind
        /// <see cref="RangePrg"/> or <see cref="RangeChr"/>, start offset, bytes. Reading any other byte throws
        /// <see cref="ClassicDataMissingException"/>; the whole-span accessors <see cref="Bytes"/> and <see cref="Chr"/>
        /// are full-ROM only (no game code uses them, E8.a). Overlapping ranges must agree byte for byte.
        /// </summary>
        public static ClassicPrgRom FromRanges(IEnumerable<(int Kind, int Start, byte[] Bytes)> ranges)
        {
            if (ranges is null) throw new ArgumentNullException(nameof(ranges));
            var prg = new byte[Size];
            var chr = new byte[ChrSize];
            var prgPresent = new ulong[Size / 64];
            var chrPresent = new ulong[ChrSize / 64];
            bool hasChr = false;
            foreach ((int kind, int start, byte[] bytes) in ranges)
            {
                if (bytes is null) throw new ArgumentException("A range has no bytes.", nameof(ranges));
                byte[] target;
                ulong[] present;
                if (kind == RangePrg) { target = prg; present = prgPresent; }
                else if (kind == RangeChr) { target = chr; present = chrPresent; hasChr |= bytes.Length > 0; }
                else throw new ArgumentException($"Unknown range kind {kind}.", nameof(ranges));
                if (start < 0 || bytes.Length > target.Length - start)
                    throw new ArgumentException($"Range 0x{start:X5}+{bytes.Length} lies outside the {(kind == RangePrg ? "PRG" : "CHR")} ROM.", nameof(ranges));
                for (int i = 0; i < bytes.Length; i++)
                {
                    int o = start + i;
                    ulong bit = 1UL << (o & 63);
                    if ((present[o >> 6] & bit) != 0 && target[o] != bytes[i])
                        throw new ArgumentException($"Ranges disagree at {(kind == RangePrg ? "PRG" : "CHR")} 0x{o:X5}.", nameof(ranges));
                    target[o] = bytes[i];
                    present[o >> 6] |= bit;
                }
            }
            return new ClassicPrgRom(prg, chr, prgPresent, chrPresent, hasChr);
        }

        /// <summary>E8.g: the PRG byte at <paramref name="offset"/> is present (always on a full ROM).</summary>
        public bool HasPrg(int offset) => _prgPresent == null || (_prgPresent[offset >> 6] & (1UL << (offset & 63))) != 0;

        /// <summary>E8.g: the CHR byte at <paramref name="index"/> is present (always on a full ROM with CHR).</summary>
        public bool HasChrByte(int index) => _chrPresent == null ? HasChr : (_chrPresent[index >> 6] & (1UL << (index & 63))) != 0;

        /// <summary>True when built by <see cref="FromRanges"/> (only some bytes present).</summary>
        public bool IsSparse => _prgPresent != null;

        public bool HasChr => _chr.Length != 0;

        /// <summary>The whole CHR ROM (empty when constructed without it), e.g. for the software PPU.</summary>
        public ReadOnlyMemory<byte> Chr
        {
            get
            {
                ReadObserver?.Invoke(ReadWholeChr, 0);
                if (_chrPresent != null) throw new NotSupportedException("The whole CHR ROM is not available from a sparse ROM (content pack); read through ReadChr.");
                return _chr;
            }
        }

        /// <summary>Byte <paramref name="offset"/> of 1 KiB CHR bank <paramref name="bank"/> (bank &amp; $7F as MMC3 wraps).</summary>
        public byte ReadChr(int bank, int offset)
        {
            if (!HasChr) throw new InvalidOperationException("This path reads CHR ROM; construct ClassicPrgRom with the CHR data.");
            int index = ((bank & 0x7F) << 10) | (offset & 0x3FF);
            ReadObserver?.Invoke(ReadChrByte, index);
            if (_chrPresent != null && (_chrPresent[index >> 6] & (1UL << (index & 63))) == 0)
                throw new ClassicDataMissingException("chr", index);
            return _chr.Span[index];
        }

        public ReadOnlySpan<byte> Bytes
        {
            get
            {
                ReadObserver?.Invoke(ReadWholePrg, 0);
                if (_prgPresent != null) throw new NotSupportedException("The whole PRG ROM is not available from a sparse ROM (content pack); read through ReadByte/Slice.");
                return _prg.Span;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public byte ReadByte(ClassicRomAddress address)
        {
            int offset = address.PrgOffset;
            ReadObserver?.Invoke(ReadPrg, offset);
            if (_prgPresent != null && (_prgPresent[offset >> 6] & (1UL << (offset & 63))) == 0)
                throw new ClassicDataMissingException("prg", offset);
            return _prg.Span[offset];
        }

        /// <summary>Little-endian 16-bit word, as read by LDA table,Y / LDA table+1,Y pairs.</summary>
        public ushort ReadWord(ClassicRomAddress address) =>
            (ushort)(ReadByte(address) | (ReadByte(address.Offset(1)) << 8));

        public ReadOnlySpan<byte> Slice(ClassicRomAddress start, int length)
        {
            if (length < 0) throw new ArgumentOutOfRangeException(nameof(length));
            if (length > 0) start.Offset(length - 1); // validates the window
            Action<int, int>? observer = ReadObserver;
            if (observer != null)
                for (int i = 0; i < length; i++) observer(ReadPrg, start.PrgOffset + i);
            if (_prgPresent != null)
                for (int o = start.PrgOffset; o < start.PrgOffset + length; o++)
                    if ((_prgPresent[o >> 6] & (1UL << (o & 63))) == 0) throw new ClassicDataMissingException("prg", o);
            return _prg.Span.Slice(start.PrgOffset, length);
        }
    }
}
