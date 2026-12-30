using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 05:BB84, literal port: field and control setup when the half-time menu returns to the match.
    /// <list type="number">
    /// <item>After the first half ($0559 ≠ 0) and unless the ground type ($05FB &amp; 3) is 2: the
    /// wetness ($05FB &amp; $F0) grows by 05:BD0C[2·($0494 &amp; 7) + ($0300 &amp; 1)] (rain/wind option and
    /// the frame parity), capped at $50, kept to bits $70.</item>
    /// <item>Ground type 2 resets $05FB to 2. Puddle set $05F1 = 0, or a random byte (07:EE35)
    /// when the wetness is neither 0 nor $50.</item>
    /// <item>Field record from 05:BCC8[ground] at wetness/4: background bank $05F2, PRG bank
    /// $05F3, field colour $05F4, puddle map $05E5.</item>
    /// <item>Clock 2:00 ($05BE..$05C1). Control bytes $0650..$065B get bit 7 (CPU) unless the
    /// mode bits $57 &amp; $F0 are set with $57 &amp; $D0 clear ($06FC = 0/$FF); with any mode bit the
    /// human slots listed at 05:BD02[$57 bit 7 clear] ($5D entries) lose bit 7. Keeper control
    /// flags $068C/$068D from slots $0A/$0B.</item>
    /// <item>Teams with $052C+X bit 7 get $05D3+X and formation $0530+X from 05:BD18.</item>
    /// <item>AI order table $0668..$0673 = 44 43 42 41 ×2 / 44 43 … 11 11.</item>
    /// </list>
    /// Names (wetness, puddle set, CPU flag) follow the source listing labels; meanings are working
    /// hypotheses.
    /// </summary>
    public static class ClassicSecondHalfSetup
    {
        /// <summary>E14.h.4: the wetness (<c>$05FB</c> &amp; $F0, $00-$50) that <see cref="Run"/> leaves in <paramref name="ram"/>, which it
        /// does not change: the locker room's weather forecast for the half <c>$0559</c> to come.</summary>
        public static int Wetness(ReadOnlySpan<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if (ram.Length != ClassicMatch.StateSize) throw new ArgumentException($"RAM is {ClassicMatch.StateSize} bytes.", nameof(ram));
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if ((cpu.Surface & 0x03) == 0x02) return 0;
            return cpu.HalfIndex != 0 ? Grown(ram, rom) : cpu.Surface & 0xF0;
        }

        // BB8D..BBA9: the growth by 05:BD0C[2·rain + frame parity], capped at $50.
        private static int Grown(ReadOnlySpan<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int y = ((cpu.WeatherOptions & 0x07) << 1) + (cpu.Frame & 0x01);
            int a = ((cpu.Surface & 0xF0) + Bank05(rom, 0xBD0C + y)) & 0xFF;
            if (a >= 0x51) a = 0x50;
            return a & 0x70;
        }

        public static void Run(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (cpu.HalfIndex != 0 && (cpu.Surface & 0x03) != 0x02)
            {
                cpu.Puddles = (byte)(cpu.Surface & 0x03);
                cpu.Surface = (byte)(Grown(ram, rom) | cpu.Puddles);
            }
            cpu.Puddles = 0;
            if ((cpu.Surface & 0x03) == 0x02) cpu.Surface = 0x02;
            int wet = cpu.Surface & 0xF0;
            if (wet != 0 && wet != 0x50) cpu.Puddles = NesRandom.Next(ram);
            int g = (cpu.Surface & 0x03) << 1;
            cpu.Scratch[0x2C] = Bank05(rom, 0xBCC8 + g);
            cpu.Scratch[0x2D] = Bank05(rom, 0xBCC9 + g);
            int record = cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8, i = (cpu.Surface & 0xF0) >> 2;
            cpu.FieldChr = Read(ram, rom, record + i);
            cpu.FieldBank = Read(ram, rom, record + i + 1);
            cpu.FieldColor = Read(ram, rom, record + i + 2);
            cpu.FieldVariant = Read(ram, rom, record + i + 3);
            cpu.ClockFraction = cpu.ClockUnits = cpu.ClockTens = 0;
            cpu.ClockMinutes = 2;
            int mode = cpu.Mode & 0xF0;
            if (mode != 0 && (mode & 0xD0) == 0) { cpu.PassMode = 0; cpu.Scratch[0x1C] = 0; }
            else { cpu.PassMode = 0xFF; cpu.Scratch[0x1C] = 0x80; }
            for (int x = 0x0B; x >= 0; x--) cpu.Slot(x).Control |= cpu.Scratch[0x1C];
            if (mode != 0)
            {
                int t = mode >= 0x80 ? 0 : 2;
                cpu.Scratch[0x2C] = Bank05(rom, 0xBD02 + t);
                cpu.Scratch[0x2D] = Bank05(rom, 0xBD03 + t);
                int list = cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8;
                for (int y = 0; ; )
                {
                    int x = Read(ram, rom, list + y);
                    cpu.Slot(x).Control &= 0x7F;
                    y++;
                    if (y >= cpu.PadCount) break;
                }
            }
            cpu.Team(0).SavedKeeper = (byte)(cpu.Slot(10).Control & 0x80);
            cpu.Team(1).SavedKeeper = (byte)(cpu.Slot(11).Control & 0x80);
            for (int x = 1; x >= 0; x--)
            {
                if (cpu.Team(x).Identity < 0x80) continue;
                int y = (cpu.Team(x).Identity & 0x0F) << 1;
                TeamRecord? side = TeamRecord.Current(x);                       // E7.i
                cpu.Team(x).Tactics = side?.SecondHalfTactics ?? Bank05(rom, 0xBD18 + y);
                cpu.Team(x).Formation = side?.SecondHalfFormation ?? Bank05(rom, 0xBD19 + y);
            }
            cpu.Slot(0).AiTimer = cpu.Slot(4).AiTimer = cpu.Slot(8).AiTimer = 0x44;
            cpu.Slot(1).AiTimer = cpu.Slot(5).AiTimer = cpu.Slot(9).AiTimer = 0x43;
            cpu.Slot(2).AiTimer = cpu.Slot(6).AiTimer = 0x42;
            cpu.Slot(3).AiTimer = cpu.Slot(7).AiTimer = 0x41;
            cpu.Slot(10).AiTimer = cpu.Slot(11).AiTimer = 0x11;
            Flow.HumanSetup.AfterSetup(ram);                                    // E6.d: a match with humans keeps its controllers
        }

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address)
        {
            var cpu = ClassicImage.From(ram);
            address &= 0xFFFF;
            if (address < 0x2000) return cpu.Mirrored(address);
            if (address >= 0x8000 && address < 0xC000) return Bank05(rom, address);
            if (address >= 0xC000) return rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
            throw new NotSupportedException($"Read of ${address:X4} (PPU/APU/PRG-RAM) is not modelled.");
        }

        private static byte Bank05(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(5, (ushort)address));
    }
}
