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
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            cpu.FootprintHigh(0) = cpu.FootprintLow(0) = cpu.FootprintHigh(1) = cpu.FootprintLow(1) = 0;
            cpu.FootprintHigh(3) = 0x24;
            cpu.FootprintHigh(2) = 0x18;
            cpu.GoalFlag = 0xFF;
            ClassicScreenLoad.Load(ram, rom, (byte)((cpu.CrowdVariant & 0x03) + 0x10));
            ClassicScreenLoad.WaitForNmi(ram);                                  // ECA9
            cpu.ControlShadow &= 0x7F;                                                  // EE71
            cpu.MaskShadow &= 0xE7;                                                  // ECC1
            ClassicNmi.PpuRoutine(ram, 1, 0xB55C);
            Scores(ram, rom);
            ClassicNmi.PpuRoutine(ram, 1, 0xB955);
            Border(ram, rom);
            if (cpu.CrowdVariant >= 0x80)
            {
                int code = cpu.CrowdVariant & 0x03;
                if (code == 0) cpu.FootprintLow(0) = 1;
                else
                {
                    cpu.FootprintLow(0) = code == 1 ? (byte)2 : (byte)3;
                    int table = code == 1 ? 0xB935 : 0xB945;
                    var tiles = cpu.FootprintTiles;
                    for (int x = 0; x < tiles.Length; x++) tiles[x] = Bank01(rom, table + x);
                }
            }
            cpu.BackgroundPalette(0) = (byte)(((cpu.Surface & 0x0F) << 1) + 0x3D);
            cpu.BackgroundPalette(1) = 0x0A;
            if ((cpu.Surface & 0xF0) >= 0x30) cpu.BackgroundPalette(0)++;
        }

        // 01:B55C
        private static void Scores(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            for (int x = 0; x < 2; x++)
            {
                cpu.Scratch[0x2C] = 0x24;
                cpu.Scratch[0x2D] = Bank01(rom, 0xB5EB + x);
                cpu.Scratch[0x1C] = (byte)(cpu.Team(x).Identity & 0x0F);
                Name(ram, rom);
                int score = cpu.Team(x).Score;
                if ((score & 0xF0) == 0)
                {
                    cpu.Scratch[0x2C] = 0x25;
                    cpu.Scratch[0x2D] = Bank01(rom, 0xB5ED + x);
                    cpu.Scratch[0x1C] = (byte)score;
                    Digits(ram, rom);
                }
                else
                {
                    cpu.Scratch[0x2C] = 0x25;
                    cpu.Scratch[0x2D] = Bank01(rom, 0xB5EF + x);
                    cpu.Scratch[0x1C] = (byte)(score >> 4);
                    Digits(ram, rom);
                    cpu.Scratch[0x2C] = 0x25;
                    cpu.Scratch[0x2D] = Bank01(rom, 0xB5F1 + x);
                    cpu.Scratch[0x1C] = (byte)(score & 0x0F);
                    Digits(ram, rom);
                }
            }
        }

        // 01:B5F3 (01:B858 when $59 = 7)
        private static void Name(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.ControlShadow &= 0xFB;
            if (cpu.Subscreen == 0x07) return;
            int y = (cpu.Scratch[0x1C] << 1) & 0xFF;
            cpu.Scratch[0x2E] = Bank01(rom, 0xB650 + y);
            cpu.Scratch[0x2F] = Bank01(rom, 0xB651 + y);
        }

        // 01:B6D8
        private static void Digits(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.ControlShadow |= 0x04;
            int y = (cpu.Scratch[0x1C] << 1) & 0xFF;
            cpu.Scratch[0x2E] = Bank01(rom, 0xB754 + y);
            cpu.Scratch[0x2F] = Bank01(rom, 0xB755 + y);
            cpu.Scratch[0x2D] += 3;
        }

        // 01:B955 / B97D
        private static void Border(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int y = ((cpu.Surface & 0x0F) << 1) & 0xFF;
            cpu.Scratch[0x2C] = Bank01(rom, 0xB9A8 + y);
            cpu.Scratch[0x2D] = Bank01(rom, 0xB9A9 + y);
            cpu.ControlShadow |= 0x04;
            cpu.Scratch[0x1C] = 0x27;
            cpu.Scratch[0x1D] = 0x20;
        }

        private static byte Bank01(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(1, (ushort)address));
    }
}
