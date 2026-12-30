using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Match clock and weather schedule, literal ports:
    /// <list type="bullet">
    /// <item><c>07:D6E7</c>: clock digits $05BE (steps, reload $13), $05BF/$05C0 (seconds),
    /// $05C1 (minutes). Every elapsed second one RNG call; when (A &amp; $A0) = $A0 the weather
    /// is re-chosen (far $13). While a keeper holds the ball (or on sub-screen 6) 07:D7A4 adds
    /// stoppage time $05C2..$05C5 (capped at 1:59); after the clock reaches zero that time runs
    /// down (07:D74A), then 07:D77E ends the half: weather reset, $5C = $40, sound $31.</item>
    /// <item><c>07:D01F</c>: background palette $05AD from both team numbers.</item>
    /// <item>far $13 = <c>03:BAF9</c>: chooses rain (option $0494, $0603), wind strength $05FD
    /// and side $05FE (option $0495 for direction), tornado ($83) and lightning ($81) starts by
    /// 03:BC80 thresholds, and wind particle drift $0140/$0141 (03:BC84, stack page).</item>
    /// </list>
    /// Gameplay names follow the listing labels and are working hypotheses.
    /// </summary>
    public static class ClassicMatchClock
    {
        /// <summary>07:D6E7.</summary>
        public static void Tick(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var field = new ClassicFieldState(ram);
            if (!field.Shootout)
            {
                bool stoppage = cpu.Subscreen == 0x06;
                if (!stoppage)
                {
                    int owner = field.LastOwner;
                    stoppage = owner >= 0x0A && field.Held && cpu.Team(owner).Direction < 0x80;
                }
                if (stoppage) AddStoppage(ram);
            }

            if (new ClassicScoreboard(ram).Regulation.Expired) { RunStoppage(ram, rom); return; }
            var clock = ClassicScoreboard.EditRegulation(ram);
            if (Decrement(ref clock.Fraction)) return;
            if ((NesRandom.Next(ram) & 0xA0) == 0xA0)
            {
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x13);
                ChooseWeather(ram, rom);
            }
            BorrowSecond(clock);
        }

        // D74A
        private static void RunStoppage(Span<byte> ram, ClassicPrgRom rom)
        {
            if (new ClassicScoreboard(ram).Stoppage.Expired) { EndHalf(ram, rom); return; }
            var clock = ClassicScoreboard.EditStoppage(ram);
            if (!Decrement(ref clock.Fraction)) BorrowSecond(clock);
        }

        private static void BorrowSecond(ClassicClockEditor clock)
        {
            if (!Decrement(ref clock.Units))
            {
                if (!Decrement(ref clock.Tens))
                {
                    if (!Decrement(ref clock.Minutes)) clock.Minutes = 9;
                    clock.Tens = 5;
                }
                clock.Units = 9;
            }
            clock.Fraction = 0x13;
        }

        // D77E
        private static void EndHalf(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.WeatherEffect & 0x7F) == 0x01) cpu.WeatherTimer = 0x50;
            else cpu.WeatherEffect = 0;
            if (cpu.Subscreen == 0x06) return;
            cpu.MatchFlags = 0x40;
            ClassicSoundEffects.Request(ram, 0x31, rom);
        }

        // D7A4
        private static void AddStoppage(Span<byte> ram)
        {
            var clock = ClassicScoreboard.EditStoppage(ram);
            if (++clock.Fraction < 0x28) return;
            if (++clock.Units < 0x0A) { clock.Fraction = 0; return; }
            if (++clock.Tens < 0x06) { clock.Units = clock.Fraction = 0; return; }
            if (++clock.Minutes < 0x02) { clock.Tens = clock.Units = clock.Fraction = 0; return; }
            clock.Minutes = 1; clock.Tens = 5; clock.Units = 9; clock.Fraction = 0;
        }

        /// <summary>DEC address; returns true when the result is non-negative (BPL taken).</summary>
        private static bool Decrement(ref byte digit) => (--digit & 0x80) == 0;

        /// <summary>07:D01F.</summary>
        public static void TeamBackground(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Scratch[0x1C] = (byte)(new Flow.ClassicTeamState(ram, 0).EngineTeam & 0x0C);
            TeamRecord? left = TeamRecord.Current(0), right = TeamRecord.Current(1);   // E7.n
            int group = left != null && right != null ? left.FieldGroup << 2 | right.FieldGroup : ((new Flow.ClassicTeamState(ram, 1).EngineTeam & 0x0C) >> 2) | cpu.Scratch[0x1C];
            cpu.BackgroundPalette(1) = (byte)(group + 0x29);
        }

        /// <summary>Far $13 = 03:BAF9. The far-call wrapper's RAM effects are applied by the caller.</summary>
        public static void ChooseWeather(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if ((cpu.MatchFlags & 0x40) != 0 || (cpu.WeatherEffect & 0x7F) == 0x01) return;

            // BB0C: rain
            int w = cpu.WeatherEffect & 0x7F;
            if (w == 0 || w == 4)
            {
                if ((cpu.WeatherOptions & 0x0F) != 0)
                {
                    if ((cpu.WeatherOptions & 0x04) != 0)
                    {
                        if (NesRandom.Next(ram) < 0xA0) { cpu.WeatherEffect = 0x82; cpu.Rain = 0x0C; }      // BB71
                    }
                    else if (cpu.WeatherBias != 0)
                    {
                        cpu.Scratch[0x1C] = (cpu.WeatherBias & 0x80) != 0 ? (byte)0xFF : (byte)(cpu.WeatherBias << 1);
                        if (NesRandom.Next(ram) < cpu.Scratch[0x1C])
                        {
                            cpu.WeatherEffect = 0x82;
                            cpu.Rain = (byte)((cpu.WeatherOptions & 0x0F) << 2);
                        }
                    }
                }
            }
            else if (w == 2)
            {
                cpu.Scratch[0x1C] = (byte)(((cpu.WeatherOptions & 0x03) << 2) + 0xF3);                                       // BB51
                if (NesRandom.Next(ram) >= cpu.Scratch[0x1C]) { cpu.WeatherEffect = 0; cpu.Rain = 0x0C; }
            }

            // BB94: wind
            int option = cpu.WeatherOptions;
            if (option >= 0x40)
            {
                // BC19
                if (cpu.WindStrength != 0 && NesRandom.Next(ram) >= 0x80) cpu.WindStrength = 0;
                else if (cpu.WindStrength == 0 && NesRandom.Next(ram) >= 0xC0) { Starts(ram, rom); return; }
                else cpu.WindStrength = (byte)((NesRandom.Next(ram) & 0x03) + 6);
                WindSide(ram);
            }
            else if ((option & 0x30) != 0)
            {
                cpu.Scratch[0x1C] = (byte)((option & 0x30) >> 3);
                cpu.WindStrength = (byte)(((NesRandom.Next(ram) & 0x03) - 2 + cpu.Scratch[0x1C]) & 0xFF);
                WindSide(ram);
            }
            else { Starts(ram, rom); return; }

            // BBEC
            if ((cpu.WeatherEffect & 0x7F) != 0x02)
            {
                if (cpu.WindStrength != 0) { cpu.Rain = (byte)(cpu.WindStrength + 5); cpu.WeatherEffect = 0x84; }
                else if ((cpu.WeatherEffect & 0x7F) == 0x04) cpu.WeatherEffect = 0;
            }
            Starts(ram, rom);
        }

        // BBB2..BBE9
        private static void WindSide(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            int direction = cpu.WeatherDirection & 0x03;
            bool left = direction == 2 || (direction != 0 && (cpu.RandomLow & 0x80) != 0);
            cpu.WindDirection = left ? (byte)0x40 : (byte)0xC0;
            int r = NesRandom.Next(ram);
            if ((r & 0x80) != 0) return;
            int side = cpu.WindDirection;
            cpu.Scratch[0x1C] = (byte)side;
            int a = (r & 0x60) ^ side;
            cpu.Scratch[0x1D] = (byte)a;
            cpu.WindDirection = (byte)((a & 0x60) != 0 ? a & 0x60 : side);    // BBE3 AND #$60 is what BBE9 stores
        }

        // BC40: particle drift, wind sound, tornado and lightning starts.
        private static void Starts(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            Drift(ram);
            if (cpu.WeatherEffect == 0x84) ClassicSoundEffects.Request(ram, 0x41, rom);
            int tornado = cpu.WeatherDirection & 0x30;
            if (tornado != 0 && NesRandom.Next(ram) >= Bank03(rom, 0xBC80 + (tornado >> 4))) cpu.WeatherEffect = 0x83;
            int lightning = cpu.WeatherDirection & 0x0C;
            if (lightning != 0 && NesRandom.Next(ram) >= Bank03(rom, 0xBC80 + (lightning >> 2))) cpu.WeatherEffect = 0x81;
        }

        // BC84
        private static void Drift(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            int s = cpu.WindStrength, n = (-s) & 0xFF;
            cpu.Scratch[0x1C] = (byte)s;
            cpu.Scratch[0x1D] = (byte)n;
            int a, b;
            switch (cpu.WindDirection)
            {
                case 0x20: a = s; b = n; break;
                case 0x40: a = s; b = 0; break;
                case 0x60: a = s; b = s; break;
                case 0xA0: a = n; b = n; break;
                case 0xC0: a = n; b = 0; break;
                default: a = n; b = n; break;
            }
            cpu.WeatherWorkLow = (byte)a;
            cpu.WeatherWorkHigh = (byte)b;
        }

        private static byte Bank03(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(3, (ushort)address));
    }
}
