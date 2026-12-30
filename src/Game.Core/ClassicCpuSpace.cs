using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// CPU-space reads for match code running with source bank 06 at $8000-$BFFF
    /// and the fixed bank at $C000-$FFFF (MMC3 R6=12, R7=13). Pointers that reach
    /// I/O or PRG RAM are rejected rather than modelled.
    /// </summary>
    internal static class ClassicCpuSpace
    {
        /// <summary>Lowest page-1 address treated as stack (see <see cref="Read(Span{byte}, ClassicPrgRom, int, int)"/>).</summary>
        internal const int StackFloor = 0x1C0;

        public static byte Read(Span<byte> ram, ClassicPrgRom rom, int address) => Read(ram, rom, address, 6);

        /// <summary>Read with <paramref name="sourceBank"/> mapped at $8000-$BFFF (e.g. 4 inside a C344 far call).</summary>
        public static byte Read(Span<byte> ram, ClassicPrgRom rom, int address, int sourceBank)
        {
            var cpu = ClassicImage.From(ram);
            address &= 0xFFFF;
            // Only the top of page 1 is stack: across every recorded trace SP never went below $C9
            // (deepest push $01CA). $0100-$01BF holds data ($0100-$0123 written by 07:D891, the surface
            // array $0130-$013C), so reads there are plain RAM reads.
            if ((address & 0x7FF) >= StackFloor && (address & 0x7FF) < 0x200 && address < 0x2000)
                throw new NotSupportedException($"Pointer read ${address:X4} reached the CPU stack page, whose contents are not modelled.");
            if (address < 0x2000) return cpu.Mirrored(address);
            if (address < 0x8000) throw new NotSupportedException($"Pointer read ${address:X4} reached unmodelled I/O or PRG RAM.");
            return rom.ReadByte(ClassicRomAddress.Source(address >= 0xC000 ? 7 : sourceBank, (ushort)address));
        }

        /// <summary>
        /// RAM effects of the 07:C344 far-call wrapper around a call into another bank:
        /// $F6 keeps the target low byte (C366 reloads A instead of restoring it), $F7 is restored,
        /// and the bank-switch helper leaves its register shadow $4E = 6.
        /// </summary>
        public static void FarCallEffects(Span<byte> ram, ClassicPrgRom rom, int id)
        {
            var cpu = ClassicImage.From(ram);
            cpu.FarBank = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xC371 + id * 2)));
            cpu.BankSelect = 6;
        }

        public static byte Bank06(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(6, (ushort)address));

        /// <summary>6502 SBC on 8-bit values; returns the result and updates carry (set = no borrow).</summary>
        public static int Sbc(int a, int b, ref bool carry)
        {
            int r = (a & 0xFF) - (b & 0xFF) - (carry ? 0 : 1);
            carry = r >= 0;
            return r & 0xFF;
        }

        /// <summary>6502 ADC on 8-bit values; returns the result and updates carry.</summary>
        public static int Adc(int a, int b, ref bool carry)
        {
            int r = (a & 0xFF) + (b & 0xFF) + (carry ? 1 : 0);
            carry = r > 0xFF;
            return r & 0xFF;
        }
    }
}
