using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// far $05 = 01:B8A1 ("prepare the crowd", label from the source listing), RAM effects ported
    /// literally. Called by the screen changes 07:C71E/C743/C75D before the score screen:
    /// <list type="number">
    /// <item>Crowd/footprint scratch $05E8..$05ED, goal-net flag $05F5 = $FF.</item>
    /// <item>Screen $10 + ($0630 &amp; 3) through 07:E828 (<see cref="ClassicScreenLoad"/>); then
    /// 07:ECA9, EE71, ECC1.</item>
    /// <item>01:B55C team names and scores (PPU only; $4C bit 2, $1C, $2C..$2F remain), 01:B955
    /// field border rows from 01:B9A8[$05FB &amp; $0F] ($4C bit 2, $1C = $27, $1D = $20).</item>
    /// <item>With $0630 bit 7: $05EC = 1/2/3 by $0630 &amp; 3, and for 1/other the crowd table
    /// $0620..$062F from 01:B935/01:B945.</item>
    /// <item>Background palettes $05AC = 2·($05FB &amp; $0F) + $3D (+1 when $05FB ≥ $30),
    /// $05AD = $0A.</item>
    /// </list>
    /// </summary>
    public static class ClassicCrowdSetup
    {
        public static void Run(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            ram[0x5E8] = ram[0x5EC] = ram[0x5E9] = ram[0x5ED] = 0;
            ram[0x5EB] = 0x24;
            ram[0x5EA] = 0x18;
            ram[0x5F5] = 0xFF;
            ClassicScreenLoad.Load(ram, rom, (byte)((ram[0x630] & 0x03) + 0x10));
            ClassicScreenLoad.WaitForNmi(ram);                                  // ECA9
            ram[0x4C] &= 0x7F;                                                  // EE71
            ram[0x4D] &= 0xE7;                                                  // ECC1
            ClassicNmi.PpuRoutine(ram, 1, 0xB55C);
            Scores(ram, rom);
            ClassicNmi.PpuRoutine(ram, 1, 0xB955);
            Border(ram, rom);
            if (ram[0x630] >= 0x80)
            {
                int code = ram[0x630] & 0x03;
                if (code == 0) ram[0x5EC] = 1;
                else
                {
                    ram[0x5EC] = code == 1 ? (byte)2 : (byte)3;
                    int table = code == 1 ? 0xB935 : 0xB945;
                    for (int x = 0; x < 0x10; x++) ram[0x620 + x] = Bank01(rom, table + x);
                }
            }
            ram[0x5AC] = (byte)(((ram[0x5FB] & 0x0F) << 1) + 0x3D);
            ram[0x5AD] = 0x0A;
            if ((ram[0x5FB] & 0xF0) >= 0x30) ram[0x5AC]++;
        }

        // 01:B55C
        private static void Scores(Span<byte> ram, ClassicPrgRom rom)
        {
            for (int x = 0; x < 2; x++)
            {
                ram[0x2C] = 0x24;
                ram[0x2D] = Bank01(rom, 0xB5EB + x);
                ram[0x1C] = (byte)(ram[0x52C + x] & 0x0F);
                Name(ram, rom);
                int score = ram[0x52E + x];
                if ((score & 0xF0) == 0)
                {
                    ram[0x2C] = 0x25;
                    ram[0x2D] = Bank01(rom, 0xB5ED + x);
                    ram[0x1C] = (byte)score;
                    Digits(ram, rom);
                }
                else
                {
                    ram[0x2C] = 0x25;
                    ram[0x2D] = Bank01(rom, 0xB5EF + x);
                    ram[0x1C] = (byte)(score >> 4);
                    Digits(ram, rom);
                    ram[0x2C] = 0x25;
                    ram[0x2D] = Bank01(rom, 0xB5F1 + x);
                    ram[0x1C] = (byte)(score & 0x0F);
                    Digits(ram, rom);
                }
            }
        }

        // 01:B5F3 (01:B858 when $59 = 7)
        private static void Name(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x4C] &= 0xFB;
            if (ram[0x59] == 0x07) return;
            int y = (ram[0x1C] << 1) & 0xFF;
            ram[0x2E] = Bank01(rom, 0xB650 + y);
            ram[0x2F] = Bank01(rom, 0xB651 + y);
        }

        // 01:B6D8
        private static void Digits(Span<byte> ram, ClassicPrgRom rom)
        {
            ram[0x4C] |= 0x04;
            int y = (ram[0x1C] << 1) & 0xFF;
            ram[0x2E] = Bank01(rom, 0xB754 + y);
            ram[0x2F] = Bank01(rom, 0xB755 + y);
            ram[0x2D] += 3;
        }

        // 01:B955 / B97D
        private static void Border(Span<byte> ram, ClassicPrgRom rom)
        {
            int y = ((ram[0x5FB] & 0x0F) << 1) & 0xFF;
            ram[0x2C] = Bank01(rom, 0xB9A8 + y);
            ram[0x2D] = Bank01(rom, 0xB9A9 + y);
            ram[0x4C] |= 0x04;
            ram[0x1C] = 0x27;
            ram[0x1D] = 0x20;
        }

        private static byte Bank01(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(1, (ushort)address));
    }
}
