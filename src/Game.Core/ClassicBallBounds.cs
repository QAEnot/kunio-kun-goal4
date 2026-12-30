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

        /// <summary>06:B8C5.</summary>
        public static void Run(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int x = objectIndex;
            ClassicFieldMotion.FindBounds(ram, x, rom);
            if (cpu.Scratch[0x1C] == 0) { cpu.Transparent = 0xFF; return; }       // BA2B
            if (cpu.Scratch[0x1C] == 1) { MarkInside(ram, x, rom); return; }        // B9F5
            if ((cpu.MatchFlags & 0x0C) != 0 && (cpu.Mode & 0x20) == 0) return;

            GoalBox(ram, x, rom);                                            // B8E5: BAB6
            int c = cpu.Scratch[0x1C];
            if (c == 0) { ReturnFromBox(ram, x, rom); return; }

            if ((c & 0x80) != 0)
            {
                // B965
                int t = cpu.Transparent;
                if (t != 0)
                {
                    if ((t & 0x80) == 0) { MarkOutside(ram, x, rom); return; } // B9BB
                    // B96F
                    if ((cpu.Slot(x).VelocityXHigh | cpu.Slot(x).VelocityXLow) == 0) return;
                    ClassicSoundEffects.Request(ram, 0x27, rom);
                    ClassicStepState.Current?.Facts?.Add(new MatchFact(MatchAction.Frame, cpu.LastOwner));
                    Deflect(ram, x, rom);
                    ClassicShot.ClampSpeed(ram, x, rom);
                    cpu.Ball.ActionTimer = 0;
                    cpu.ShotPhase = 0;
                    cpu.SpecialShot = 0x80;
                    ClassicFieldMotion.FindBounds(ram, x, rom);
                    ClassicFieldMotion.ApplyBounds(ram, x);
                    return;
                }
            }
            else if (cpu.Transparent != 0)
            {
                MarkOutside(ram, x, rom);                                    // B9BB
                return;
            }

            // B8F6
            Clamp(ram, x);
            Goal(ram, x, rom);
            if (cpu.Ball.Health != 0)
            {
                GoalFlagTimed(ram);                                          // BCC8
                ClassicSoundEffects.Request(ram, 0x27, rom);
                cpu.SettleTimer = (byte)((cpu.Ball.ActionTimer >> 1) & 0x1F);
                cpu.Ball.Health = 0;
                cpu.ShotPhase = 0;
            }

            if (cpu.Ball.ActionTimer != 0 && cpu.Slot(x).VelocityZHigh != 0)
            {
                PostHit(ram, rom);                                           // BD2B
                return;
            }

            GoalFlag(ram);                                                   // BCD9
            if (cpu.SettleTimer != 0) { Settle(ram, x, rom); return; }
            Reflect(ram, x);
            ClassicShot.ClampSpeed(ram, x, rom);
            ClassicBallMotion.ResetPower(ram);
            // B93B: Y after A187 is 0..6, so the loop halves X velocity exactly once.
            int vx = cpu.Slot(x).VelocityXHigh;
            cpu.Slot(x).VelocityXHigh = (byte)((vx >> 1) | (vx & 0x80));
            cpu.Slot(x).VelocityXLow = (byte)((cpu.Slot(x).VelocityXLow >> 1) | ((vx & 1) << 7));
            ReturnFromBox(ram, x, rom);                                      // falls into B94A
        }

        // B94A: with $050E positive, its bits replace $1C for the clamp/reflect and the goal check.
        private static void ReturnFromBox(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int t = cpu.Transparent;
            if (t == 0 || (t & 0x80) != 0) { Settle(ram, x, rom); return; }
            cpu.Scratch[0x1C] = (byte)t;
            Clamp(ram, x);
            Reflect(ram, x);
            ClassicShot.ClampSpeed(ram, x, rom);
            ClassicBallMotion.ResetPower(ram);
            Goal(ram, x, rom);
        }

        // B998
        private static void Settle(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x1C] = 0;
            bool airborne = (cpu.Ball.StateFlags & 0x80) != 0 && (cpu.Slot(x).ZLow | cpu.Slot(x).ZHigh) != 0;
            if (!airborne)
            {
                if ((cpu.MatchFlags & 0x02) != 0) return;
                Goal(ram, x, rom);
            }

            cpu.Transparent = cpu.Scratch[0x1C];
        }

        // B9BB
        private static void MarkOutside(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.MatchFlags & 0x40) == 0 && cpu.Transparent == 0xFF)
            {
                SetScript(ram, rom, 0);
                ClassicSoundEffects.Request(ram, 0x2D, rom);
                RecordPosition(ram, x);
            }

            cpu.Transparent = (byte)(cpu.Scratch[0x1C] & 0x7F);
        }

        // B9F5
        private static void MarkInside(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.MatchFlags & 0x40) == 0 && (cpu.Transparent & 0x80) != 0)
            {
                SetScript(ram, rom, 1);
                ClassicSoundEffects.Request(ram, 0x2D, rom);
                RecordPosition(ram, x);
            }

            cpu.Transparent = cpu.Scratch[0x1C];
        }

        private static void RecordPosition(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            cpu.SenderXLow = cpu.Slot(x).XLow;
            cpu.SenderXHigh = cpu.Slot(x).XHigh;
            cpu.SenderYLow = cpu.Slot(x).YLow;
            cpu.SenderYHigh = cpu.Slot(x).YHigh;
        }

        /// <summary>06:BA31: the goal.</summary>
        public static void Goal(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.MatchFlags & 0x40) != 0 || (cpu.Ball.StateFlags & 0x40) != 0) return;
            cpu.Ball.Animation = 0;
            if ((cpu.WeatherEffect & 0x7F) == 0x01) cpu.WeatherTimer = 0x60;             // stack-page byte, as in the ROM
            else cpu.WeatherEffect = 0;
            if ((cpu.MatchFlags & 0x40) != 0) return;
            SetScript(ram, rom, 2);

            int team;
            if ((cpu.Mode & 0x20) != 0)
            {
                team = cpu.ShootoutCounter & 0x01;
                if (cpu.Slot(x).XHigh == 0) return;
            }
            else team = cpu.Slot(x).XHigh == 0 ? 1 : 0;
            ClassicStepState.Current?.Facts?.Add(new MatchFact(MatchAction.Goal, cpu.LastOwner, team));
            if (ClassicStepState.Current is { ReplayEnabled: true } state)
                state.Replay.Goal(ram, state.Humans);

            cpu.Team(team).SideFlags = 1;
            int score = (cpu.Team(team).Score + 1) & 0xFF;
            cpu.Team(team).Score = (byte)score;
            if ((score & 0x0F) >= 0x0A)
            {
                score = ((cpu.Team(team).Score & 0xF0) + 0x10) & 0xFF;
                cpu.Team(team).Score = (byte)score;
                if (score >= 0xA0) cpu.Team(team).Score = 0x99;
            }

            AddHp(ram, ((team ^ 1) | 0x0A), 0x14);
            ClassicSoundEffects.Request(ram, 0x2E, rom);
        }

        /// <summary>06:9EB5: HP of object Y += A, saturating at $FF.</summary>
        public static void AddHp(Span<byte> ram, int y, int amount)
        {
            var cpu = ClassicImage.From(ram);
            int hp = cpu.Slot(y).Health + amount;
            cpu.Slot(y).Health = (byte)(hp > 0xFF ? 0xFF : hp);
        }

        // BD55
        private static void SetScript(Span<byte> ram, ClassicPrgRom rom, int y)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.MatchFlags & 0x40) != 0) return;
            cpu.MatchFlags = (byte)((cpu.MatchFlags & 0x80) | Bank06(rom, 0xBD67 + y));
        }

        // BAB6
        private static void GoalBox(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x1C] = 0;
            int px = cpu.Slot(x).X;
            int py = cpu.Slot(x).Y;
            int pz = cpu.Slot(x).Z;

            cpu.Scratch[0x2E] = Bank06(rom, 0xBB89);
            if (Word(rom, 0xBB89) >= px) cpu.Scratch[0x1C]++;
            else
            {
                cpu.Scratch[0x2E] = Bank06(rom, 0xBB8B);
                if (Word(rom, 0xBB8B) < px) cpu.Scratch[0x1C]++;
            }

            // BAE1
            bool zOnly = false;
            cpu.ScratchWord(0x30).Write(Word(rom, 0xBB8D));
            if (Word(rom, 0xBB8D) >= py)
            {
                // BB20
                int d = Word(rom, 0xBB8F) - py;
                cpu.Scratch[0x20] = (byte)d;
                if (d < 0) cpu.Scratch[0x1C] |= 0x80;                                // BCC BB44
            }
            else
            {
                cpu.ScratchWord(0x30).Write(Word(rom, 0xBB91));
                if (Word(rom, 0xBB91) < py)
                {
                    // BB33
                    int d = Word(rom, 0xBB93) - py;
                    cpu.Scratch[0x20] = (byte)d;
                    if (d >= 0) cpu.Scratch[0x1C] |= 0x80;                           // BCS falls into BB44
                }
                else
                {
                    zOnly = true;
                    if (cpu.Slot(x).YLow >= 0xC0) cpu.Scratch[0x30]++;
                    else cpu.ScratchWord(0x30).Write(Word(rom, 0xBB8D));
                }
            }

            if (!zOnly) cpu.Scratch[0x1C] |= 0x02;                                   // BB4A

            // BB50
            cpu.ScratchWord(0x32).Write(Word(rom, 0xBB95));
            if (!NegativeHigh(Word(rom, 0xBB95) - pz)) return;
            if (!NegativeHigh(Word(rom, 0xBB97) - pz) && cpu.Scratch[0x1C] == 0)
            {
                cpu.Scratch[0x1C] = 0x84;
                return;
            }

            cpu.Scratch[0x1C] = (byte)((cpu.Scratch[0x1C] & 0x7F) | 0x04);                   // BB80
        }

        // BB99
        private static void Clamp(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            int c = cpu.Scratch[0x1C];
            if ((c & 1) != 0) { cpu.Slot(x).XLow = cpu.Scratch[0x2E]; cpu.Slot(x).XHigh = cpu.Scratch[0x2F]; }
            if ((c & 2) != 0) { cpu.Slot(x).YLow = cpu.Scratch[0x30]; cpu.Slot(x).YHigh = cpu.Scratch[0x31]; }
            if ((c & 4) != 0) { cpu.Slot(x).ZLow = cpu.Scratch[0x32]; cpu.Slot(x).ZHigh = cpu.Scratch[0x33]; }
        }

        // BBCA
        private static void Deflect(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.Ball.ActionTimer == 0) { NegateX(ram, x); return; }
            cpu.Ball.ActionTimer = 0;
            cpu.ShotPhase = 0;
            int y;
            if ((cpu.Scratch[0x1C] & 0x02) == 0)
            {
                y = cpu.Slot(x).ZLow & 0x0E;
                cpu.Slot(x).VelocityZWord.Add(Word(rom, 0xBC3C + y));
            }
            else
            {
                y = ((-(cpu.Scratch[0x1C] & 0x02)) & 0xFF) & 0x0E;                   // always $0E
                cpu.Slot(x).VelocityYWord.Add(Word(rom, 0xBC4C + y));
            }

            // BC1A
            y >>= 1;
            int entry = Bank06(rom, 0xBC5C + y);
            if ((entry & 0x80) != 0) NegateX(ram, x);
            for (int n = entry & 0x7F; n > 0; n--)
            {
                int hi = cpu.Slot(x).VelocityXHigh;
                cpu.Slot(x).VelocityXHigh = (byte)((hi >> 1) | (hi & 0x80));
                cpu.Slot(x).VelocityXLow = (byte)((cpu.Slot(x).VelocityXLow >> 1) | ((hi & 1) << 7));
            }
        }

        // BC64
        private static void Reflect(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            int c = cpu.Scratch[0x1C];
            cpu.Scratch[0x1D] = (byte)(c >> 3);
            if ((c & 1) != 0) NegateX(ram, x);
            if ((c & 2) != 0) cpu.Slot(x).VelocityYWord.Negate();
            if ((c & 4) != 0) cpu.Slot(x).VelocityZWord.Negate();
        }

        // BC7E
        private static void NegateX(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(x).VelocityXWord.Negate();
            cpu.Slot(x).Facing ^= 0x80;
        }

        // BCF6: $1D = $80 / $00 near the left / right goal when the camera follows the ball, else $FF.
        private static void CameraGoalSide(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            int a = 0xFF;
            if ((cpu.CameraTarget & 0x0F) == 0x0C)
            {
                if (cpu.SettleTimer != 0) cpu.SettleTimer--;
                if (cpu.Camera.ScrollXHigh == 0) { if (cpu.Camera.ScrollXLow < 0x48) a = 0x80; }
                else if (cpu.Camera.ScrollXHigh == 0x02 && cpu.Camera.ScrollXLow >= 0xB8) a = 0x00;
            }

            cpu.Scratch[0x1D] = (byte)a;
        }

        // BCC8
        private static void GoalFlagTimed(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            CameraGoalSide(ram);
            if ((cpu.Scratch[0x1D] & 0x40) != 0 || cpu.SettleTimer == 0) return;
            cpu.Scratch[0x1D]++;
            StoreGoalFlag(ram);
        }

        // BCD9
        private static void GoalFlag(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            CameraGoalSide(ram);
            if ((cpu.Scratch[0x1D] & 0x40) != 0) return;
            if ((cpu.Scratch[0x1C] & 0x01) != 0 && cpu.SettleTimer != 0) return;
            StoreGoalFlag(ram);
        }

        // BCEB
        private static void StoreGoalFlag(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.Ball.Visibility == 0) return;
            cpu.GoalFlag = cpu.Scratch[0x1D];
        }

        // BD2B
        private static void PostHit(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            CameraGoalSide(ram);
            int side = cpu.Scratch[0x1D];
            if ((side & 0x40) != 0) return;
            int y = (side & 0x80) != 0 ? 0 : 1;
            ClassicSoundEffects.Request(ram, 0x27, rom);
            cpu.Scratch[0x1D] = (byte)(cpu.Scratch[0x1D] | 0x02);
            cpu.WeatherEffect = Bank06(rom, 0xBD53 + y);
            cpu.GoalFlag = cpu.Scratch[0x1D];
            cpu.Transparent = 1;
        }

        private static bool NegativeHigh(int difference) => ((difference >> 8) & 0x80) != 0;

        private static int Word(ClassicPrgRom rom, int address) => Bank06(rom, address) | Bank06(rom, address + 1) << 8;

        private static byte Bank06(ClassicPrgRom rom, int address) => ClassicCpuSpace.Bank06(rom, address);
    }
}
