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
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int script = ram[0x5C];
            if ((script & 0x40) == 0) return;
            int status;
            if ((script & 0x20) != 0)
            {
                // Online the whistle and the ensuing formation must name the same restart.
                status = ClassicStepState.Current?.Rules?.Netplay == true && ram[0x55B] != ClassicKickoffSetup.PenaltyRestart ? 0x85 : 0x84;
            }
            else if ((script & 0x0F) == 0)
            {
                ram[0x3AD] = 0x8C;
                ram[0x1C] = 0;
                ram[0x52A] = ram[0x52B] = 0;
                int y;
                if (ram[0x52F] == ram[0x52E]) { ram[0x1C]++; y = 1; }
                else y = ram[0x52F] >= ram[0x52E] ? 1 : 0;
                ram[0x52A + y] = 1;
                if (ClassicMatchFlow.HalfContinues(ram)) { ToSubScreen3(ram); return; }
                status = 0x82 + ram[0x1C];
                if (ram[0x1C] != 0 && ClassicStepState.Current?.Rules is { Penalties: false })
                {
                    status = 0x82;                                              // a draw is the end of the match (E13.d): nobody celebrates
                    ram[0x52B] = 0;
                }
            }
            else if ((script & 0x02) != 0) status = 0x81;
            else
            {
                if ((ram[0x57] & 0x20) != 0) { ram[0x59] = 3; return; }
                ram[0x59] = 6;
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x29);
                SetPieceSetup(ram, rom);
                ClassicStepState.Current?.Facts?.Add(new MatchFact((script & 4) != 0 ? MatchAction.ThrowIn :
                    ram[0x4D6] >= 10 ? MatchAction.GoalKick : MatchAction.Corner, ram[0x4D6],
                    Flow.CornerGuard.Corner(ram).Top ? 0 : 1, other: ram[0x68B]));
                if (ClassicStepState.Current?.Humans is { } humans) Flow.HumanSetPiece.Take(ram, humans);   // E6.e: the AI takes it
                if (ClassicStepState.Current is { Rules: { } })
                {
                    Flow.HumanSetPiece.KeepersStay(ram);                                                    // E25.g: the keepers stay the humans'
                    Flow.CornerGuard.Apply(ram);                                                            // E25.j: out of the corner's pocket
                }
                return;
            }

            // C8FB
            ram[0x5F8] = (byte)status;
            ram[0x5F9] = 0;
            ram[0x5AD] = 0x0F;
            ClassicSpritePalette.BuildBuffer(ram, rom);
            ram[0x6D9] = 0x3F;
            ToSubScreen3(ram);
        }

        private static void ToSubScreen3(Span<byte> ram)
        {
            ram[0x59] = 3;
            ram[0x5E2] = 0;
        }

        /// <summary>Far $29 = 01:BE88. The far-call wrapper's RAM effects are applied by the caller.</summary>
        public static void SetPieceSetup(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            ram[0x65A] |= 0x80;
            ram[0x65B] |= 0x80;
            int c = (ram[0x5C] >> 1) & 0x04;
            if (ram[0x333] >= 0x02) c |= 0x02;
            if (ram[0x36C] != 0 || ram[0x359] >= 0xC0) c++;
            ram[0x1C] = (byte)c;

            int previous = ram[0x4D6];
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x2A);
            if ((ram[0x486 + previous] & 0x40) != 0) ClassicBallCarry.Release(ram);  // 9FDA -> 9FE0
            ram[0x68B] = ram[0x4D6];
            int side = (ram[0x4D6] & 1) ^ 1;
            ram[0x4D6] = (byte)side;
            int y = ((ram[0x1C] << 1) | side) & 0xFF;
            ram[0x4D6] = (byte)(Bank01(rom, 0xBF7E + y) | side);

            if ((ram[0x5C] & 0x04) == 0)
            {
                ram[0x1C] = (byte)(((ram[0x1C] << 1) & 0xFF) | (ram[0x4D6] & 1));
                y = (ram[0x1C] & 0x07) << 2;
                ram[0x517] = Bank01(rom, 0xBF8E + y);
                ram[0x518] = Bank01(rom, 0xBF8F + y);
                ram[0x519] = Bank01(rom, 0xBF90 + y);
                ram[0x51A] = Bank01(rom, 0xBF91 + y);
            }
            else
            {
                y = ram[0x51A] != 0 ? 2 : 0;
                ram[0x519] = Bank01(rom, 0xBFAE + y);
                ram[0x51A] = Bank01(rom, 0xBFAF + y);
                int x = ram[0x517] | ram[0x518] << 8;
                if (ram[0x518] == 0) x += 0x10;
                else if (ram[0x518] == 0x03) x -= 0x10;
                ram[0x517] = (byte)x;
                ram[0x518] = (byte)(x >> 8);
            }

            // BF56
            ram[0x492] = 0;
            ram[0x68A] = 0;
            ram[0x3AD] = 0x8C;
            ram[0x5FD] = 0;
            if ((ram[0x466] & 0x7F) == 0x01) ram[0x13F] = 0x60;
            else ram[0x466] = 0;
        }

        private static byte Bank01(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(1, (ushort)address));
    }
}
