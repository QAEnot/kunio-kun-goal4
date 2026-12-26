using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Ball against the field edge and the goal frame, and the goal itself: literal port of
    /// 06:B8C5 (object step, X = ball) with its helpers in bank 06:
    /// <list type="bullet">
    /// <item><c>BAB6</c> classifies the ball against the goal box (tables 06:BB89..BB98) into
    /// $1C bits 0/1/2 (outside in X/Y/Z, with the clamp values in $2E/$30..$31/$32..$33) and
    /// bit 7; <c>BB99</c> applies the clamps; <c>BC64</c> reflects velocities by those bits;
    /// <c>BBCA</c> deflects a shot (velocity tables 06:BC3C/BC4C/BC5C).</item>
    /// <item><c>BA31</c> is the goal: ball animation and weather reset, field state via
    /// <c>BD55</c>, team flag $052A+team, BCD score $052E+team (capped at $99), +$14 HP for
    /// the conceding team's keeper slot (<c>9EB5</c>) and sound $2E.</item>
    /// <item><c>BCF6/BCC8/BCD9/BD2B</c> set the goal flag $05F5 from the camera object and
    /// position; <c>B9BB/B9F5</c> record the ball position in $0517..$051A when the
    /// transparent-ball flag $050E changes, with sound $2D.</item>
    /// </list>
    /// The team scoring is decided by the ball's X high byte (or by $05CC in the $57 bit 5
    /// mode), not by a separate goal-line test. Gameplay meaning of $050E, $0523 and $05F5
    /// beyond these data flows is not established. Scratch $1C/$1D/$20/$2E..$33 are part of
    /// the contract; $2F is used but never written by BAB6 (kept literally).
    /// </summary>
    public static class ClassicBallBounds
    {
        private const int XLo = 0x314, XHi = 0x327, YLo = 0x34D, YHi = 0x360, ZLo = 0x386, ZHi = 0x399;
        private const int VxLo = 0x3E8, VxHi = 0x3F6, VyLo = 0x404, VyHi = 0x412, VzLo = 0x420, VzHi = 0x42E;
        private const int Transparent = 0x50E;
        private const int ShotTimer = 0x4C9;

        /// <summary>06:B8C5.</summary>
        public static void Run(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int x = objectIndex;
            ClassicFieldMotion.FindBounds(ram, x, rom);
            if (ram[0x1C] == 0) { ram[Transparent] = 0xFF; return; }       // BA2B
            if (ram[0x1C] == 1) { MarkInside(ram, x, rom); return; }        // B9F5
            if ((ram[0x5C] & 0x0C) != 0 && (ram[0x57] & 0x20) == 0) return;

            GoalBox(ram, x, rom);                                            // B8E5: BAB6
            int c = ram[0x1C];
            if (c == 0) { ReturnFromBox(ram, x, rom); return; }

            if ((c & 0x80) != 0)
            {
                // B965
                int t = ram[Transparent];
                if (t != 0)
                {
                    if ((t & 0x80) == 0) { MarkOutside(ram, x, rom); return; } // B9BB
                    // B96F
                    if ((ram[VxHi + x] | ram[VxLo + x]) == 0) return;
                    ClassicSoundEffects.Request(ram, 0x27, rom);
                    ClassicStepState.Current?.Facts?.Add(new MatchFact(MatchAction.Frame, ram[0x4D6]));
                    Deflect(ram, x, rom);
                    ClassicShot.ClampSpeed(ram, x, rom);
                    ram[ShotTimer] = 0;
                    ram[0x510] = 0;
                    ram[0x50F] = 0x80;
                    ClassicFieldMotion.FindBounds(ram, x, rom);
                    ClassicFieldMotion.ApplyBounds(ram, x);
                    return;
                }
            }
            else if (ram[Transparent] != 0)
            {
                MarkOutside(ram, x, rom);                                    // B9BB
                return;
            }

            // B8F6
            Clamp(ram, x);
            Goal(ram, x, rom);
            if (ram[0x4F0] != 0)
            {
                GoalFlagTimed(ram);                                          // BCC8
                ClassicSoundEffects.Request(ram, 0x27, rom);
                ram[0x523] = (byte)((ram[ShotTimer] >> 1) & 0x1F);
                ram[0x4F0] = 0;
                ram[0x510] = 0;
            }

            if (ram[ShotTimer] != 0 && ram[VzHi + x] != 0)
            {
                PostHit(ram, rom);                                           // BD2B
                return;
            }

            GoalFlag(ram);                                                   // BCD9
            if (ram[0x523] != 0) { Settle(ram, x, rom); return; }
            Reflect(ram, x);
            ClassicShot.ClampSpeed(ram, x, rom);
            ClassicBallMotion.ResetPower(ram);
            // B93B: Y after A187 is 0..6, so the loop halves X velocity exactly once.
            int vx = ram[VxHi + x];
            ram[VxHi + x] = (byte)((vx >> 1) | (vx & 0x80));
            ram[VxLo + x] = (byte)((ram[VxLo + x] >> 1) | ((vx & 1) << 7));
            ReturnFromBox(ram, x, rom);                                      // falls into B94A
        }

        // B94A: with $050E positive, its bits replace $1C for the clamp/reflect and the goal check.
        private static void ReturnFromBox(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int t = ram[Transparent];
            if (t == 0 || (t & 0x80) != 0) { Settle(ram, x, rom); return; }
            ram[0x1C] = (byte)t;
            Clamp(ram, x);
            Reflect(ram, x);
            ClassicShot.ClampSpeed(ram, x, rom);
            ClassicBallMotion.ResetPower(ram);
            Goal(ram, x, rom);
        }

        // B998
        private static void Settle(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ram[0x1C] = 0;
            bool airborne = (ram[0x492] & 0x80) != 0 && (ram[ZLo + x] | ram[ZHi + x]) != 0;
            if (!airborne)
            {
                if ((ram[0x5C] & 0x02) != 0) return;
                Goal(ram, x, rom);
            }

            ram[Transparent] = ram[0x1C];
        }

        // B9BB
        private static void MarkOutside(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if ((ram[0x5C] & 0x40) == 0 && ram[Transparent] == 0xFF)
            {
                SetScript(ram, rom, 0);
                ClassicSoundEffects.Request(ram, 0x2D, rom);
                RecordPosition(ram, x);
            }

            ram[Transparent] = (byte)(ram[0x1C] & 0x7F);
        }

        // B9F5
        private static void MarkInside(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if ((ram[0x5C] & 0x40) == 0 && (ram[Transparent] & 0x80) != 0)
            {
                SetScript(ram, rom, 1);
                ClassicSoundEffects.Request(ram, 0x2D, rom);
                RecordPosition(ram, x);
            }

            ram[Transparent] = ram[0x1C];
        }

        private static void RecordPosition(Span<byte> ram, int x)
        {
            ram[0x517] = ram[XLo + x];
            ram[0x518] = ram[XHi + x];
            ram[0x519] = ram[YLo + x];
            ram[0x51A] = ram[YHi + x];
        }

        /// <summary>06:BA31: the goal.</summary>
        public static void Goal(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if ((ram[0x5C] & 0x40) != 0 || (ram[0x492] & 0x40) != 0) return;
            ram[0x80] = 0;
            if ((ram[0x466] & 0x7F) == 0x01) ram[0x13F] = 0x60;             // stack-page byte, as in the ROM
            else ram[0x466] = 0;
            if ((ram[0x5C] & 0x40) != 0) return;
            SetScript(ram, rom, 2);

            int team;
            if ((ram[0x57] & 0x20) != 0)
            {
                team = ram[0x5CC] & 0x01;
                if (ram[XHi + x] == 0) return;
            }
            else team = ram[XHi + x] == 0 ? 1 : 0;
            ClassicStepState.Current?.Facts?.Add(new MatchFact(MatchAction.Goal, ram[0x4D6], team));
            if (ClassicStepState.Current is { ReplayEnabled: true } state)
                state.Replay.Goal(ram, state.Humans);

            ram[0x52A + team] = 1;
            int score = (ram[0x52E + team] + 1) & 0xFF;
            ram[0x52E + team] = (byte)score;
            if ((score & 0x0F) >= 0x0A)
            {
                score = ((ram[0x52E + team] & 0xF0) + 0x10) & 0xFF;
                ram[0x52E + team] = (byte)score;
                if (score >= 0xA0) ram[0x52E + team] = 0x99;
            }

            AddHp(ram, ((team ^ 1) | 0x0A), 0x14);
            ClassicSoundEffects.Request(ram, 0x2E, rom);
        }

        /// <summary>06:9EB5: HP of object Y += A, saturating at $FF.</summary>
        public static void AddHp(Span<byte> ram, int y, int amount)
        {
            int hp = ram[0x4E4 + y] + amount;
            ram[0x4E4 + y] = (byte)(hp > 0xFF ? 0xFF : hp);
        }

        // BD55
        private static void SetScript(Span<byte> ram, ClassicPrgRom rom, int y)
        {
            if ((ram[0x5C] & 0x40) != 0) return;
            ram[0x5C] = (byte)((ram[0x5C] & 0x80) | Bank06(rom, 0xBD67 + y));
        }

        // BAB6
        private static void GoalBox(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ram[0x1C] = 0;
            int px = ram[XLo + x] | ram[XHi + x] << 8;
            int py = ram[YLo + x] | ram[YHi + x] << 8;
            int pz = ram[ZLo + x] | ram[ZHi + x] << 8;

            ram[0x2E] = Bank06(rom, 0xBB89);
            if (Word(rom, 0xBB89) >= px) ram[0x1C]++;
            else
            {
                ram[0x2E] = Bank06(rom, 0xBB8B);
                if (Word(rom, 0xBB8B) < px) ram[0x1C]++;
            }

            // BAE1
            bool zOnly = false;
            SetWord(ram, 0x30, Word(rom, 0xBB8D));
            if (Word(rom, 0xBB8D) >= py)
            {
                // BB20
                int d = Word(rom, 0xBB8F) - py;
                ram[0x20] = (byte)d;
                if (d < 0) ram[0x1C] |= 0x80;                                // BCC BB44
            }
            else
            {
                SetWord(ram, 0x30, Word(rom, 0xBB91));
                if (Word(rom, 0xBB91) < py)
                {
                    // BB33
                    int d = Word(rom, 0xBB93) - py;
                    ram[0x20] = (byte)d;
                    if (d >= 0) ram[0x1C] |= 0x80;                           // BCS falls into BB44
                }
                else
                {
                    zOnly = true;
                    if (ram[YLo + x] >= 0xC0) ram[0x30]++;
                    else SetWord(ram, 0x30, Word(rom, 0xBB8D));
                }
            }

            if (!zOnly) ram[0x1C] |= 0x02;                                   // BB4A

            // BB50
            SetWord(ram, 0x32, Word(rom, 0xBB95));
            if (!NegativeHigh(Word(rom, 0xBB95) - pz)) return;
            if (!NegativeHigh(Word(rom, 0xBB97) - pz) && ram[0x1C] == 0)
            {
                ram[0x1C] = 0x84;
                return;
            }

            ram[0x1C] = (byte)((ram[0x1C] & 0x7F) | 0x04);                   // BB80
        }

        // BB99
        private static void Clamp(Span<byte> ram, int x)
        {
            int c = ram[0x1C];
            if ((c & 1) != 0) { ram[XLo + x] = ram[0x2E]; ram[XHi + x] = ram[0x2F]; }
            if ((c & 2) != 0) { ram[YLo + x] = ram[0x30]; ram[YHi + x] = ram[0x31]; }
            if ((c & 4) != 0) { ram[ZLo + x] = ram[0x32]; ram[ZHi + x] = ram[0x33]; }
        }

        // BBCA
        private static void Deflect(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if (ram[ShotTimer] == 0) { NegateX(ram, x); return; }
            ram[ShotTimer] = 0;
            ram[0x510] = 0;
            int y;
            if ((ram[0x1C] & 0x02) == 0)
            {
                y = ram[ZLo + x] & 0x0E;
                AddWord(ram, VzLo + x, VzHi + x, Word(rom, 0xBC3C + y));
            }
            else
            {
                y = ((-(ram[0x1C] & 0x02)) & 0xFF) & 0x0E;                   // always $0E
                AddWord(ram, VyLo + x, VyHi + x, Word(rom, 0xBC4C + y));
            }

            // BC1A
            y >>= 1;
            int entry = Bank06(rom, 0xBC5C + y);
            if ((entry & 0x80) != 0) NegateX(ram, x);
            for (int n = entry & 0x7F; n > 0; n--)
            {
                int hi = ram[VxHi + x];
                ram[VxHi + x] = (byte)((hi >> 1) | (hi & 0x80));
                ram[VxLo + x] = (byte)((ram[VxLo + x] >> 1) | ((hi & 1) << 7));
            }
        }

        // BC64
        private static void Reflect(Span<byte> ram, int x)
        {
            int c = ram[0x1C];
            ram[0x1D] = (byte)(c >> 3);
            if ((c & 1) != 0) NegateX(ram, x);
            if ((c & 2) != 0) Negate(ram, VyLo + x, VyHi + x);
            if ((c & 4) != 0) Negate(ram, VzLo + x, VzHi + x);
        }

        // BC7E
        private static void NegateX(Span<byte> ram, int x)
        {
            Negate(ram, VxLo + x, VxHi + x);
            ram[0x4A3 + x] ^= 0x80;
        }

        private static void Negate(Span<byte> ram, int lo, int hi)
        {
            int v = (-(ram[lo] | ram[hi] << 8)) & 0xFFFF;
            ram[lo] = (byte)v;
            ram[hi] = (byte)(v >> 8);
        }

        // BCF6: $1D = $80 / $00 near the left / right goal when the camera follows the ball, else $FF.
        private static void CameraGoalSide(Span<byte> ram)
        {
            int a = 0xFF;
            if ((ram[0x3AD] & 0x0F) == 0x0C)
            {
                if (ram[0x523] != 0) ram[0x523]--;
                if (ram[0xED] == 0) { if (ram[0xEC] < 0x48) a = 0x80; }
                else if (ram[0xED] == 0x02 && ram[0xEC] >= 0xB8) a = 0x00;
            }

            ram[0x1D] = (byte)a;
        }

        // BCC8
        private static void GoalFlagTimed(Span<byte> ram)
        {
            CameraGoalSide(ram);
            if ((ram[0x1D] & 0x40) != 0 || ram[0x523] == 0) return;
            ram[0x1D]++;
            StoreGoalFlag(ram);
        }

        // BCD9
        private static void GoalFlag(Span<byte> ram)
        {
            CameraGoalSide(ram);
            if ((ram[0x1D] & 0x40) != 0) return;
            if ((ram[0x1C] & 0x01) != 0 && ram[0x523] != 0) return;
            StoreGoalFlag(ram);
        }

        // BCEB
        private static void StoreGoalFlag(Span<byte> ram)
        {
            if (ram[0xE5] == 0) return;
            ram[0x5F5] = ram[0x1D];
        }

        // BD2B
        private static void PostHit(Span<byte> ram, ClassicPrgRom rom)
        {
            CameraGoalSide(ram);
            int side = ram[0x1D];
            if ((side & 0x40) != 0) return;
            int y = (side & 0x80) != 0 ? 0 : 1;
            ClassicSoundEffects.Request(ram, 0x27, rom);
            ram[0x1D] = (byte)(ram[0x1D] | 0x02);
            ram[0x466] = Bank06(rom, 0xBD53 + y);
            ram[0x5F5] = ram[0x1D];
            ram[Transparent] = 1;
        }

        private static bool NegativeHigh(int difference) => ((difference >> 8) & 0x80) != 0;

        private static void AddWord(Span<byte> ram, int lo, int hi, int value)
        {
            int v = (ram[lo] | ram[hi] << 8) + value;
            ram[lo] = (byte)v;
            ram[hi] = (byte)(v >> 8);
        }

        private static void SetWord(Span<byte> ram, int low, int value)
        {
            ram[low] = (byte)value;
            ram[low + 1] = (byte)(value >> 8);
        }

        private static int Word(ClassicPrgRom rom, int address) => Bank06(rom, address) | Bank06(rom, address + 1) << 8;

        private static byte Bank06(ClassicPrgRom rom, int address) => ClassicCpuSpace.Bank06(rom, address);
    }
}
