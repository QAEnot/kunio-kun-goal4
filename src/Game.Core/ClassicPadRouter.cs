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
        private static readonly ClassicRomAddress ContextTable = ClassicRomAddress.Source(4, 0xB737);
        private static readonly ClassicRomAddress AngleTable = ClassicRomAddress.Source(4, 0xB727);

        public static void Route(Span<byte> ram, int pad, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var pads = new Flow.ClassicPadWindow(ram);
            if ((uint)pad >= ClassicPadGestures.PadCount) throw new ArgumentOutOfRangeException(nameof(pad));

            cpu.Scratch[0x43] = (byte)pad;
            byte obj = pads.Assignments[pad];
            if ((obj & 0x80) != 0) return;                              // B4CE BMI -> B724
            if (Flow.ClassicPadWindow.IsCpuAtOwnerOffset(ram, obj)) return; // B4D4 BMI -> B724
            var field = new ClassicFieldState(ram);
            var editor = new ClassicFieldEditor(ram);
            if (obj < ClassicFieldState.PlayerCount && ClassicStepState.Current is { Rules: { }, Teams: { } teams } step &&
                step.Moves.Route(ram, pad, obj, teams, rom)) return;
            Flow.T358Skills? assist = ClassicStepState.CurrentSkills;
            // E42.w: read the fresh B edge during the slide before the A+B wait.
            // A normal queued $58 cannot interrupt the higher priority $23.
            if (assist != null && Flow.T358Skills.KneeFollowUp(ram, pad, obj))
            {
                editor.SetMovement(obj, 0x58);
                editor.SetQueuedActionAtOffset(obj, 0xFF);
                editor.SetNewAngleAtOffset(obj, rom.ReadByte(AngleTable.Offset(pads.Holds[pad] & 0x0F)));
                ClassicPadGestures.Consume(ram, pad, rom);
                return;
            }
            bool stand = assist != null && Flow.T358Skills.StandingOnBall(ram, obj);
            int queued = field.OwnerSlot(obj).QueuedAction;
            // B4D9 normally skips this poll. The transition from landing to idle can leave an idle
            // or movement command queued for one step. Let a short tap on the ball take priority.
            if (queued < 0x80 && !(stand && (queued == 0x01 || queued == 0x20 || queued == 0x21)
                && ((pads.Holds[pad] & 0xC0) != 0 || Flow.ClassicPadWindow.PendingButton(ram, pad) != 0))) return;

            if (assist == null) ClassicPadGestures.Update(ram, pad, rom);   // B4E0 JSR $C07A -> $FAEE
            else
            {
                ClassicPadGestures.Update(ram, pad, rom, Flow.T358Skills.PairWindow);   // E32.g: the input assist
                assist.FollowUp(ram, pad, obj);
            }
            pads.CopyToRouterScratch(pad);
            obj = pads.Assignments[pad];                               // B501 re-read
            var player = field.OwnerSlot(obj);

            int context = SelectContext(ram, obj, field);
            cpu.Scratch[0x1C] = (byte)context;                                // B578
            int y = (context << 1) & 0xFF;
            cpu.Scratch[0x2E] = rom.ReadByte(ContextTable.Offset(y));
            cpu.Scratch[0x2F] = rom.ReadByte(ContextTable.Offset(y + 1));

            // B586: state class 0..3
            int state = player.StateFlags;
            // E32.j: the first landing step still has the air flag. Use the same A/B gestures
            // and A+B rules as on subsequent steps on the ball, without changing the physics.
            if (stand) state &= 0x7F;
            y = StateClassOffset(ram, state);
            int classTable = cpu.Scratch[0x2E] | (cpu.Scratch[0x2F] << 8);
            cpu.Scratch[0x2C] = ReadMapped(ram, rom, classTable + y);
            cpu.Scratch[0x2D] = ReadMapped(ram, rom, classTable + ((y + 1) & 0xFF));
            int rules = cpu.Scratch[0x2C] | (cpu.Scratch[0x2D] << 8);

            int? action = stand ? assist!.OnTheBall(ram, obj) : null;
            action ??= ChooseRule(ram, rom, obj, rules, state);
            if (action is int chosen)
            {
                editor.SetQueuedActionAtOffset(obj, (byte)chosen);               // B721
                if (ClassicStepState.CurrentSkills is { } skills)     // E32.c: T358's JMP $BD25 instead of the store
                {
                    if (chosen == 0x31 && !player.OnScreen) editor.SetQueuedActionAtOffset(obj, 0x11);   // E32.d: $BD2B, off screen
                    skills.Gate(ram, obj);                            // $BD45: the jump volley flag
                    editor.SetNewAngleAtOffset(obj, rom.ReadByte(AngleTable.Offset(cpu.Scratch[0x1D] & 0x0F)));   // JMP $B712
                }
                if (obj >= 0x0A && IsDive(chosen) && (cpu.Scratch[0x1D] & 0x0C) != 0 && ClassicStepState.Current is { Rules: { } })
                    editor.SetNewAngleAtOffset(obj, rom.ReadByte(AngleTable.Offset(cpu.Scratch[0x1D] & 0x0C)));   // E25.h: the dive follows up/down
                return;
            }

            // B696: no rule matched. With state bit 7 clear a fixed action may be stored (B70F).
            state = player.StateFlags;
            if ((state & 0x80) == 0 && FixedAction(ram, player) is int fixedAction)
            {
                editor.SetQueuedActionAtOffset(obj, (byte)fixedAction);
            }

            // B712: movement angle from the direction bits (every no-rule path).
            editor.SetNewAngleAtOffset(obj, rom.ReadByte(AngleTable.Offset(cpu.Scratch[0x1D] & 0x0F)));
        }

        // B505..B576: context 0..5
        private static int SelectContext(ReadOnlySpan<byte> ram, byte obj, ClassicFieldState field)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.MatchFlags & 0x40) != 0) return 3;                    // B509 -> B536
            var player = field.OwnerSlot(obj);
            if ((player.StateFlags & 0x01) != 0) return TeamContext(ram, obj, player); // B510 -> B556
            if (obj >= 0x0A)                                          // B514 -> B541
            {
                if ((cpu.Team(obj).Direction & 0x80) != 0) return TeamContext(ram, obj, player);
                return (player.StateFlags & 0x40) != 0 ? 4 : 5;
            }

            int owner = field.LastOwner;
            // E32.n: the team target can still be from before the pickup. The ball's
            // possession bit distinguishes the current carrier from the last toucher.
            if (owner == obj && field.Held && ClassicStepState.Current?.Rules?.PrioritizeBallOwner == true)
                return 2;
            if (owner >= 0x0A && field.Held && (cpu.Team(owner).Direction & 0x80) == 0)
                return 3;                                             // B527 BPL -> B536

            // B529
            if ((cpu.Team((obj & 1)).PassDirection & 0x0F) == 0x0F) return TeamContext(ram, obj, player);
            return 3;                                                 // B536
        }

        // B556..B576
        private static int TeamContext(ReadOnlySpan<byte> ram, byte obj, ClassicFieldObject player)
        {
            var cpu = ClassicImage.From(ram);
            byte first = cpu.SideFlagsAt(0);
            byte second = cpu.SideFlagsAt(1);
            if (((first | second) & 0x80) == 0) return 0;
            if (((obj & 1) == 0 ? first : second) < 0x80) return 1;
            return (player.StateFlags & 0x40) != 0 ? 2 : 3;
        }

        private static bool Negative(int value) => (value & 0x80) != 0;

        /// <summary>E25.h: the keepers' dive and catch actions (research/notes/AI.md, order $0E 03:89DD).</summary>
        internal static bool IsDive(int action) => action == 0x28 || action == 0x29 || action == 0x3E || action == 0x3F || action == 0x52 || action == 0x54;

        // 04:B586 and 04:B8E5 leave the class in $1C and use its word offset for the table.
        internal static int StateClassOffset(Span<byte> ram, int state)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x1C] = 0;
            if ((state & 0xB0) != 0)
            {
                cpu.Scratch[0x1C]++;
                if ((state & 0x80) == 0)
                {
                    cpu.Scratch[0x1C]++;
                    if ((state & 0x20) == 0) cpu.Scratch[0x1C]++;
                }
            }
            return cpu.Scratch[0x1C] << 1;
        }

        internal static int Rule(Span<byte> ram, ClassicPrgRom rom, int rules, int index) =>
            ReadMapped(ram, rom, rules + index);

        // B5B0..B693: returns the action number, or null when execution reaches B696.
        private static int? ChooseRule(Span<byte> ram, ClassicPrgRom rom, byte obj, int rules, int state)
        {
            var cpu = ClassicImage.From(ram);
            var field = new ClassicFieldState(ram);
            var player = field.OwnerSlot(obj);
            int a;
            if (Negative(state))
            {
                // B5B5
                if (player.ActionTimer != 0 &&
                    (player.Movement & 0x7F) != 0x58 &&
                    (cpu.Scratch[0x1E] & 0xC0) != 0)
                {
                    return 0x45;                                      // B5CA
                }

                a = cpu.Scratch[0x1E] >> 1;                                   // B5CF LSR
            }
            else
            {
                // B5D6
                a = cpu.Scratch[0x20];
                if (Negative(a))
                {
                    if ((cpu.Scratch[0x1D] & 0x0C) != 0)
                    {
                        a = Rule(ram, rom, rules, 1);
                        if (!Negative(a)) return a;
                    }

                    // B5EB
                    if ((cpu.Scratch[0x1D] & 0x03) != 0)
                    {
                        a = Rule(ram, rom, rules, 0);
                        if (Negative(a)) throw new ClassicRomHangException("04:B5EB..B5F6");
                        return a;
                    }

                    // B5FB
                    if ((player.StateFlags & 0x08) != 0)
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
                if ((field.Ball.Movement & 0x7F) == 0x0A && obj == field.LastOwner)
                {
                    int r = Rule(ram, rom, rules, 4);
                    if (!Negative(r)) return r;
                }

                if ((cpu.Scratch[0x1D] & 0x0C) != 0)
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
            if ((player.Movement & 0x7F) == 0x02)
            {
                int r = hack != null && rules == Flow.T358Skills.LooseBallRules ? 0x07 : Rule(ram, rom, rules, 0x0B);   // E32.d: T358's table
                if (!Negative(r)) return hack != null ? Flow.T358Skills.LandingRule(ram, r) : r;                         // T358 $7400
            }

            if ((cpu.Scratch[0x1D] & 0x0F) == 0)
            {
                int r = Rule(ram, rom, rules, 7);
                if (!Negative(r)) return r;
            }

            if ((cpu.Scratch[0x1D] & 0x0C) != 0)
            {
                int r = Rule(ram, rom, rules, 8);
                if (hack != null && r == 0x07) return player.OnScreen ? 0x31 : 0x11;   // E32.d: T358 08:$8820 (`$7A40` = $D9)
                if (!Negative(r)) return r;
            }

            if (((obj ^ cpu.Scratch[0x1D]) & 0x01) == 0)
            {
                int r = Rule(ram, rom, rules, 9);
                if (!Negative(r)) return r;
            }

            a = Rule(ram, rom, rules, 0x0A);
            return Negative(a) ? (int?)null : a;
        }

        // B69B..B70C (state bit 7 clear): fixed action or null for "no store".
        private static int? FixedAction(ReadOnlySpan<byte> ram, ClassicFieldObject player)
        {
            var cpu = ClassicImage.From(ram);
            if ((player.Movement & 0x7F) == 0x03)
            {
                if ((cpu.Scratch[0x1D] & 0x03) != 0) return 0x2A;
                if ((cpu.Scratch[0x1D] & 0x0C) != 0) return 0x27;
            }

            int state = player.StateFlags;                             // B6BC
            if ((state & 0x08) != 0)
            {
                if ((state & 0x50) != 0)
                {
                    if ((cpu.Scratch[0x21] & 0x0C) != 0) return (state & 0x10) == 0 ? 0x24 : 0x25;
                }

                return (cpu.Scratch[0x21] & 0x0F) != 0 ? 0x1D : (int?)null;  // B6FE
            }

            // B6E6
            if ((cpu.Scratch[0x21] & 0x0F) != 0) return 0x21;
            return (cpu.Scratch[0x1D] & 0x0F) == 0 ? 0x01 : 0x20;
        }

        /// <summary>
        /// CPU read with bank 04 mapped at $8000-$BFFF (physical 8/9) and the fixed
        /// bank at $C000-$FFFF, as when this routine runs. RAM reads are mirrored.
        /// </summary>
        private static byte ReadMapped(Span<byte> ram, ClassicPrgRom rom, int address)
        {
            var cpu = ClassicImage.From(ram);
            address &= 0xFFFF;
            if (address < 0x2000) return cpu.Mirrored(address);
            if (address >= 0x8000 && address < 0xC000) return rom.ReadByte(ClassicRomAddress.Source(4, (ushort)address));
            if (address >= 0xC000) return rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
            throw new NotSupportedException($"Read of ${address:X4} (PPU/APU/PRG-RAM) is not modelled.");
        }
    }
}
