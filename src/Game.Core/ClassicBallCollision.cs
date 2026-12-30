using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 06:B1D3 ball-versus-player contact search and its hitbox helpers B301..B4E8.
    /// Hitbox shapes come from the user's ROM through the original pointer chain
    /// (movement, animation subtype and frame). A contact calls 06:AD41.
    /// </summary>
    public static class ClassicBallCollision
    {
        /// <summary>06:B1D3. Returns the original carry: true when a contact was handled.</summary>
        public static bool FindContact(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            cpu.Scratch[0x43] = (byte)x;
            bool restricted = (cpu.MatchFlags & 0x0C) != 0;
            cpu.Scratch[0x44] = restricted ? cpu.LastOwner : (byte)0;
            int y = SelectTable(ram, rom, 0xB54D, cpu.Ball.Movement);
            if (!Lookup(ram, x, ref y, rom)) return false;
            LoadPointer(ram, rom, y, 0x2E);
            while (true)
            {
                int player = cpu.Scratch[0x44];
                if (player > 12) throw new NotSupportedException("Contact candidate index is outside the object table.");
                y = SelectTable(ram, rom, 0xB54B, BallContactMovement(ram, player));
                if (Lookup(ram, player, ref y, rom))
                {
                    LoadPointer(ram, rom, y, 0x30);
                    if (Overlaps(ram, rom))
                    {
                        ClassicBallContact.Apply(ram, cpu.Scratch[0x43], cpu.Scratch[0x44], rom);
                        return true;
                    }
                }
                if (restricted) return false;
                cpu.Scratch[0x44]++;
                if (cpu.Scratch[0x44] >= 0x0C) return false;
            }
        }

        /// <summary>
        /// 06:B217: contact search for an owned ball. Teammates of the owner (same index parity)
        /// are skipped; the owner losing contact releases the ball (9FE0); an opponent must win the
        /// strength comparison (B4E9) before AD41 runs. Returns the original carry.
        /// </summary>
        public static bool FindCarrierContact(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            cpu.Scratch[0x43] = (byte)x;
            cpu.Scratch[0x44] = 0;
            int y = SelectTable(ram, rom, 0xB54D, cpu.Ball.Movement);
            if (!Lookup(ram, x, ref y, rom)) return false;
            LoadPointer(ram, rom, y, 0x2E);
            for (; cpu.Scratch[0x44] < 0x0C; cpu.Scratch[0x44]++)
            {
                int candidate = cpu.Scratch[0x44];
                if (candidate != cpu.LastOwner && ((cpu.LastOwner ^ candidate) & 1) == 0) continue;
                y = SelectTable(ram, rom, 0xB54B, BallContactMovement(ram, candidate));
                if (!Lookup(ram, candidate, ref y, rom)) continue;
                LoadPointer(ram, rom, y, 0x30);
                if (!Overlaps(ram, rom))
                {
                    if (cpu.Scratch[0x44] == cpu.LastOwner) ClassicBallCarry.Release(ram);
                    continue;
                }
                if (candidate != cpu.LastOwner && !Stronger(ram, candidate, rom)) continue;
                int finalY = ClassicBallContact.Apply(ram, cpu.Scratch[0x43], candidate, rom);
                if (finalY != cpu.LastOwner) return true;
            }
            return false;
        }

        /// <summary>
        /// 06:B2A4: object X (player 0..11 or the ball) against the weather object 13. The weather
        /// hitbox comes from table B54F indexed by ($0466 &amp; $7F) * 2 + 1. On overlap the entry
        /// 06:B2F9[($0466 &lt;&lt; 1) + (ball ? 1 : 0)] sets movement $0459+X when non-negative,
        /// starts the electric-ball timer ($0525 = $80) for other negative values except $FF.
        /// Returns the original carry (true on overlap); $43/$44 and pointer scratch are left as in the ROM.
        /// </summary>
        public static bool TouchWeather(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            // The object step can call this with X = 16/32 left by 07:D0D5 (see ClassicSpritePalette);
            // every X-indexed access stays inside RAM without zero-page wrap up to X = $26.
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if ((uint)objectIndex > 0x26)
                throw new NotSupportedException($"06:B2A4 with X = ${objectIndex:X2} would wrap zero-page indexing; not modelled.");
            int x = objectIndex;
            cpu.Scratch[0x43] = (byte)x;
            cpu.Scratch[0x44] = 0x0D;
            int y = x == 0x0C
                ? SelectTable(ram, rom, 0xB54D, cpu.Ball.Movement)
                : SelectTable(ram, rom, 0xB54B, cpu.MovementAt(x));
            if (!Lookup(ram, x, ref y, rom)) return false;
            LoadPointer(ram, rom, y, 0x2E);
            int weather = cpu.Scratch[0x44];
            y = (SelectTable(ram, rom, 0xB54F, cpu.WeatherEffect) + 1) & 0xFF;     // B2C4 INY
            if (!Lookup(ram, weather, ref y, rom)) return false;
            LoadPointer(ram, rom, y, 0x30);
            if (!Overlaps(ram, rom)) return false;

            y = (cpu.WeatherEffect << 1) & 0xFF;
            if (x == 0x0C) y++;
            int effect = ClassicCpuSpace.Bank06(rom, 0xB2F9 + y);
            if ((effect & 0x80) == 0) cpu.Slot(x).Movement = (byte)effect;
            else if (effect != 0xFF) cpu.ElectricTimer = 0x80;
            return true;
        }

        /// <summary>
        /// 06:B151: first opponent (other index parity, 1/0..$0B step 2) whose hitbox overlaps
        /// player X's secondary hitbox (table B54B entry movement * 2 + 1). An opponent with state
        /// bit 7 set is skipped unless X's state bit 7 is set too. Returns the opponent (the ROM's Y)
        /// or -1 (carry clear).
        /// </summary>
        public static int FindOpponentContact(Span<byte> ram, int objectIndex, ClassicPrgRom rom) =>
            FindPairContact(ram, objectIndex, rom, opponents: true);

        internal static int FindOpponentContact(Span<byte> ram, int x, ClassicPrgRom rom, Flow.SkillPhase? attack) =>
            FindPairContact(ram, x, rom, opponents: true, attack);

        /// <summary>06:B19A: as B151 for teammates (same parity, below $0A), without the state test.</summary>
        public static int FindTeammateContact(Span<byte> ram, int objectIndex, ClassicPrgRom rom) =>
            FindPairContact(ram, objectIndex, rom, opponents: false);

        private static int FindPairContact(Span<byte> ram, int objectIndex, ClassicPrgRom rom, bool opponents, Flow.SkillPhase? attack = null)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            cpu.Scratch[0x43] = (byte)x;
            cpu.Scratch[0x44] = (byte)(opponents ? (x & 1) ^ 1 : x & 1);
            int y = (SelectTable(ram, rom, 0xB54B, attack?.ContactMovement ?? cpu.Slot(x).Movement) + 1) & 0xFF;
            if (!Lookup(ram, x, ref y, rom)) return -1;
            LoadPointer(ram, rom, y, 0x2E);
            int limit = opponents ? 0x0C : 0x0A;
            do
            {
                int candidate = cpu.Scratch[0x44];
                bool skip = candidate == x;
                if (opponents && cpu.Slot(x).StateFlags < 0x80 && cpu.Slot(candidate).StateFlags >= 0x80) skip = true;
                if (opponents && ClassicStepState.Current?.Moves.Protected(candidate) == true) skip = true;
                if (!skip)
                {
                    y = (SelectTable(ram, rom, 0xB54B, cpu.Slot(candidate).Movement) + 1) & 0xFF;
                    if (Lookup(ram, candidate, ref y, rom))
                    {
                        LoadPointer(ram, rom, y, 0x30);
                        if (Overlaps(ram, rom, attack)) return cpu.Scratch[0x44];
                    }
                }
                cpu.Scratch[0x44] += 2;
            } while (cpu.Scratch[0x44] < limit);
            return -1;
        }

        // A ground slide challenges the ball using $23's primary box and strength, even when
        // the carrier isn't running. Attacking reach only affects player-to-player contact.
        internal static byte BallContactMovement(ReadOnlySpan<byte> ram, int y)
        {
            var cpu = ClassicImage.From(ram);
            byte movement = cpu.Slot(y).Movement;
            if ((movement & 127) == 0x20 && y != cpu.LastOwner && ClassicStepState.Current is { Rules: { } } step &&
                step.Moves.Frame(step.Teams, y)?.Attack == Flow.SkillAttack.Slide) return 0x23;
            return movement;
        }

        /// <summary>B4E9: carry set when the challenger's B508 strength exceeds the owner's.</summary>
        private static bool Stronger(Span<byte> ram, int challenger, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x1C] = (byte)challenger;
            cpu.Scratch[0x1E] = Strength(ram, cpu.LastOwner, rom);
            return Strength(ram, cpu.Scratch[0x1C], rom) > cpu.Scratch[0x1E];
        }

        /// <summary>B508: strength class from keeper control, movement $23 or state bits 7/4/3.</summary>
        private static byte Strength(Span<byte> ram, int y, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if (y > 12) throw new NotSupportedException("Strength lookup index is outside the object table.");
            int index;
            if (y >= 0x0A && cpu.Team(y).Direction < 0x80) index = 9;
            else if ((BallContactMovement(ram, y) & 0x7F) == 0x23) index = 8;
            else
            {
                int s = (cpu.Slot(y).StateFlags & 0x98) >> 3;
                cpu.Scratch[0x1D] = (byte)s;
                index = (((s & 0x10) >> 2) | s) & 7;
            }
            return ClassicCpuSpace.Bank06(rom, 0xB53B + index);
        }

        /// <summary>B301/B313/B325: $2C/$2D = table pointer, returns Y = (movement &amp; $7F) * 2.</summary>
        private static int SelectTable(Span<byte> ram, ClassicPrgRom rom, int table, byte movement)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x2C] = ClassicCpuSpace.Bank06(rom, table);
            cpu.Scratch[0x2D] = ClassicCpuSpace.Bank06(rom, table + 1);
            return ((movement & 0x7F) << 1) & 0xFF;
        }

        /// <summary>B337. True corresponds to the original negative result (a hitbox exists); Y then indexes tbl_B545's table.</summary>
        private static bool Lookup(Span<byte> ram, int x, ref int y, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int a = Indirect(ram, rom, 0x2C, y);
            if (a >= 0x80)
            {
                if (a == 0xFF) return false;
                y = (a << 1) & 0xFF;
                cpu.Scratch[0x32] = ClassicCpuSpace.Bank06(rom, 0xB547); cpu.Scratch[0x33] = ClassicCpuSpace.Bank06(rom, 0xB548);
                cpu.Scratch[0x2C] = Indirect(ram, rom, 0x32, y);
                cpu.Scratch[0x2D] = Indirect(ram, rom, 0x32, (y + 1) & 0xFF);
                a = Indirect(ram, rom, 0x2C, cpu.Slot(x).AnimationDirection);
                if (a >= 0x80) return false;
            }
            a = (a << 1) & 0xFF;
            if (a >= 0x80)
            {
                y = a & 0x7F;
                cpu.Scratch[0x32] = ClassicCpuSpace.Bank06(rom, 0xB549); cpu.Scratch[0x33] = ClassicCpuSpace.Bank06(rom, 0xB54A);
                cpu.Scratch[0x2C] = Indirect(ram, rom, 0x32, y);
                cpu.Scratch[0x2D] = Indirect(ram, rom, 0x32, (y + 1) & 0xFF);
                a = (Indirect(ram, rom, 0x2C, cpu.Slot(x).AnimationFrame) << 1) & 0xFF;
                if (a >= 0x80) return false;
            }
            y = a;
            cpu.Scratch[0x2C] = ClassicCpuSpace.Bank06(rom, 0xB545); cpu.Scratch[0x2D] = ClassicCpuSpace.Bank06(rom, 0xB546);
            return true;
        }

        /// <summary>B38C ($2E) / B396 ($30).</summary>
        private static void LoadPointer(Span<byte> ram, ClassicPrgRom rom, int y, int target)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[target] = Indirect(ram, rom, 0x2C, y);
            cpu.Scratch[target + 1] = Indirect(ram, rom, 0x2C, (y + 1) & 0xFF);
        }

        /// <summary>B3A0..B4E8 for X=$43 (ball), Y=$44 (candidate), hitboxes at ($2E) and ($30).</summary>
        private static bool Overlaps(Span<byte> ram, ClassicPrgRom rom, Flow.SkillPhase? attack = null)
        {
            var cpu = ClassicImage.From(ram);
            int x = cpu.Scratch[0x43], y = cpu.Scratch[0x44];
            if ((cpu.MatchFlags & 0x0C) == 0 && (cpu.Slot(x).Visibility == 0 || cpu.Slot(y).Visibility == 0)) return false;
            if (ClassicStepState.CurrentSkills is { } skills && !skills.Contact(ram)) return false;   // E32.d: T358 06:B3B6 JSR $7390

            // Y axis: fixed offset 2 into both hitboxes.
            if (!AxisPass(ram, rom, FieldWord.Y, x, y, 2, 2, 2, 2, 0xE0, firstUsesCarry: true, attack)) return false;

            cpu.Scratch[0x1D] = cpu.Scratch[0x1F] = 0; cpu.Scratch[0x1E] = cpu.Scratch[0x20] = 1;
            if (cpu.Slot(x).Facing >= 0x80) { cpu.Scratch[0x1D]++; cpu.Scratch[0x1E]--; }
            if (cpu.Slot(y).Facing >= 0x80) { cpu.Scratch[0x1F]++; cpu.Scratch[0x20]--; }
            if (!AxisPass(ram, rom, FieldWord.X, x, y, cpu.Scratch[0x1D], cpu.Scratch[0x20], cpu.Scratch[0x1E], cpu.Scratch[0x1F], 0xE0, firstUsesCarry: false, attack)) return false;

            // Z axis: offsets 4/3, the reverse test swaps hitbox order.
            return AxisPassZ(ram, rom, x, y);
        }

        /// <summary>
        /// One planar axis. Forward difference (X-Y) uses hitbox offsets a/b; reverse (Y-X) uses c/d.
        /// The original Y-axis forward test branches on carry, the X-axis one on the sign flag;
        /// both reverse tests branch on the sign flag with the carry chained between subtractions.
        /// </summary>
        private static bool AxisPass(Span<byte> ram, ClassicPrgRom rom, FieldWord axis, int x, int y,
            int forwardBall, int forwardPlayer, int reverseBall, int reversePlayer, int mask, bool firstUsesCarry, Flow.SkillPhase? attack)
        {
            var cpu = ClassicImage.From(ram);
            if (!Difference(ram, axis, x, y, mask, out bool negative)) return false;
            if (!negative)
            {
                bool carry = true;
                int r = ClassicCpuSpace.Sbc(cpu.Scratch[0x34], Extent(ram, rom, forwardBall, attack), ref carry);
                bool toReverse = firstUsesCarry ? !carry : r >= 0x80;
                if (!toReverse)
                {
                    r = ClassicCpuSpace.Sbc(r, Indirect(ram, rom, 0x30, forwardPlayer), ref carry);
                    toReverse = firstUsesCarry ? !carry : r >= 0x80;
                }
                if (!toReverse) return false;
            }
            if (!Difference(ram, axis, y, x, mask, out negative)) return false;
            if (negative) return true;
            bool c = true;
            int s = ClassicCpuSpace.Sbc(cpu.Scratch[0x34], Extent(ram, rom, reverseBall, attack), ref c);
            if (s >= 0x80) return true;
            s = ClassicCpuSpace.Sbc(s, Indirect(ram, rom, 0x30, reversePlayer), ref c);
            return s >= 0x80;
        }

        private static byte Extent(Span<byte> ram, ClassicPrgRom rom, int index, Flow.SkillPhase? attack)
        {
            if (attack != null)
            {
                if (index == 1 && attack.Reach > 0) return (byte)attack.Reach;
                if (index == 2 && attack.WidthY > 0) return (byte)attack.WidthY;
            }
            return Indirect(ram, rom, 0x2E, index);
        }

        /// <summary>Plan view of the attacking box for the editor. Use the same B54B and B545 lookups as the match.</summary>
        public static (int Rear, int Front, int Side) AttackBounds(Flow.SkillPhase phase, ClassicPrgRom rom)
        {
            if (phase.Attack == Flow.SkillAttack.None) return default;
            Span<byte> ram = stackalloc byte[ClassicMatch.StateSize];
            ram.Clear();
            int y = SelectTable(ram, rom, 0xB54B, phase.ContactMovement) + 1;
            if (!Lookup(ram, 0, ref y, rom)) return default;
            LoadPointer(ram, rom, y, 0x2E);
            return (Extent(ram, rom, 0, phase), Extent(ram, rom, 1, phase), Extent(ram, rom, 2, phase));
        }

        /// <summary>Z axis (B486..B4E0): offsets 4/3; the reverse test reads ($30) before ($2E).</summary>
        private static bool AxisPassZ(Span<byte> ram, ClassicPrgRom rom, int x, int y)
        {
            var cpu = ClassicImage.From(ram);
            if (!Difference(ram, FieldWord.Z, x, y, 0xC0, out bool negative)) return false;
            if (!negative)
            {
                bool carry = true;
                int r = ClassicCpuSpace.Sbc(cpu.Scratch[0x34], Indirect(ram, rom, 0x2E, 4), ref carry);
                if (r < 0x80)
                {
                    r = ClassicCpuSpace.Sbc(r, Indirect(ram, rom, 0x30, 3), ref carry);
                    if (r < 0x80) return false;
                }
            }
            if (!Difference(ram, FieldWord.Z, y, x, 0xC0, out negative)) return false;
            if (negative) return true;
            bool c = true;
            int s = ClassicCpuSpace.Sbc(cpu.Scratch[0x34], Indirect(ram, rom, 0x30, 4), ref c);
            if (s >= 0x80) return true;
            s = ClassicCpuSpace.Sbc(s, Indirect(ram, rom, 0x2E, 3), ref c);
            return s >= 0x80;
        }

        /// <summary>
        /// Stores the low byte of the 16-bit difference a-b in $34. A negative high byte continues;
        /// otherwise a nonzero high byte or low-byte bits under <paramref name="mask"/> mean no contact.
        /// </summary>
        private static bool Difference(Span<byte> ram, FieldWord axis, int a, int b, int mask, out bool negative)
        {
            var cpu = ClassicImage.From(ram);
            int d = (axis.At(ram, a).Value - axis.At(ram, b).Value) & 0xFFFF;
            cpu.Scratch[0x34] = (byte)d;
            negative = d >= 0x8000;
            return negative || (d >> 8 == 0 && (d & mask) == 0);
        }

        private static byte Indirect(Span<byte> ram, ClassicPrgRom rom, int zp, int y)
        {
            var cpu = ClassicImage.From(ram);
            int address = (cpu.Scratch[zp] | cpu.Scratch[zp + 1] << 8) + y;
            return Flow.T358Skills.HitboxByte(address, out byte value) && ClassicStepState.CurrentSkills != null ? value   // E32.d: T358's RAM hitbox
                : ClassicCpuSpace.Read(ram, rom, address);
        }
    }
}
