using System;

namespace Kunio.Game.Core
{
    /// <summary>07:E6F0 terrain lookup and its player/landing callers. ROM tiles are read, never embedded.</summary>
    public static class ClassicTerrain
    {
        public static void Sample(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, bank = ram[0x5F3];
            ram[0x1C] = (byte)(ram[0x314 + x] >> 3);
            ram[0x1D] = ram[0x327 + x];
            int y = ram[0x34D + x];
            ram[0x1F] = (byte)(ram[0x360 + x] != 0 || y >= 0xF0 ? 4 : 0);
            if (ram[0x360 + x] != 0) y = (y + 0x10) & 0xFF;
            else if (y >= 0xF0) y -= 0xF0;
            ram[0x1E] = (byte)(y >> 3);
            ram[0x20] = unchecked((byte)(ram[0x1D] + ram[0x1F]));
            ram[0x29] = ram[0x5F1];
            ram[0x21] = 0;
            int loop = ram[0x20];
            bool carry;
            do
            {
                carry = (ram[0x29] & 1) != 0;
                ram[0x29] >>= 1;
                loop = (loop - 1) & 0xFF;
            } while (loop < 0x80);
            if (carry) ram[0x21] = 0x10;
            int index = (((ram[0x20] << 1) & 0xFF) + ram[0x21]) & 0xFF;
            int pointer = Word(ram, 0x40);
            ram[0x2E] = Read(ram, rom, pointer + index, bank);
            ram[0x2F] = Read(ram, rom, pointer + ((index + 1) & 0xFF), bank);
            pointer = Word(ram, 0x2E);
            index = (ram[0x1E] << 1) & 0xFF;
            ram[0x2C] = Read(ram, rom, pointer + index, bank);
            ram[0x2D] = Read(ram, rom, pointer + ((index + 1) & 0xFF), bank);
            int tile = Read(ram, rom, Word(ram, 0x2C) + ram[0x1C], bank);
            bool baseSurface = tile < 0x40 || (tile >= 0x80 && tile < 0x95);
            bool plain = (tile >= 0x40 && tile < 0x6C) || (tile >= 0x95 && tile < 0xE8);
            int surface;
            if (plain) surface = 0;
            else if (baseSurface)
                surface = ram[0x5F4] == 4 ? 3 : (ram[0x5F4] & 1) == 0 ? 0 : (ram[0x5FB] & 0x0F) + 1;
            else surface = (ram[0x5F4] & 1) != 0 ? 0 : (ram[0x5FB] & 0x0F) + 1;
            ram[0x130 + x] = (byte)surface;
            ram[0x4E] = 6; // Original bankswitch helper's last RAM-shadow write after restoring the caller bank.
        }

        /// <summary>06:A021, including the 07:D7F3 footprint RAM updates.</summary>
        public static void UpdateSurface(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            ram[0x130 + objectIndex] = 0;
            if (ram[0x58] != 0) return;
            if (ram[0xD9 + objectIndex] != 0) Sample(ram, objectIndex, rom);
            if (ram[0x130 + objectIndex] != 0 && ram[0x486 + objectIndex] < 0x80)
                Footprint(ram, objectIndex);
        }

        public static void Footprint(Span<byte> ram, int objectIndex)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if (ram[0x5F0] >= 4 || ram[0xD9 + x] == 0 ||
                (ram[0x3F6 + x] | ram[0x3E8 + x] | ram[0x412 + x] | ram[0x404 + x]) == 0 ||
                ram[0x327 + x] >= 4 || ram[0x360 + x] >= 2) return;
            if (ram[0x360 + x] == 0 ? ram[0x34D + x] < 0x10 : ram[0x34D + x] >= 0x68) return;
            if (((x ^ ram[0x300]) & 1) == 0) return;
            ram[0x43] = (byte)x;
            int slot = ram[0x5F0];
            ClassicStepState? state = ClassicStepState.Current;
            if (state != null) state.FootprintPages[slot] = ram[0x327 + x];   // not RAM: the field page (E11.g)
            ram[0x1C] = (byte)(ram[0x314 + x] >> 3);
            ram[0x1E] = (byte)(ram[0x34D + x] & 0xF8);
            ram[0x1F] = ram[0x360 + x];
            if (ram[0x1F] == 0 && ram[0x1E] < 0xF0) ram[0x5E8 + slot] = 8;
            else
            {
                ram[0x5E8 + slot] = 0x0A;
                ram[0x1E] = unchecked((byte)(ram[0x1E] - 0xF0));
            }
            ram[0x1D] = ram[0x1E];
            for (int i = 0; i < 2; i++)
            {
                int value = ram[0x1D] << 1;
                ram[0x1D] = unchecked((byte)value);
                ram[0x5E8 + slot] = unchecked((byte)((ram[0x5E8 + slot] << 1) | (value >> 8)));
            }
            ram[0x5EC + slot] = unchecked((byte)(ram[0x1D] + ram[0x1C]));
            ram[0x5F0]++;
        }

        /// <summary>07:CD2F landing correction, including terrain resampling.</summary>
        public static void Land(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if (ram[0x399 + x] < 0x80) return;
            if (ram[0x130 + x] == 0) Sample(ram, x, rom);
            int surface = ram[0x130 + x];
            if (surface < 2)
            {
                if (surface == 0) ram[0x44A + x] = ram[0x43C + x] = ram[0x42E + x] = ram[0x420 + x] = 0;
                ram[0x399 + x] = ram[0x386 + x] = ram[0x373 + x] = 0;
                return;
            }
            int index = surface - 2;
            if (ram[0x386 + x] < Fixed(rom, 0xCDC7 + index)) ram[0x386 + x] = Fixed(rom, 0xCDC9 + index);
            if (surface != 2 || (ram[0x3F6 + x] | ram[0x3E8 + x] | ram[0x412 + x] | ram[0x404 + x]) == 0) return;
            Sample(ram, x, rom);
            if (ram[0x130 + x] == 2) return;
            ram[0x130 + x] = 2;
            ram[0x314 + x] = ram[0x513]; ram[0x327 + x] = ram[0x514];
            ram[0x34D + x] = ram[0x515]; ram[0x360 + x] = ram[0x516];
            int height = ram[0x386 + x] + 2;
            ram[0x386 + x] = unchecked((byte)height);
            ram[0x399 + x] = unchecked((byte)(ram[0x399 + x] + (height >> 8)));
        }

        /// <summary>
        /// A main-code read of a write-only PPU register returns the PPU open bus, the last value written to a PPU
        /// register (E4.12). The NMI's last PPU access is <c>STA $2000</c> of the <c>$4C</c> shadow (07:FC34 / FC9D;
        /// the wait kind writes <c>$4C &amp; $7F</c> at FBD1 and stores it in $4C), and main code writes $2000 only
        /// together with $4C; so the value is <c>$4C</c>. Evidence: the terrain sample 07:E77E after Start in the
        /// attract demo reads $2CB6 = $88 = $4C in Mesen (research/traces/demo, private). Not covered: a $2001 write
        /// ($4D) or the HUD split IRQ's writes between the NMI and the read, and the latch decay.
        /// </summary>
        private static byte PpuOpenBus(Span<byte> ram) => ram[0x4C];

        private static byte Fixed(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
        private static int Word(Span<byte> ram, int address) => ram[address] | ram[address + 1] << 8;
        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address, int bank)
        {
            address &= 0xFFFF;
            if (address < 0x2000) return ram[address & 0x7FF];
            if (address >= 0xC000) return Fixed(rom, address);
            if (address < 0x4000 && ((1 << (address & 7)) & 0x6B) != 0) return PpuOpenBus(ram);   // $2000/1/3/5/6: write-only
            if (address < 0x8000) throw new NotSupportedException($"Terrain pointer addresses unmodelled I/O/PRG RAM (${address:X4}).");
            return rom.ReadByte(ClassicRomAddress.Physical(((bank * 2) & 15) + ((address - 0x8000) >> 13), (ushort)address));
        }
    }
}
