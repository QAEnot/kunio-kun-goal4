using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Field events while $5C bit 6 is set, literal ports:
    /// <list type="bullet">
    /// <item><c>07:C89C</c> (play sub-screen): $5C bit 5 → status bar $84; ($5C &amp; $0F) = 0 →
    /// goal/half-end bookkeeping (camera $8C, possession flag for the trailing or tied team,
    /// status bar $82/$83 when $0559 is set); bit 1 → status bar $81; any other value → set
    /// piece: sub-screen 6 and far $29 (or sub-screen 3 in the $57 bit-5 mode). Status-bar paths
    /// rebuild the palette (07:D0D5) and switch to sub-screen 3.</item>
    /// <item>far $29 = <c>01:BE88</c>: keepers' control bit 7, the ball's quadrant and $5C bit 2
    /// choose the taker from 01:BF7E and the taker position $0517..$051A from 01:BF8E (or
    /// 01:BFAE with a ±$10 X nudge), the previous owner may drop the ball (far $2A = 06:9FDA →
    /// 9FE0), then ball state, camera, wind and weather are reset.</item>
    /// </list>
    /// Only generated states verify these paths: the captures contain no goal, half end or set piece.
    /// </summary>
    public static class ClassicFieldEvents
    {
        /// <summary>07:C89C.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int script = cpu.MatchFlags;
            if ((script & 0x40) == 0) return;
            int status;
            if ((script & 0x20) != 0)
            {
                // Online the whistle and the ensuing formation must name the same restart.
                status = ClassicStepState.Current?.Rules?.Netplay == true && cpu.Restart != ClassicKickoffSetup.PenaltyRestart ? 0x85 : 0x84;
            }
            else if ((script & 0x0F) == 0)
            {
                cpu.CameraTarget = 0x8C;
                cpu.Scratch[0x1C] = 0;
                cpu.Team(0).SideFlags = cpu.Team(1).SideFlags = 0;
                int y;
                if (cpu.Team(1).Score == cpu.Team(0).Score) { cpu.Scratch[0x1C]++; y = 1; }
                else y = cpu.Team(1).Score >= cpu.Team(0).Score ? 1 : 0;
                cpu.Team(y).SideFlags = 1;
                if (ClassicMatchFlow.HalfContinues(ram)) { ToSubScreen3(ram); return; }
                status = 0x82 + cpu.Scratch[0x1C];
                if (cpu.Scratch[0x1C] != 0 && ClassicStepState.Current?.Rules is { Penalties: false })
                {
                    status = 0x82;                                              // a draw is the end of the match (E13.d): nobody celebrates
                    cpu.Team(1).SideFlags = 0;
                }
            }
            else if ((script & 0x02) != 0) status = 0x81;
            else
            {
                if ((cpu.Mode & 0x20) != 0) { cpu.Subscreen = 3; return; }
                cpu.Subscreen = 6;
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x29);
                SetPieceSetup(ram, rom);
                ClassicStepState.Current?.Facts?.Add(new MatchFact((script & 4) != 0 ? MatchAction.ThrowIn :
                    cpu.LastOwner >= 10 ? MatchAction.GoalKick : MatchAction.Corner, cpu.LastOwner,
                    Flow.CornerGuard.Corner(ram).Top ? 0 : 1, other: cpu.RestartOwner));
                if (ClassicStepState.Current?.Humans is { } humans) Flow.HumanSetPiece.Take(ram, humans);   // E6.e: the AI takes it
                if (ClassicStepState.Current is { Rules: { } })
                {
                    Flow.HumanSetPiece.KeepersStay(ram);                                                    // E25.g: the keepers stay the humans'
                    Flow.CornerGuard.Apply(ram);                                                            // E25.j: out of the corner's pocket
                }
                return;
            }

            // C8FB
            cpu.HudMode = (byte)status;
            cpu.HudReady = 0;
            cpu.BackgroundPalette(1) = 0x0F;
            ClassicSpritePalette.BuildBuffer(ram, rom);
            cpu.PaletteAddressHigh = 0x3F;
            ToSubScreen3(ram);
        }

        private static void ToSubScreen3(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Subscreen = 3;
            cpu.SceneTimer = 0;
        }

        /// <summary>Far $29 = 01:BE88. The far-call wrapper's RAM effects are applied by the caller.</summary>
        public static void SetPieceSetup(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Slot(10).Control |= 0x80;
            cpu.Slot(11).Control |= 0x80;
            int c = (cpu.MatchFlags >> 1) & 0x04;
            if (cpu.Ball.XHigh >= 0x02) c |= 0x02;
            if (cpu.Ball.YHigh != 0 || cpu.Ball.YLow >= 0xC0) c++;
            cpu.Scratch[0x1C] = (byte)c;

            int previous = cpu.LastOwner;
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x2A);
            if ((cpu.Slot(previous).StateFlags & 0x40) != 0) ClassicBallCarry.Release(ram);  // 9FDA -> 9FE0
            cpu.RestartOwner = cpu.LastOwner;
            int side = (cpu.LastOwner & 1) ^ 1;
            cpu.LastOwner = (byte)side;
            int y = ((cpu.Scratch[0x1C] << 1) | side) & 0xFF;
            cpu.LastOwner = (byte)(Bank01(rom, 0xBF7E + y) | side);
            if (ClassicStepState.Current is { } state && (state.Rules != null || state.PlayableCareer))
                cpu.LastOwner = Flow.HumanSetPiece.SelectTaker(ram, cpu.LastOwner, cpu.Assignment(side));

            if ((cpu.MatchFlags & 0x04) == 0)
            {
                cpu.Scratch[0x1C] = (byte)(((cpu.Scratch[0x1C] << 1) & 0xFF) | (cpu.LastOwner & 1));
                y = (cpu.Scratch[0x1C] & 0x07) << 2;
                cpu.SenderXLow = Bank01(rom, 0xBF8E + y);
                cpu.SenderXHigh = Bank01(rom, 0xBF8F + y);
                cpu.SenderYLow = Bank01(rom, 0xBF90 + y);
                cpu.SenderYHigh = Bank01(rom, 0xBF91 + y);
            }
            else
            {
                y = cpu.SenderYHigh != 0 ? 2 : 0;
                cpu.SenderYLow = Bank01(rom, 0xBFAE + y);
                cpu.SenderYHigh = Bank01(rom, 0xBFAF + y);
                int x = cpu.SenderXLow | cpu.SenderXHigh << 8;
                if (cpu.SenderXHigh == 0) x += 0x10;
                else if (cpu.SenderXHigh == 0x03) x -= 0x10;
                cpu.SenderXLow = (byte)x;
                cpu.SenderXHigh = (byte)(x >> 8);
            }

            // BF56
            cpu.Ball.StateFlags = 0;
            cpu.RestartTimer = 0;
            cpu.CameraTarget = 0x8C;
            cpu.WindStrength = 0;
            if ((cpu.WeatherEffect & 0x7F) == 0x01) cpu.WeatherTimer = 0x60;
            else cpu.WeatherEffect = 0;
        }

        private static byte Bank01(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(1, (ushort)address));
    }
}
