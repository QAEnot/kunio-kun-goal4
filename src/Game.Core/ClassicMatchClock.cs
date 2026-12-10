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
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if ((ram[0x57] & 0x20) == 0)
            {
                bool stoppage = ram[0x59] == 0x06;
                if (!stoppage)
                {
                    int owner = ram[0x4D6];
                    stoppage = owner >= 0x0A && (ram[0x492] & 0x40) != 0 && ram[0x67C + owner] < 0x80;
                }
                if (stoppage) AddStoppage(ram);
            }

            if ((ram[0x5C1] | ram[0x5C0] | ram[0x5BF]) == 0) { RunStoppage(ram, rom); return; }
            if (Decrement(ram, 0x5BE)) return;
            if ((NesRandom.Next(ram) & 0xA0) == 0xA0)
            {
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x13);
                ChooseWeather(ram, rom);
            }
            if (!Decrement(ram, 0x5BF))
            {
                if (!Decrement(ram, 0x5C0))
                {
                    if (!Decrement(ram, 0x5C1)) ram[0x5C1] = 9;
                    ram[0x5C0] = 5;
                }
                ram[0x5BF] = 9;
            }
            ram[0x5BE] = 0x13;
        }

        // D74A
        private static void RunStoppage(Span<byte> ram, ClassicPrgRom rom)
        {
            if ((ram[0x5C5] | ram[0x5C4] | ram[0x5C3]) == 0) { EndHalf(ram, rom); return; }
            if (Decrement(ram, 0x5C2)) return;
            if (!Decrement(ram, 0x5C3))
            {
                if (!Decrement(ram, 0x5C4))
                {
                    if (!Decrement(ram, 0x5C5)) ram[0x5C5] = 9;
                    ram[0x5C4] = 5;
                }
                ram[0x5C3] = 9;
            }
            ram[0x5C2] = 0x13;
        }

        // D77E
        private static void EndHalf(Span<byte> ram, ClassicPrgRom rom)
        {
            if ((ram[0x466] & 0x7F) == 0x01) ram[0x13F] = 0x50;
            else ram[0x466] = 0;
            if (ram[0x59] == 0x06) return;
            ram[0x5C] = 0x40;
            ClassicSoundEffects.Request(ram, 0x31, rom);
        }

        // D7A4
        private static void AddStoppage(Span<byte> ram)
        {
            if (++ram[0x5C2] < 0x28) return;
            if (++ram[0x5C3] < 0x0A) { ram[0x5C2] = 0; return; }
            if (++ram[0x5C4] < 0x06) { ram[0x5C3] = ram[0x5C2] = 0; return; }
            if (++ram[0x5C5] < 0x02) { ram[0x5C4] = ram[0x5C3] = ram[0x5C2] = 0; return; }
            ram[0x5C5] = 1; ram[0x5C4] = 5; ram[0x5C3] = 9; ram[0x5C2] = 0;
        }

        /// <summary>DEC address; returns true when the result is non-negative (BPL taken).</summary>
        private static bool Decrement(Span<byte> ram, int address) => (--ram[address] & 0x80) == 0;

        /// <summary>07:D01F.</summary>
        public static void TeamBackground(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ram[0x1C] = (byte)(ram[0x52C] & 0x0C);
            TeamRecord? left = TeamRecord.Current(0), right = TeamRecord.Current(1);   // E7.n
            int group = left != null && right != null ? left.FieldGroup << 2 | right.FieldGroup : ((ram[0x52D] & 0x0C) >> 2) | ram[0x1C];
            ram[0x5AD] = (byte)(group + 0x29);
        }

        /// <summary>Far $13 = 03:BAF9. The far-call wrapper's RAM effects are applied by the caller.</summary>
        public static void ChooseWeather(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if ((ram[0x5C] & 0x40) != 0 || (ram[0x466] & 0x7F) == 0x01) return;
            const int Effect = 0x466, Rain = 0x494, Strength = 0x5FD, Volume = 0x3AC;

            // BB0C: rain
            int w = ram[Effect] & 0x7F;
            if (w == 0 || w == 4)
            {
                if ((ram[Rain] & 0x0F) != 0)
                {
                    if ((ram[Rain] & 0x04) != 0)
                    {
                        if (NesRandom.Next(ram) < 0xA0) { ram[Effect] = 0x82; ram[Volume] = 0x0C; }      // BB71
                    }
                    else if (ram[0x603] != 0)
                    {
                        ram[0x1C] = (ram[0x603] & 0x80) != 0 ? (byte)0xFF : (byte)(ram[0x603] << 1);
                        if (NesRandom.Next(ram) < ram[0x1C])
                        {
                            ram[Effect] = 0x82;
                            ram[Volume] = (byte)((ram[Rain] & 0x0F) << 2);
                        }
                    }
                }
            }
            else if (w == 2)
            {
                ram[0x1C] = (byte)(((ram[Rain] & 0x03) << 2) + 0xF3);                                       // BB51
                if (NesRandom.Next(ram) >= ram[0x1C]) { ram[Effect] = 0; ram[Volume] = 0x0C; }
            }

            // BB94: wind
            int option = ram[Rain];
            if (option >= 0x40)
            {
                // BC19
                if (ram[Strength] != 0 && NesRandom.Next(ram) >= 0x80) ram[Strength] = 0;
                else if (ram[Strength] == 0 && NesRandom.Next(ram) >= 0xC0) { Starts(ram, rom); return; }
                else ram[Strength] = (byte)((NesRandom.Next(ram) & 0x03) + 6);
                WindSide(ram);
            }
            else if ((option & 0x30) != 0)
            {
                ram[0x1C] = (byte)((option & 0x30) >> 3);
                ram[Strength] = (byte)(((NesRandom.Next(ram) & 0x03) - 2 + ram[0x1C]) & 0xFF);
                WindSide(ram);
            }
            else { Starts(ram, rom); return; }

            // BBEC
            if ((ram[Effect] & 0x7F) != 0x02)
            {
                if (ram[Strength] != 0) { ram[Volume] = (byte)(ram[Strength] + 5); ram[Effect] = 0x84; }
                else if ((ram[Effect] & 0x7F) == 0x04) ram[Effect] = 0;
            }
            Starts(ram, rom);
        }

        // BBB2..BBE9
        private static void WindSide(Span<byte> ram)
        {
            int direction = ram[0x495] & 0x03;
            bool left = direction == 2 || (direction != 0 && (ram[0x45] & 0x80) != 0);
            ram[0x5FE] = left ? (byte)0x40 : (byte)0xC0;
            int r = NesRandom.Next(ram);
            if ((r & 0x80) != 0) return;
            int side = ram[0x5FE];
            ram[0x1C] = (byte)side;
            int a = (r & 0x60) ^ side;
            ram[0x1D] = (byte)a;
            ram[0x5FE] = (byte)((a & 0x60) != 0 ? a & 0x60 : side);    // BBE3 AND #$60 is what BBE9 stores
        }

        // BC40: particle drift, wind sound, tornado and lightning starts.
        private static void Starts(Span<byte> ram, ClassicPrgRom rom)
        {
            Drift(ram);
            if (ram[0x466] == 0x84) ClassicSoundEffects.Request(ram, 0x41, rom);
            int tornado = ram[0x495] & 0x30;
            if (tornado != 0 && NesRandom.Next(ram) >= Bank03(rom, 0xBC80 + (tornado >> 4))) ram[0x466] = 0x83;
            int lightning = ram[0x495] & 0x0C;
            if (lightning != 0 && NesRandom.Next(ram) >= Bank03(rom, 0xBC80 + (lightning >> 2))) ram[0x466] = 0x81;
        }

        // BC84
        private static void Drift(Span<byte> ram)
        {
            int s = ram[0x5FD], n = (-s) & 0xFF;
            ram[0x1C] = (byte)s;
            ram[0x1D] = (byte)n;
            int a, b;
            switch (ram[0x5FE])
            {
                case 0x20: a = s; b = n; break;
                case 0x40: a = s; b = 0; break;
                case 0x60: a = s; b = s; break;
                case 0xA0: a = n; b = n; break;
                case 0xC0: a = n; b = 0; break;
                default: a = n; b = n; break;
            }
            ram[0x140] = (byte)a;
            ram[0x141] = (byte)b;
        }

        private static byte Bank03(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(3, (ushort)address));
    }
}
