using System;

namespace Kunio.Game.Core
{
    /// <summary>07:E6F0 terrain lookup and its player/landing callers. ROM tiles are read, never embedded.</summary>
    public static class ClassicTerrain
    {
        public static void Sample(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            ClassicActionTransition.Validate(ram, objectIndex);
            var item = cpu.Slot(objectIndex);
            int bank = cpu.FieldBank;
            scratch[0x1C] = (byte)(item.XLow >> 3);
            scratch[0x1D] = item.XHigh;
            int y = item.YLow;
            bool highPage = item.YHigh != 0;
            scratch[0x1F] = (byte)(highPage || y >= 0xF0 ? 4 : 0);
            if (highPage) y = (y + 0x10) & 0xFF;
            else if (y >= 0xF0) y -= 0xF0;
            scratch[0x1E] = (byte)(y >> 3);
            scratch[0x20] = unchecked((byte)(scratch[0x1D] + scratch[0x1F]));
            scratch[0x29] = cpu.Puddles;
            scratch[0x21] = 0;
            int loop = scratch[0x20];
            bool carry;
            do
            {
                carry = (scratch[0x29] & 1) != 0;
                scratch[0x29] >>= 1;
                loop = (loop - 1) & 0xFF;
            } while (loop < 0x80);
            if (carry) scratch[0x21] = 0x10;
            int index = (((scratch[0x20] << 1) & 0xFF) + scratch[0x21]) & 0xFF;
            int pointer = scratch.Read16(0x40);
            scratch[0x2E] = Read(ram, rom, pointer + index, bank);
            scratch[0x2F] = Read(ram, rom, pointer + ((index + 1) & 0xFF), bank);
            pointer = scratch.Read16(0x2E);
            index = (scratch[0x1E] << 1) & 0xFF;
            scratch[0x2C] = Read(ram, rom, pointer + index, bank);
            scratch[0x2D] = Read(ram, rom, pointer + ((index + 1) & 0xFF), bank);
            int tile = Read(ram, rom, scratch.Read16(0x2C) + scratch[0x1C], bank);
            bool baseSurface = tile < 0x40 || (tile >= 0x80 && tile < 0x95);
            bool plain = (tile >= 0x40 && tile < 0x6C) || (tile >= 0x95 && tile < 0xE8);
            int surface;
            if (plain) surface = 0;
            else if (baseSurface)
                surface = cpu.FieldColor == 4 ? 3 : (cpu.FieldColor & 1) == 0 ? 0 : (cpu.Surface & 0x0F) + 1;
            else surface = (cpu.FieldColor & 1) != 0 ? 0 : (cpu.Surface & 0x0F) + 1;
            item.Surface = (byte)surface;
            cpu.BankSelect = 6; // Original bankswitch helper's last RAM-shadow write after restoring the caller bank.
        }

        /// <summary>06:A021, including the 07:D7F3 footprint RAM updates.</summary>
        public static void UpdateSurface(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            var item = cpu.Slot(objectIndex);
            item.Surface = 0;
            if (cpu.Screen != 0) return;
            if (item.Visibility != 0) Sample(ram, objectIndex, rom);
            if (item.Surface != 0 && item.StateFlags < 0x80)
                Footprint(ram, objectIndex);
        }

        public static void Footprint(Span<byte> ram, int objectIndex)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            ClassicActionTransition.Validate(ram, objectIndex);
            var item = cpu.Slot(objectIndex);
            if (cpu.FootprintCount >= 4 || item.Visibility == 0 ||
                (item.VelocityXHigh | item.VelocityXLow | item.VelocityYHigh | item.VelocityYLow) == 0 ||
                item.XHigh >= 4 || item.YHigh >= 2) return;
            if (item.YHigh == 0 ? item.YLow < 0x10 : item.YLow >= 0x68) return;
            if (((objectIndex ^ cpu.Frame) & 1) == 0) return;
            scratch[0x43] = (byte)objectIndex;
            int slot = cpu.FootprintCount;
            ClassicStepState? state = ClassicStepState.Current;
            if (state != null) state.FootprintPages[slot] = item.XHigh;   // not RAM: the field page (E11.g)
            scratch[0x1C] = (byte)(item.XLow >> 3);
            scratch[0x1E] = (byte)(item.YLow & 0xF8);
            scratch[0x1F] = item.YHigh;
            if (scratch[0x1F] == 0 && scratch[0x1E] < 0xF0) cpu.FootprintHigh(slot) = 8;
            else
            {
                cpu.FootprintHigh(slot) = 0x0A;
                scratch[0x1E] = unchecked((byte)(scratch[0x1E] - 0xF0));
            }
            scratch[0x1D] = scratch[0x1E];
            for (int i = 0; i < 2; i++)
            {
                int value = scratch[0x1D] << 1;
                scratch[0x1D] = unchecked((byte)value);
                cpu.FootprintHigh(slot) = unchecked((byte)((cpu.FootprintHigh(slot) << 1) | (value >> 8)));
            }
            cpu.FootprintLow(slot) = unchecked((byte)(scratch[0x1D] + scratch[0x1C]));
            cpu.FootprintCount++;
        }

        /// <summary>07:CD2F landing correction, including terrain resampling.</summary>
        public static void Land(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            var item = cpu.Slot(x);
            if (item.ZHigh < 0x80) return;
            if (item.Surface == 0) Sample(ram, x, rom);
            int surface = item.Surface;
            if (surface < 2)
            {
                if (surface == 0) item.GravityHigh = item.GravityLow = item.VelocityZHigh = item.VelocityZLow = 0;
                item.ZHigh = item.ZLow = item.ZFraction = 0;
                return;
            }
            int index = surface - 2;
            if (item.ZLow < Fixed(rom, 0xCDC7 + index)) item.ZLow = Fixed(rom, 0xCDC9 + index);
            if (surface != 2 || (item.VelocityXHigh | item.VelocityXLow | item.VelocityYHigh | item.VelocityYLow) == 0) return;
            Sample(ram, x, rom);
            if (item.Surface == 2) return;
            item.Surface = 2;
            item.XLow = cpu.SavedXLow; item.XHigh = cpu.SavedXHigh;
            item.YLow = cpu.SavedYLow; item.YHigh = cpu.SavedYHigh;
            int height = item.ZLow + 2;
            item.ZLow = unchecked((byte)height);
            item.ZHigh = unchecked((byte)(item.ZHigh + (height >> 8)));
        }

        /// <summary>
        /// A main-code read of a write-only PPU register returns the PPU open bus, the last value written to a PPU
        /// register (E4.12). The NMI's last PPU access is <c>STA $2000</c> of the <c>$4C</c> shadow (07:FC34 / FC9D;
        /// the wait kind writes <c>$4C &amp; $7F</c> at FBD1 and stores it in $4C), and main code writes $2000 only
        /// together with $4C; so the value is <c>$4C</c>. Evidence: the terrain sample 07:E77E after Start in the
        /// attract demo reads $2CB6 = $88 = $4C in Mesen (research/traces/demo, private). Not covered: a $2001 write
        /// ($4D) or the HUD split IRQ's writes between the NMI and the read, and the latch decay.
        /// </summary>
        private static byte PpuOpenBus(Span<byte> ram) => ClassicImage.From(ram).ControlShadow;

        private static byte Fixed(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address, int bank)
        {
            var cpu = ClassicImage.From(ram);
            address &= 0xFFFF;
            if (address < 0x2000) return cpu.Mirrored(address);
            if (address >= 0xC000) return Fixed(rom, address);
            if (address < 0x4000 && ((1 << (address & 7)) & 0x6B) != 0) return PpuOpenBus(ram);   // $2000/1/3/5/6: write-only
            if (address < 0x8000) throw new NotSupportedException($"Terrain pointer addresses unmodelled I/O/PRG RAM (${address:X4}).");
            return rom.ReadByte(ClassicRomAddress.Physical(((bank * 2) & 15) + ((address - 0x8000) >> 13), (ushort)address));
        }
    }
}
