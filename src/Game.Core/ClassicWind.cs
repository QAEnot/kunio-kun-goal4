using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Far call $15 (07:C344 table → 04:800F → 04:B316), called once per play step:
    /// <list type="bullet">
    /// <item>wind level $05FC = number of thresholds in 04:B48E.. below the wind strength $05FD;</item>
    /// <item>wind velocity $05FF/$0600 (X, hi/lo) and $0601/$0602 (Y): the direction vector from
    /// 04:B492 + (($05FE &amp; $E0) &gt;&gt; 3) is summed for every set strength bit, the vector being
    /// halved (arithmetic shift) after each bit from the top;</item>
    /// <item>with weather effect $0466 exactly 3, every object 0..12 closer than $80
    /// (07:FA6D distance to object 13) gets a pull toward object 13 added to its X/Y velocity,
    /// from 04:B44E by distance class, ball and state bit 7.</item>
    /// </list>
    /// Applying the wind velocity to objects is done elsewhere. The far-call wrapper's RAM
    /// effects are applied by the caller. Scratch $1C, $24..$26 (FA6D) and $2C..$2F.
    /// </summary>
    public static class ClassicWind
    {
        private const int Weather = 13;

        public static void Update(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));

            // B316: level
            int y = 0;
            cpu.WindLevel = 0;
            while (true)
            {
                if (y > 0xFF) throw new InvalidOperationException("Wind level lookup did not terminate.");
                if (cpu.WindStrength <= Bank04(rom, 0xB48E + y)) break;
                cpu.WindLevel++;
                y++;
            }

            // B32C: direction vector
            y = (cpu.WindDirection & 0xE0) >> 3;
            cpu.Scratch[0x2C] = Bank04(rom, 0xB492 + y);
            cpu.Scratch[0x2D] = Bank04(rom, 0xB493 + y);
            cpu.Scratch[0x2E] = Bank04(rom, 0xB494 + y);
            cpu.Scratch[0x2F] = Bank04(rom, 0xB495 + y);
            cpu.WindXLow = cpu.WindXHigh = cpu.WindYLow = cpu.WindYHigh = 0;
            if (cpu.WindStrength != 0)
            {
                cpu.Scratch[0x1C] = cpu.WindStrength;
                do
                {
                    bool bit = (cpu.Scratch[0x1C] & 0x80) != 0;
                    cpu.Scratch[0x1C] = (byte)(cpu.Scratch[0x1C] << 1);
                    if (bit)
                    {
                        cpu.WindX.Add(cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8);
                        cpu.WindY.Add(cpu.Scratch[0x2E] | cpu.Scratch[0x2F] << 8);
                    }

                    cpu.ScratchWord(0x2C).HalveSigned();
                    cpu.ScratchWord(0x2E).HalveSigned();
                } while (cpu.Scratch[0x1C] != 0);
            }

            // B396: tornado pull
            if (cpu.WeatherEffect != 0x03) return;
            for (int x = 0; x < 0x0D; x++)
            {
                int distance = ClassicAiMath.Distance(ram, x, Weather);
                if (distance >= 0x80) continue;
                int index = (distance >> 3) & 0x0C;
                cpu.Scratch[0x1C] = (byte)index;
                if (x == 0x0C) index += 2;
                if ((cpu.Slot(x).StateFlags & 0x80) != 0) index++;
                index = (index << 1) & 0xFF;
                cpu.Scratch[0x2C] = cpu.Scratch[0x2E] = Bank04(rom, 0xB44E + index);
                cpu.Scratch[0x2D] = cpu.Scratch[0x2F] = Bank04(rom, 0xB44F + index);

                int side = Compare(cpu.Slot(x).XHigh, cpu.Slot(x).XLow, cpu.Slot(Weather).XHigh, cpu.Slot(Weather).XLow);
                if (side != 0)
                {
                    if (side > 0) cpu.ScratchWord(0x2C).Negate();
                    cpu.Slot(x).VelocityXWord.Add(cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8);
                }

                side = Compare(cpu.Slot(x).YHigh, cpu.Slot(x).YLow, cpu.Slot(Weather).YHigh, cpu.Slot(Weather).YLow);
                if (side != 0)
                {
                    if (side > 0) cpu.ScratchWord(0x2E).Negate();
                    cpu.Slot(x).VelocityYWord.Add(cpu.Scratch[0x2E] | cpu.Scratch[0x2F] << 8);
                }
            }
        }

        /// <summary>High bytes first, then low bytes; sign of (object - weather).</summary>
        private static int Compare(int hi, int lo, int otherHi, int otherLo)
        {
            if (hi != otherHi) return hi < otherHi ? -1 : 1;
            return lo == otherLo ? 0 : lo < otherLo ? -1 : 1;
        }

        private static byte Bank04(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(4, (ushort)address));
    }
}
