using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Literal port of the per-pad input router 04:B4C9..B726 (file 0x134D9..0x13736),
    /// called for pads 0..3 from 04:B4BE when the field state $5C bit 0 is clear.
    /// It turns one pad's buttons into an action number for the object the pad
    /// controls:
    /// <list type="number">
    /// <item>Gate: $0568+pad must be non-negative (the object index), bit 7 of
    /// $0650+object clear, and the current action $0479+object negative.</item>
    /// <item><see cref="ClassicPadGestures.Update"/> for the pad, then copies of
    /// hold/press/gesture bytes into scratch $1D..$21.</item>
    /// <item>A context 0..5 (field state, possession, keeper, team flags) selects a
    /// word in 04:B737; a state class 0..3 ($0486 bits $B0/$80/$20) selects a rule
    /// table pointer from it; rule bytes are tried in a fixed order of button
    /// conditions and the first non-negative byte becomes the action.</item>
    /// <item>If no rule matches, fixed actions $01/$1D/$20/$21/$24/$25/$27/$2A may be
    /// chosen, and the movement angle $04B0+object is set from 04:B727.</item>
    /// </list>
    /// Contract: RAM state (including scratch $1C..$21, $2C..$2F and $43).
    /// The ROM loops forever at 04:B5EB..B5F6 if rule byte 0 is negative while
    /// state bit 7 is clear and hold bits 0..1 are set; this port throws
    /// <see cref="ClassicRomHangException"/> there. With the shipped tables the
    /// path is unreachable: only state-class-1 tables (state bit 7 set) have a
    /// negative byte 0 (verified by a local-ROM test).
    /// Gameplay names of contexts, classes and action numbers are not established.
    /// </summary>
    public static class ClassicPadRouter
    {
        private const int Assignment = 0x568;
        private const int PositionControl = 0x650;
        private const int ActionNumber = 0x479;
        private const int State = 0x486;
        private const int ActionTimer = 0x4BD;
        private const int MoveNumber = 0x459;
        private const int NewAngle = 0x4B0;

        private static readonly ClassicRomAddress ContextTable = ClassicRomAddress.Source(4, 0xB737);
        private static readonly ClassicRomAddress AngleTable = ClassicRomAddress.Source(4, 0xB727);

        public static void Route(Span<byte> ram, int pad, ClassicPrgRom rom)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            ClassicRam.Validate(ram);
            if ((uint)pad >= ClassicPadGestures.PadCount) throw new ArgumentOutOfRangeException(nameof(pad));

            ram[0x43] = (byte)pad;
            int assigned = ram[Assignment + pad];
            if ((assigned & 0x80) != 0) return;                       // B4CE BMI -> B724
            int obj = assigned;
            if ((ram[PositionControl + obj] & 0x80) != 0) return;     // B4D4 BMI -> B724
            if (obj < 12 && ClassicStepState.Current is { Rules: { }, Teams: { } teams } step &&
                step.Moves.Route(ram, pad, obj, teams, rom)) return;
            Flow.T358Skills? assist = ClassicStepState.CurrentSkills;
            // E32.m: use the fresh A edge while the attack is still active, before the
            // A+B wait. A normal queued $58 cannot interrupt the higher priority $22/$23.
            if (assist != null && Flow.T358Skills.KneeFollowUp(ram, pad, obj))
            {
                ram[MoveNumber + obj] = 0x58;
                ram[ActionNumber + obj] = 0xFF;
                ram[NewAngle + obj] = rom.ReadByte(AngleTable.Offset(ram[0x04 + pad] & 0x0F));
                ClassicPadGestures.Consume(ram, pad, rom);
                return;
            }
            bool stand = assist != null && Flow.T358Skills.StandingOnBall(ram, obj);
            int queued = ram[ActionNumber + obj];
            // B4D9 normally skips this poll. The transition from landing to idle can leave an idle
            // or movement command queued for one step. Let a short tap on the ball take priority.
            if (queued < 0x80 && !(stand && (queued == 0x01 || queued == 0x20 || queued == 0x21)
                && ((ram[0x04 + pad] & 0xC0) != 0 || ram[0x574 + pad] != 0))) return;

            if (assist == null) ClassicPadGestures.Update(ram, pad, rom);   // B4E0 JSR $C07A -> $FAEE
            else
            {
                ClassicPadGestures.Update(ram, pad, rom, Flow.T358Skills.PairWindow);   // E32.g: the input assist
                assist.FollowUp(ram, pad, obj);
            }
            ram[0x1D] = ram[0x04 + pad];
            ram[0x1E] = ram[0x08 + pad];
            ram[0x1F] = ram[0x56C + pad];
            ram[0x20] = ram[0x570 + pad];
            ram[0x21] = ram[0x57C + pad];
            obj = ram[Assignment + pad];                              // B501 re-read

            int context = SelectContext(ram, obj);
            ram[0x1C] = (byte)context;                                // B578
            int y = (context << 1) & 0xFF;
            ram[0x2E] = rom.ReadByte(ContextTable.Offset(y));
            ram[0x2F] = rom.ReadByte(ContextTable.Offset(y + 1));

            // B586: state class 0..3
            int state = ram[State + obj];
            // E32.j: the first landing step still has the air flag. Use the same A/B gestures
            // and A+B rules as on subsequent steps on the ball, without changing the physics.
            if (stand) state &= 0x7F;
            ram[0x1C] = 0;
            if ((state & 0xB0) != 0)
            {
                ram[0x1C]++;
                if ((state & 0x80) == 0)
                {
                    ram[0x1C]++;
                    if (((state << 2) & 0x80) == 0) ram[0x1C]++;
                }
            }

            y = (ram[0x1C] << 1) & 0xFF;
            int classTable = ram[0x2E] | (ram[0x2F] << 8);
            ram[0x2C] = ReadMapped(ram, rom, classTable + y);
            ram[0x2D] = ReadMapped(ram, rom, classTable + ((y + 1) & 0xFF));
            int rules = ram[0x2C] | (ram[0x2D] << 8);

            int? action = stand ? assist!.OnTheBall(ram, obj) : null;
            action ??= ChooseRule(ram, rom, obj, rules, state);
            if (action is int chosen)
            {
                ram[ActionNumber + obj] = (byte)chosen;               // B721
                if (ClassicStepState.CurrentSkills is { } skills)     // E32.c: T358's JMP $BD25 instead of the store
                {
                    if (chosen == 0x31 && ram[0xD9 + obj] == 0) ram[ActionNumber + obj] = 0x11;   // E32.d: $BD2B, off screen
                    skills.Gate(ram, obj);                            // $BD45: the jump volley flag
                    ram[NewAngle + obj] = rom.ReadByte(AngleTable.Offset(ram[0x1D] & 0x0F));   // JMP $B712
                }
                if (obj >= 0x0A && IsDive(chosen) && (ram[0x1D] & 0x0C) != 0 && ClassicStepState.Current is { Rules: { } })
                    ram[NewAngle + obj] = rom.ReadByte(AngleTable.Offset(ram[0x1D] & 0x0C));   // E25.h: the dive follows up/down
                return;
            }

            // B696: no rule matched. With state bit 7 clear a fixed action may be stored (B70F).
            state = ram[State + obj];
            if ((state & 0x80) == 0 && FixedAction(ram, obj) is int fixedAction)
            {
                ram[ActionNumber + obj] = (byte)fixedAction;
            }

            // B712: movement angle from the direction bits (every no-rule path).
            ram[NewAngle + obj] = rom.ReadByte(AngleTable.Offset(ram[0x1D] & 0x0F));
        }

        // B505..B576: context 0..5
        private static int SelectContext(Span<byte> ram, int obj)
        {
            if ((ram[0x5C] & 0x40) != 0) return 3;                    // B509 -> B536
            if ((ram[State + obj] & 0x01) != 0) return TeamContext(ram, obj); // B510 -> B556
            if (obj >= 0x0A)                                          // B514 -> B541
            {
                if ((ram[0x67C + obj] & 0x80) != 0) return TeamContext(ram, obj);
                return (ram[State + obj] & 0x40) != 0 ? 4 : 5;
            }

            int owner = ram[0x4D6];
            // E32.n: the team target can still be from before the pickup. The ball's
            // possession bit distinguishes the current carrier from the last toucher.
            if (owner == obj && (ram[0x492] & 0x40) != 0 && ClassicStepState.Current?.Rules?.PrioritizeBallOwner == true)
                return 2;
            if (owner >= 0x0A && (ram[0x492] & 0x40) != 0 && (ram[0x67C + owner] & 0x80) == 0)
                return 3;                                             // B527 BPL -> B536

            // B529
            if ((ram[0x67A + (obj & 1)] & 0x0F) == 0x0F) return TeamContext(ram, obj);
            return 3;                                                 // B536
        }

        // B556..B576
        private static int TeamContext(Span<byte> ram, int obj)
        {
            if (((ram[0x52A] | ram[0x52B]) & 0x80) == 0) return 0;
            if ((ram[0x52A + (obj & 1)] & 0x80) == 0) return 1;
            return (ram[State + obj] & 0x40) != 0 ? 2 : 3;
        }

        private static bool Negative(int value) => (value & 0x80) != 0;

        /// <summary>E25.h: the keepers' dive and catch actions (research/notes/AI.md, order $0E 03:89DD).</summary>
        internal static bool IsDive(int action) => action == 0x28 || action == 0x29 || action == 0x3E || action == 0x3F || action == 0x52 || action == 0x54;

        private static int Rule(Span<byte> ram, ClassicPrgRom rom, int rules, int index) =>
            ReadMapped(ram, rom, rules + index);

        // B5B0..B693: returns the action number, or null when execution reaches B696.
        private static int? ChooseRule(Span<byte> ram, ClassicPrgRom rom, int obj, int rules, int state)
        {
            int a;
            if (Negative(state))
            {
                // B5B5
                if (ram[ActionTimer + obj] != 0 &&
                    (ram[MoveNumber + obj] & 0x7F) != 0x58 &&
                    (ram[0x1E] & 0xC0) != 0)
                {
                    return 0x45;                                      // B5CA
                }

                a = ram[0x1E] >> 1;                                   // B5CF LSR
            }
            else
            {
                // B5D6
                a = ram[0x20];
                if (Negative(a))
                {
                    if ((ram[0x1D] & 0x0C) != 0)
                    {
                        a = Rule(ram, rom, rules, 1);
                        if (!Negative(a)) return a;
                    }

                    // B5EB
                    if ((ram[0x1D] & 0x03) != 0)
                    {
                        a = Rule(ram, rom, rules, 0);
                        if (Negative(a)) throw new ClassicRomHangException("04:B5EB..B5F6");
                        return a;
                    }

                    // B5FB
                    if ((ram[State + obj] & 0x08) != 0)
                    {
                        a = Rule(ram, rom, rules, 2);
                        if (!Negative(a)) return a;
                    }

                    // B60B
                    a = Rule(ram, rom, rules, 3);
                    if (!Negative(a)) return a;
                }
            }

            // B614: ASL / BPL B647
            a = (a << 1) & 0xFF;
            if (Negative(a))
            {
                if ((ram[0x465] & 0x7F) == 0x0A && obj == ram[0x4D6])
                {
                    int r = Rule(ram, rom, rules, 4);
                    if (!Negative(r)) return r;
                }

                if ((ram[0x1D] & 0x0C) != 0)
                {
                    int r = Rule(ram, rom, rules, 5);
                    if (!Negative(r)) return r;
                }

                a = Rule(ram, rom, rules, 6);
                if (!Negative(a)) return a;
            }

            // B647: ASL / BPL B696
            a = (a << 1) & 0xFF;
            if (!Negative(a)) return null;

            Flow.T358Skills? hack = ClassicStepState.CurrentSkills;
            if ((ram[MoveNumber + obj] & 0x7F) == 0x02)
            {
                int r = hack != null && rules == Flow.T358Skills.LooseBallRules ? 0x07 : Rule(ram, rom, rules, 0x0B);   // E32.d: T358's table
                if (!Negative(r)) return hack != null ? Flow.T358Skills.LandingRule(ram, r) : r;                         // T358 $7400
            }

            if ((ram[0x1D] & 0x0F) == 0)
            {
                int r = Rule(ram, rom, rules, 7);
                if (!Negative(r)) return r;
            }

            if ((ram[0x1D] & 0x0C) != 0)
            {
                int r = Rule(ram, rom, rules, 8);
                if (hack != null && r == 0x07) return ram[0xD9 + obj] != 0 ? 0x31 : 0x11;   // E32.d: T358 08:$8820 (`$7A40` = $D9)
                if (!Negative(r)) return r;
            }

            if (((obj ^ ram[0x1D]) & 0x01) == 0)
            {
                int r = Rule(ram, rom, rules, 9);
                if (!Negative(r)) return r;
            }

            a = Rule(ram, rom, rules, 0x0A);
            return Negative(a) ? (int?)null : a;
        }

        // B69B..B70C (state bit 7 clear): fixed action or null for "no store".
        private static int? FixedAction(Span<byte> ram, int obj)
        {
            if ((ram[MoveNumber + obj] & 0x7F) == 0x03)
            {
                if ((ram[0x1D] & 0x03) != 0) return 0x2A;
                if ((ram[0x1D] & 0x0C) != 0) return 0x27;
            }

            int state = ram[State + obj];                             // B6BC
            if ((state & 0x08) != 0)
            {
                if ((state & 0x50) != 0)
                {
                    if ((ram[0x21] & 0x0C) != 0) return (state & 0x10) == 0 ? 0x24 : 0x25;
                }

                return (ram[0x21] & 0x0F) != 0 ? 0x1D : (int?)null;  // B6FE
            }

            // B6E6
            if ((ram[0x21] & 0x0F) != 0) return 0x21;
            return (ram[0x1D] & 0x0F) == 0 ? 0x01 : 0x20;
        }

        /// <summary>
        /// CPU read with bank 04 mapped at $8000-$BFFF (physical 8/9) and the fixed
        /// bank at $C000-$FFFF, as when this routine runs. RAM reads are mirrored.
        /// </summary>
        private static byte ReadMapped(Span<byte> ram, ClassicPrgRom rom, int address)
        {
            address &= 0xFFFF;
            if (address < 0x2000) return ram[address & 0x7FF];
            if (address >= 0x8000 && address < 0xC000) return rom.ReadByte(ClassicRomAddress.Source(4, (ushort)address));
            if (address >= 0xC000) return rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
            throw new NotSupportedException($"Read of ${address:X4} (PPU/APU/PRG-RAM) is not modelled.");
        }
    }
}
