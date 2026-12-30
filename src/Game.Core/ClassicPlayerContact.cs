using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Player-against-player contact in bank 06, ported literally:
    /// <list type="bullet">
    /// <item><c>9D65</c>: after an opponent contact (B151) the attacker's HP plus a bonus
    /// (06:9E9F) is compared with the defender's HP (keeper slots add 06:B03C by $04FD &amp; 3);
    /// both lose HP (06:9E9D/9E9E). The loser gets movement $2D or $3C (9E71/9E7C). An attacker
    /// field player that wins next to the defender's goal (06:9E6B) can trigger a field event
    /// ($055B, possession flag, $5C |= $60). Movement $23 instead knocks a defender with state
    /// bit 3 into $2D. Ends with 9E8B and A2D7(-1) on the last Y.</item>
    /// <item><c>9EBF</c>: a falling field player lands on a teammate (B19A): copies its velocity,
    /// links to it (movement $14, $04CA) or, with state bit 6, takes the ball for it.</item>
    /// <item><c>A2D7</c>: adds A to the low nibble of $0650+Y, clamped to 0..15.</item>
    /// </list>
    /// Gameplay names (tackle, header, ride) are working hypotheses and not established.
    /// </summary>
    public static class ClassicPlayerContact
    {

        /// <summary>06:9D65.</summary>
        public static void Collide(Span<byte> ram, int objectIndex, ClassicPrgRom rom) =>
            Collide(ram, objectIndex, rom, null);

        // The attacking phase substitutes a contact profile only. Keep the actual movement for
        // flight, knockdowns and the next step. True means a hit was resolved (including a loss).
        internal static bool Collide(Span<byte> ram, int objectIndex, ClassicPrgRom rom, Flow.SkillPhase? phase)
        {
            var cpu = ClassicImage.From(ram);
            int x = objectIndex;
            int y = ClassicBallCollision.FindOpponentContact(ram, x, rom, phase);
            if (y < 0) return false;
            cpu.Scratch[0x1C] = (byte)x;
            cpu.Scratch[0x1D] = (byte)y;
            int defence = cpu.Slot(y).Health;
            if (y >= 0x0A && cpu.Team(y).Direction < 0x80)
            {
                defence += ClassicCpuSpace.Bank06(rom, 0xB03C + (cpu.Slot(y).Behavior & 0x03));
                if (defence > 0xFF) defence = 0xFF;
            }
            cpu.Scratch[0x20] = (byte)defence;

            int movement = phase == null ? cpu.Slot(x).Movement & 0x7F : phase.ContactMovement;
            if (movement == 0x23)
            {
                // 9DE2
                y = cpu.Scratch[0x1D];
                if ((cpu.Slot(y).StateFlags & 0x08) == 0) return false;
                ClassicSoundEffects.Request(ram, 0x36, rom);              // the driver preserves X/Y
                SetMovement(ram, y, 0x2D);
                Finish(ram, x, y);
                return true;
            }

            int kind = movement == 0x22 || movement == 0x3B || movement == 0x42 ? 0 : 1;
            cpu.Scratch[0x1E] = (byte)(kind << 2);
            int index = cpu.Scratch[0x1E];
            int sound = Table(rom, 0x9EA0 + index);
            if ((sound & 0x80) == 0) ClassicSoundEffects.Request(ram, (byte)sound, rom);

            int attack = cpu.Slot(x).Health + Table(rom, 0x9E9F + index);
            cpu.Scratch[0x1F] = (byte)(attack > 0xFF ? 0xFF : attack);
            LoseHp(ram, cpu.Scratch[0x1C], Table(rom, 0x9E9E + index));
            LoseHp(ram, cpu.Scratch[0x1D], Table(rom, 0x9E9D + cpu.Scratch[0x1E]));

            if (cpu.Scratch[0x1F] < cpu.Scratch[0x20])
            {
                // 9E54: the attacker loses.
                KnockDown(ram, cpu.Scratch[0x1C]);
                y = cpu.Scratch[0x1D];
                if (y >= 0x0A) return true;
                KnockDown(ram, y);
                Finish(ram, x, y);
                return true;
            }

            // 9DF8: the attacker wins.
            if (x < 0x0A) GoalEvent(ram, x, rom);
            SetMovement(ram, cpu.Scratch[0x1D], 0x3C);
            Finish(ram, x, cpu.Scratch[0x1D]);
            return true;
        }

        // 9DFC..9E47
        private static void GoalEvent(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int y = cpu.Scratch[0x1D];
            cpu.Scratch[0x1E] = (byte)(y & 1);
            if (Table(rom, 0x9E6B + cpu.Scratch[0x1E]) != cpu.Slot(y).XHigh) return;
            if (y == cpu.LastOwner) return;
            if ((cpu.Slot(y).StateFlags & 0x40) != 0) return;
            if ((cpu.MatchFlags & 0x40) != 0) return;
            int k = 0;
            if (cpu.Slot(x).YHigh == 0)
            {
                k = 1;
                if (cpu.Slot(x).YLow < 0x80) k = 2;
            }
            int variant = Table(rom, 0x9E6D + k);
            if ((variant & 0x80) != 0) return;
            bool inside = MatchFact.Foul(ram, x, y, variant);
            cpu.Restart = inside && ClassicStepState.Current?.Rules?.Netplay == true && (cpu.Mode & 0x20) == 0
                ? ClassicKickoffSetup.PenaltyRestart : (byte)variant;
            int team = cpu.Scratch[0x1E] ^ 1;
            cpu.Team(team).SideFlags |= 0x01;
            cpu.MatchFlags |= 0x60;
            ClassicSoundEffects.Request(ram, 0x2D, rom);
        }

        // 9E62: 9E8B, then A2D7 with A = $FF.
        private static void Finish(Span<byte> ram, int x, int y)
        {
            var cpu = ClassicImage.From(ram);
            if (((cpu.Slot(x).Facing ^ cpu.Slot(y).Facing) & 0x80) == 0) cpu.Slot(y).Movement++;
            AdjustControl(ram, y, 0xFF);
        }

        // 9E71
        private static void KnockDown(Span<byte> ram, int y) =>
            SetMovement(ram, y, ClassicImage.From(ram).Slot(y).StateFlags >= 0x80 ? 0x3C : 0x2D);

        // 9E7C
        private static void SetMovement(Span<byte> ram, int y, int movement)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(y).Movement = (byte)movement;
            cpu.Slot(y).AnimationFrame = 0;
            cpu.Slot(y).AnimationTimer = 0;
            cpu.Slot(y).AnimationDirection = 0;
        }

        // 9EA5
        private static void LoseHp(Span<byte> ram, int y, int amount)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x21] = (byte)amount;
            int hp = cpu.Slot(y).Health - amount;
            cpu.Slot(y).Health = (byte)(hp < 0 ? 0 : hp);
        }

        /// <summary>06:A2D7: low nibble of $0650+Y += A (8-bit), negative → 0, ≥ $10 → $0F.</summary>
        public static void AdjustControl(Span<byte> ram, int y, int a)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Scratch[0x1C] = (byte)a;
            int sum = ((cpu.Slot(y).Control & 0x0F) + a) & 0xFF;
            if ((sum & 0x80) != 0) sum = 0;
            else if (sum >= 0x10) sum = 0x0F;
            cpu.Scratch[0x1C] = (byte)sum;
            cpu.Slot(y).Control = (byte)((cpu.Slot(y).Control & 0xF0) | sum);
        }

        /// <summary>06:9EBF.</summary>
        public static void LandOnTeammate(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int x = objectIndex;
            if ((cpu.MatchFlags & 0x40) != 0 || x >= 0x0A || cpu.Slot(x).Control >= 0x80) return;
            if (cpu.Slot(x).VelocityZHigh < 0x80 || cpu.Slot(x).ZHigh >= 0x80 || (cpu.Slot(x).StateFlags & 0x40) != 0) return;
            int y = ClassicBallCollision.FindTeammateContact(ram, x, rom);
            if (y < 0) return;
            if (y >= 0x0A) { Land(ram, x, 0x56); return; }
            cpu.Scratch[0x1C] = (byte)x;
            if (((y ^ x) & 1) != 0) { Land(ram, x, 0x56); return; }
            if (cpu.Slot(y).Control < 0x80 || cpu.Slot(y).StateFlags >= 0x80 || (cpu.Slot(y).StateFlags & 0x01) != 0) return;
            if ((cpu.Slot(y).Movement & 0x7F) == 0x14) return;
            cpu.Slot(x).Partner = (byte)y;
            int dz = (cpu.Slot(x).ZLow - cpu.Slot(y).ZLow) & 0xFF;
            if ((dz & 0x80) != 0) return;
            if (dz < 0x18)
            {
                cpu.Slot(x).VelocityXHigh = cpu.Slot(y).VelocityXHigh;
                cpu.Slot(x).VelocityXLow = cpu.Slot(y).VelocityXLow;
                cpu.Slot(x).VelocityYHigh = cpu.Slot(y).VelocityYHigh;
                cpu.Slot(x).VelocityYLow = cpu.Slot(y).VelocityYLow;
                if ((cpu.Slot(x).StateFlags & 0x40) == 0) { Land(ram, x, 0x56); return; }
            }
            else if ((cpu.Slot(x).StateFlags & 0x40) == 0)
            {
                cpu.Slot(y).StateFlags |= 0x01;
                Land(ram, x, 0x14);
                return;
            }

            // 9F48
            cpu.LastOwner = (byte)y;
            cpu.Ball.Movement = 0x09;
            cpu.Slot(y).Movement = 0x0B;
            Land(ram, x, 0x56);
        }

        // 9F64
        private static void Land(Span<byte> ram, int x, int movement)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(x).Movement = (byte)movement;
            cpu.Slot(x).AnimationFrame = 0;
            cpu.Slot(x).AnimationTimer = 0;
        }

        private static int Table(ClassicPrgRom rom, int address) => ClassicCpuSpace.Bank06(rom, address);
    }
}
