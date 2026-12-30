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
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            ClassicTitleSetup.WaitFrames(ram);                                  // AC43 JSR AE3D
            ClassicTitleSetup.ClearMemory(ram, rom);                            // AC46 JSR AE49
            cpu.Frame = 0;                                                     // AC49
            menu.TimerHigh = 0x02;                                              // AC4E
            cpu.Attract = cpu.Subscreen == 0x05 ? (byte)0x40 : (byte)0x80;    // AC53..AC5D
            ClassicScreenLoad.Load(ram, rom, 0x01);                             // AC60 JSR E828
            cpu.SpriteBank(0) = 0x08;                                          // AC65..AC74 sprite banks
            cpu.SpriteBank(3) = 0x09;
            cpu.SpriteBank(1) = 0x1F;
            cpu.SpriteBank(2) = 0x20;
            ClassicNmi.SpriteBanks(ram);                                        // AC77 JSR EE9A
            cpu.SpritePalette(0) = cpu.SpritePalette(1) = 0x01;               // AC7A..AC7F
            cpu.FramesPerStep = 0x03;                                          // AC82 frames per step
            cpu.Assignment(1)--;                                               // AC87..AC90
            cpu.Assignment(2)--;
            cpu.Assignment(3)--;
            cpu.Team(0).PassDirection--;
            PlaceObject(ram, rom, 0x00);                                        // AC93 JSR ADA5
            PlaceObject(ram, rom, 0x0C);                                        // AC98 JSR ADA5
            cpu.MaskShadow |= 0x02;                                            // AC9D JSR EF54
            FarSprites(ram, rom);                                               // ACA0 JSR AA1B
            ClassicFade.StartIn(ram);                                           // ACA3 JSR D04F
            cpu.Subscreen++;                                                   // ACA6
        }

        /// <summary>02:ACA9 (sub-screens 6 and 9): pads masked to Start/Select, the kick (far $1C), sprites, fade-in
        /// step; the next sub-screen once the fade is done.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var cpu = ClassicImage.From(ram);
            cpu.PadPress(0) &= 0x30;                                           // ACA9 JSR AD91
            cpu.PadHold(0) = cpu.PadPress(0);
            Kick(ram, rom);                                                     // ACAC JSR AA2F (far $1C)
            FarSprites(ram, rom);                                               // ACAF JSR AA1B
            ClassicFade.Step(ram, rom);                                         // ACB2 JSR D073
            if ((cpu.FadeFlags & 0x80) != 0) cpu.Subscreen++;                 // ACB5..ACBA
        }

        /// <summary>02:ADA5: object X at ($C0, $A4) with the shared resets; X = 0 (player 0) takes its movement from
        /// 02:ADFD (index = RNG &amp; 3 into $9E for sub-screens below 8, else 0); X = $0C (the ball) movement 1,
        /// one screen to the right ($0327++, X low $80) and $61,X incremented.</summary>
        internal static void PlaceObject(Span<byte> ram, ClassicPrgRom rom, int x)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            cpu.Slot(x).NewAngle = 0xFF;                                       // ADA5..ADB3
            cpu.Slot(x).QueuedAction = 0xFF;
            cpu.Slot(x).XHigh = 0xFF;
            cpu.Ball.QueuedAction = 0xFF;
            cpu.Transparent = 0xFF;
            cpu.Slot(x).StateFlags = 0;                                        // ADB6..ADC1
            cpu.LastOwner = 0;
            cpu.Slot(x).Facing = 0;
            cpu.Slot(x).SpriteSet = 0;
            cpu.Slot(x).YLow = 0xA4;                                           // ADC4
            cpu.Slot(x).XLow = 0xC0;                                           // ADC9
            if (x == 0)
            {
                int y = 0;                                                      // ADD2
                if (cpu.Subscreen < 0x08)                                      // ADD4..ADD8
                {
                    y = NesRandom.Next(ram) & 0x03;                             // ADDA JSR EE35
                    menu.Script = (byte)y;
                }
                cpu.Slot(0).Movement = Bank02(rom, 0xADFD + y);                // ADE2
                return;
            }
            cpu.Slot(x).SpriteSet++;                                           // ADEA
            cpu.Slot(x).Movement = 0x01;                                       // ADED
            cpu.Slot(x).XHigh++;                                               // ADF4
            cpu.Slot(x).XLow = 0x80;                                           // ADF7
        }

        /// <summary>Far $1C = 06:BDDF: player 0 (AA19, 802D and its handler, EB8C, AAC8), then the ball (AB0B, 8C9D
        /// and its handler, AB52, EB8C). A movement without a Core port throws.</summary>
        internal static void Kick(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x1C);
            const int player = 0, ball = 0x0C;
            ClassicActionTransition.ApplyPending(ram, player, rom);             // BDE1 JSR AA19
            byte lo = scratch[0x2C], hi = scratch[0x2D];
            ushort handler = ClassicActionTransition.ResolveHandler(ram, player, rom);
            scratch[0x2C] = lo; scratch[0x2D] = hi;
            if (!ClassicPlayerMovementTable.TryGet(handler, cpu.Slot(player).Movement & 0x7F, out var move))
                throw new NotSupportedException($"Player movement ${cpu.Slot(player).Movement:X2} (handler ${handler:X4}) has no Core port.");
            ClassicActionTransition.ResolveHandler(ram, player, rom);           // BDE4 JSR 802D
            move!(ram, player, rom);
            ClassicSpriteOrder.Append(ram, player, rom);                        // BDE7 JSR EB8C
            ClassicActionTransition.UpdateState(ram, player, rom);              // BDEA JSR AAC8

            ClassicActionTransition.ApplyBallRequestWithWeather(ram, ball, rom);   // BDEF JSR AB0B
            lo = scratch[0x2C]; hi = scratch[0x2D];
            handler = ClassicBallPass.ResolveHandler(ram, ball, rom);
            scratch[0x2C] = lo; scratch[0x2D] = hi;
            if (!ClassicBallMovementTable.TryGet(handler, cpu.Slot(ball).Movement & 0x7F, out var roll))
                throw new NotSupportedException($"Ball movement ${cpu.Slot(ball).Movement:X2} (handler ${handler:X4}) has no Core port.");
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
