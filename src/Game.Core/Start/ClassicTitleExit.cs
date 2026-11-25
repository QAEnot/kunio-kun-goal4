using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Title sub-screens 5/8 (02:AC43) and 6/9 (02:ACA9): leaving the title after Start (8, 9) or after the attract
    /// demo (5, 6), with the kick animation of player 0 and the ball (far $1C = 06:BDDF) — E3.3.e.1.c.
    /// <para>Sub-screen 5 marks the demo return in $058B = $40 (sub 8: $80) and picks player 0's movement from
    /// 02:ADFD with the RNG (07:EE35); sub 8 always takes the first entry. NMIs as in
    /// <see cref="ClassicTitleSetup"/> (FBDF, $4F = $80).</para>
    /// </summary>
    public static class ClassicTitleExit
    {
        /// <summary>02:AC43 (sub-screens 5 and 8): clear, screen 1, sprite banks, the two objects, fade-in.</summary>
        public static void Setup(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            ClassicTitleSetup.WaitFrames(ram);                                  // AC43 JSR AE3D
            ClassicTitleSetup.ClearMemory(ram, rom);                            // AC46 JSR AE49
            ram[0x300] = 0;                                                     // AC49
            ram[0x58A] = 0x02;                                                  // AC4E
            ram[0x58B] = ram[0x59] == 0x05 ? (byte)0x40 : (byte)0x80;           // AC53..AC5D
            ClassicScreenLoad.Load(ram, rom, 0x01);                             // AC60 JSR E828
            ram[0x5B8] = 0x08;                                                  // AC65..AC74 sprite banks
            ram[0x5BB] = 0x09;
            ram[0x5B9] = 0x1F;
            ram[0x5BA] = 0x20;
            ClassicNmi.SpriteBanks(ram);                                        // AC77 JSR EE9A
            ram[0x5AE] = ram[0x5AF] = 0x01;                                     // AC7A..AC7F
            ram[0x5E6] = 0x03;                                                  // AC82 frames per step
            ram[0x569]--;                                                       // AC87..AC90
            ram[0x56A]--;
            ram[0x56B]--;
            ram[0x67A]--;
            PlaceObject(ram, rom, 0x00);                                        // AC93 JSR ADA5
            PlaceObject(ram, rom, 0x0C);                                        // AC98 JSR ADA5
            ram[0x4D] |= 0x02;                                                  // AC9D JSR EF54
            FarSprites(ram, rom);                                               // ACA0 JSR AA1B
            ClassicFade.StartIn(ram);                                           // ACA3 JSR D04F
            ram[0x59]++;                                                        // ACA6
        }

        /// <summary>02:ACA9 (sub-screens 6 and 9): pads masked to Start/Select, the kick (far $1C), sprites, fade-in
        /// step; the next sub-screen once the fade is done.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            ram[0x08] &= 0x30;                                                  // ACA9 JSR AD91
            ram[0x04] = ram[0x08];
            Kick(ram, rom);                                                     // ACAC JSR AA2F (far $1C)
            FarSprites(ram, rom);                                               // ACAF JSR AA1B
            ClassicFade.Step(ram, rom);                                         // ACB2 JSR D073
            if ((ram[0x5B2] & 0x80) != 0) ram[0x59]++;                          // ACB5..ACBA
        }

        /// <summary>02:ADA5: object X at ($C0, $A4) with the shared resets; X = 0 (player 0) takes its movement from
        /// 02:ADFD (index = RNG &amp; 3 into $9E for sub-screens below 8, else 0); X = $0C (the ball) movement 1,
        /// one screen to the right ($0327++, X low $80) and $61,X incremented.</summary>
        internal static void PlaceObject(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            ram[0x4B0 + x] = 0xFF;                                              // ADA5..ADB3
            ram[0x479 + x] = 0xFF;
            ram[0x327 + x] = 0xFF;
            ram[0x485] = 0xFF;
            ram[0x50E] = 0xFF;
            ram[0x486 + x] = 0;                                                 // ADB6..ADC1
            ram[0x4D6] = 0;
            ram[0x4A3 + x] = 0;
            ram[0x61 + x] = 0;
            ram[0x34D + x] = 0xA4;                                              // ADC4
            ram[0x314 + x] = 0xC0;                                              // ADC9
            if (x == 0)
            {
                int y = 0;                                                      // ADD2
                if (ram[0x59] < 0x08)                                           // ADD4..ADD8
                {
                    y = NesRandom.Next(ram) & 0x03;                             // ADDA JSR EE35
                    ram[0x9E] = (byte)y;
                }
                ram[0x459] = Bank02(rom, 0xADFD + y);                           // ADE2
                return;
            }
            ram[0x61 + x]++;                                                    // ADEA
            ram[0x459 + x] = 0x01;                                              // ADED
            ram[0x327 + x]++;                                                   // ADF4
            ram[0x314 + x] = 0x80;                                              // ADF7
        }

        /// <summary>Far $1C = 06:BDDF: player 0 (AA19, 802D and its handler, EB8C, AAC8), then the ball (AB0B, 8C9D
        /// and its handler, AB52, EB8C). A movement without a Core port throws.</summary>
        internal static void Kick(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x1C);
            const int player = 0, ball = 0x0C;
            ClassicActionTransition.ApplyPending(ram, player, rom);             // BDE1 JSR AA19
            byte lo = ram[0x2C], hi = ram[0x2D];
            ushort handler = ClassicActionTransition.ResolveHandler(ram, player, rom);
            ram[0x2C] = lo; ram[0x2D] = hi;
            if (!ClassicPlayerMovementTable.TryGet(handler, ram[0x459 + player] & 0x7F, out var move))
                throw new NotSupportedException($"Player movement ${ram[0x459 + player]:X2} (handler ${handler:X4}) has no Core port.");
            ClassicActionTransition.ResolveHandler(ram, player, rom);           // BDE4 JSR 802D
            move!(ram, player, rom);
            ClassicSpriteOrder.Append(ram, player, rom);                        // BDE7 JSR EB8C
            ClassicActionTransition.UpdateState(ram, player, rom);              // BDEA JSR AAC8

            ClassicActionTransition.ApplyBallRequestWithWeather(ram, ball, rom);   // BDEF JSR AB0B
            lo = ram[0x2C]; hi = ram[0x2D];
            handler = ClassicBallPass.ResolveHandler(ram, ball, rom);
            ram[0x2C] = lo; ram[0x2D] = hi;
            if (!ClassicBallMovementTable.TryGet(handler, ram[0x459 + ball] & 0x7F, out var roll))
                throw new NotSupportedException($"Ball movement ${ram[0x459 + ball]:X2} (handler ${handler:X4}) has no Core port.");
            ClassicBallPass.ResolveHandler(ram, ball, rom);                     // BDF2 JSR 8C9D
            roll!(ram, ball, rom);
            ClassicActionTransition.UpdateBallState(ram, ball, rom);            // BDF5 JSR AB52
            ClassicSpriteOrder.Append(ram, ball, rom);                          // BDF8 JSR EB8C
        }

        // 02:AA1B: far $14 = 04:B204.
        private static void FarSprites(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x14);
            ClassicSpriteVisibility.Update(ram);
        }

        private static byte Bank02(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(2, (ushort)address));
    }
}
