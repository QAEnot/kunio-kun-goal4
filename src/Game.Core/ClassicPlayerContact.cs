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
        private const int Hp = 0x4E4, Movement = 0x459, State = 0x486;

        /// <summary>06:9D65.</summary>
        public static void Collide(Span<byte> ram, int objectIndex, ClassicPrgRom rom) =>
            Collide(ram, objectIndex, rom, null);

        // The attacking phase substitutes a contact profile only. Keep the actual movement for
        // flight, knockdowns and the next step. True means a hit was resolved (including a loss).
        internal static bool Collide(Span<byte> ram, int objectIndex, ClassicPrgRom rom, Flow.SkillPhase? phase)
        {
            int x = objectIndex;
            int y = ClassicBallCollision.FindOpponentContact(ram, x, rom, phase);
            if (y < 0) return false;
            ram[0x1C] = (byte)x;
            ram[0x1D] = (byte)y;
            int defence = ram[Hp + y];
            if (y >= 0x0A && ram[0x67C + y] < 0x80)
            {
                defence += ClassicCpuSpace.Bank06(rom, 0xB03C + (ram[0x4FD + y] & 0x03));
                if (defence > 0xFF) defence = 0xFF;
            }
            ram[0x20] = (byte)defence;

            int movement = phase == null ? ram[Movement + x] & 0x7F : phase.ContactMovement;
            if (movement == 0x23)
            {
                // 9DE2
                y = ram[0x1D];
                if ((ram[State + y] & 0x08) == 0) return false;
                ClassicSoundEffects.Request(ram, 0x36, rom);              // the driver preserves X/Y
                SetMovement(ram, y, 0x2D);
                Finish(ram, x, y);
                return true;
            }

            int kind = movement == 0x22 || movement == 0x3B || movement == 0x42 ? 0 : 1;
            ram[0x1E] = (byte)(kind << 2);
            int index = ram[0x1E];
            int sound = Table(rom, 0x9EA0 + index);
            if ((sound & 0x80) == 0) ClassicSoundEffects.Request(ram, (byte)sound, rom);

            int attack = ram[Hp + x] + Table(rom, 0x9E9F + index);
            ram[0x1F] = (byte)(attack > 0xFF ? 0xFF : attack);
            LoseHp(ram, ram[0x1C], Table(rom, 0x9E9E + index));
            LoseHp(ram, ram[0x1D], Table(rom, 0x9E9D + ram[0x1E]));

            if (ram[0x1F] < ram[0x20])
            {
                // 9E54: the attacker loses.
                KnockDown(ram, ram[0x1C]);
                y = ram[0x1D];
                if (y >= 0x0A) return true;
                KnockDown(ram, y);
                Finish(ram, x, y);
                return true;
            }

            // 9DF8: the attacker wins.
            if (x < 0x0A) GoalEvent(ram, x, rom);
            SetMovement(ram, ram[0x1D], 0x3C);
            Finish(ram, x, ram[0x1D]);
            return true;
        }

        // 9DFC..9E47
        private static void GoalEvent(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int y = ram[0x1D];
            ram[0x1E] = (byte)(y & 1);
            if (Table(rom, 0x9E6B + ram[0x1E]) != ram[0x327 + y]) return;
            if (y == ram[0x4D6]) return;
            if ((ram[State + y] & 0x40) != 0) return;
            if ((ram[0x5C] & 0x40) != 0) return;
            int k = 0;
            if (ram[0x360 + x] == 0)
            {
                k = 1;
                if (ram[0x34D + x] < 0x80) k = 2;
            }
            int variant = Table(rom, 0x9E6D + k);
            if ((variant & 0x80) != 0) return;
            bool inside = MatchFact.Foul(ram, x, y, variant);
            ram[0x55B] = inside && ClassicStepState.Current?.Rules?.Netplay == true && (ram[0x57] & 0x20) == 0
                ? ClassicKickoffSetup.PenaltyRestart : (byte)variant;
            int team = ram[0x1E] ^ 1;
            ram[0x52A + team] |= 0x01;
            ram[0x5C] |= 0x60;
            ClassicSoundEffects.Request(ram, 0x2D, rom);
        }

        // 9E62: 9E8B, then A2D7 with A = $FF.
        private static void Finish(Span<byte> ram, int x, int y)
        {
            if (((ram[0x4A3 + x] ^ ram[0x4A3 + y]) & 0x80) == 0) ram[Movement + y]++;
            AdjustControl(ram, y, 0xFF);
        }

        // 9E71
        private static void KnockDown(Span<byte> ram, int y) =>
            SetMovement(ram, y, ram[State + y] >= 0x80 ? 0x3C : 0x2D);

        // 9E7C
        private static void SetMovement(Span<byte> ram, int y, int movement)
        {
            ram[Movement + y] = (byte)movement;
            ram[0x94 + y] = 0;
            ram[0x87 + y] = 0;
            ram[0x46C + y] = 0;
        }

        // 9EA5
        private static void LoseHp(Span<byte> ram, int y, int amount)
        {
            ram[0x21] = (byte)amount;
            int hp = ram[Hp + y] - amount;
            ram[Hp + y] = (byte)(hp < 0 ? 0 : hp);
        }

        /// <summary>06:A2D7: low nibble of $0650+Y += A (8-bit), negative → 0, ≥ $10 → $0F.</summary>
        public static void AdjustControl(Span<byte> ram, int y, int a)
        {
            ram[0x1C] = (byte)a;
            int sum = ((ram[0x650 + y] & 0x0F) + a) & 0xFF;
            if ((sum & 0x80) != 0) sum = 0;
            else if (sum >= 0x10) sum = 0x0F;
            ram[0x1C] = (byte)sum;
            ram[0x650 + y] = (byte)((ram[0x650 + y] & 0xF0) | sum);
        }

        /// <summary>06:9EBF.</summary>
        public static void LandOnTeammate(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            int x = objectIndex;
            if ((ram[0x5C] & 0x40) != 0 || x >= 0x0A || ram[0x650 + x] >= 0x80) return;
            if (ram[0x42E + x] < 0x80 || ram[0x399 + x] >= 0x80 || (ram[State + x] & 0x40) != 0) return;
            int y = ClassicBallCollision.FindTeammateContact(ram, x, rom);
            if (y < 0) return;
            if (y >= 0x0A) { Land(ram, x, 0x56); return; }
            ram[0x1C] = (byte)x;
            if (((y ^ x) & 1) != 0) { Land(ram, x, 0x56); return; }
            if (ram[0x650 + y] < 0x80 || ram[State + y] >= 0x80 || (ram[State + y] & 0x01) != 0) return;
            if ((ram[Movement + y] & 0x7F) == 0x14) return;
            ram[0x4CA + x] = (byte)y;
            int dz = (ram[0x386 + x] - ram[0x386 + y]) & 0xFF;
            if ((dz & 0x80) != 0) return;
            if (dz < 0x18)
            {
                ram[0x3F6 + x] = ram[0x3F6 + y];
                ram[0x3E8 + x] = ram[0x3E8 + y];
                ram[0x412 + x] = ram[0x412 + y];
                ram[0x404 + x] = ram[0x404 + y];
                if ((ram[State + x] & 0x40) == 0) { Land(ram, x, 0x56); return; }
            }
            else if ((ram[State + x] & 0x40) == 0)
            {
                ram[State + y] |= 0x01;
                Land(ram, x, 0x14);
                return;
            }

            // 9F48
            ram[0x4D6] = (byte)y;
            ram[0x465] = 0x09;
            ram[Movement + y] = 0x0B;
            Land(ram, x, 0x56);
        }

        // 9F64
        private static void Land(Span<byte> ram, int x, int movement)
        {
            ram[Movement + x] = (byte)movement;
            ram[0x94 + x] = 0;
            ram[0x87 + x] = 0;
        }

        private static int Table(ClassicPrgRom rom, int address) => ClassicCpuSpace.Bank06(rom, address);
    }
}
