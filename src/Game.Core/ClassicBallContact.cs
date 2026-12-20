using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 06:AD41 ball-contact response and its helpers (AF50, AF63, 9EA5, 9E8B, B044,
    /// B05D, B07B, A2D7). This is where a touched ball changes owner ($04D6) and
    /// movement. Stack tricks of the original (PLA/PLA early exits, the EC8F jump
    /// table) are represented as early returns.
    /// </summary>
    public static class ClassicBallContact
    {
        private static readonly ushort[] Targets = { 0xAD73, 0xAD73, 0xAD98, 0xADAA, 0xADBC, 0xADC9, 0xAEAA, 0xAF36 };

        /// <summary>
        /// 06:AD41 with X = ball object and Y = touching object. Returns the original Y register at
        /// RTS, which callers such as 06:B217 compare with the owner: the touching object, the ball
        /// movement just stored, or the original table/jump index on early exits.
        /// </summary>
        public static int Apply(Span<byte> ram, int ballIndex, int playerIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, ballIndex);
            ClassicActionTransition.Validate(ram, playerIndex);
            int x = ballIndex, y = playerIndex;
            ram[0x1D] = (byte)y;
            ram[0x1C] = (byte)(y >= 0x0A && ram[0x67C + y] < 0x80 ? 1 : 0);
            int index = (((ClassicBallCollision.BallContactMovement(ram, y) << 1) & 0xFF) + ram[0x1C]) & 0xFF;
            int category = ClassicCpuSpace.Bank06(rom, 0xB097 + index);
            if (category >= 0x80) return index;
            if (category >= Targets.Length) throw new NotSupportedException($"AD41 jump index {category} is outside the original table.");
            // 07:EC8F leaves the selected target in $0C/$0D.
            ram[0x0C] = (byte)Targets[category]; ram[0x0D] = (byte)(Targets[category] >> 8);
            switch (category)
            {
                case 0: case 1: return Claim(ram, category * 2 + 2, rom);
                case 2: Sound(ram, 0x20, rom); return Block(ram, x, rom) ? ram[0x1D] : Take(ram, 4, rom);
                case 3: Sound(ram, 0x23, rom); return Block(ram, x, rom) ? ram[0x1D] : Take(ram, 0x0A, rom);
                case 4: return Block(ram, x, rom) ? ram[0x1D] : Take(ram, 0x0C, rom);
                case 5: return FieldPlayer(ram, x, rom);
                case 6: return Keeper(ram, x, rom);
                default: return Deflect(ram, x, rom);
            }
        }

        private static int Take(Span<byte> ram, byte movement, ClassicPrgRom rom)
        {
            ram[0x4D6] = ram[0x1D];
            return SetBall(ram, movement, rom);
        }

        private static bool Lunging(int movement) => movement == 0x20 || movement == 0x21 || movement == 0x1D;

        /// <summary>AD73.</summary>
        private static int Claim(Span<byte> ram, int jumpY, ClassicPrgRom rom)
        {
            if (ram[0x510] != 0) return jumpY; // Y left by 07:EC8F
            if (ram[0x4C9] != 0 && ram[0x1D] == ram[0x4D6]) return ram[0x1D];
            if (!(ClassicStepState.CurrentSupers is { } supers)) return Take(ram, 5, rom);
            ram[0x4D6] = ram[0x1D];
            supers.OneTouch(ram);                                                 // E23.b: T358's $6730 at AD86
            return SetBall(ram, 5, rom);
        }

        /// <summary>ADC9..AEA9.</summary>
        private static int FieldPlayer(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if (Restricted(ram, rom)) return 0x13;
            if (Block(ram, x, rom)) return ram[0x1D];
            int y = ram[0x1D];
            int ball = ram[0x465] & 0x7F;
            int movement = ClassicBallCollision.BallContactMovement(ram, y) & 0x7F;
            switch (ball)
            {
                case 9: return y;
                case 0x0A:
                    if (!Lunging(movement) && ram[0x486 + y] < 0x80) return y;
                    break;
                case 3:
                    if (y == ram[0x4D6]) return y;
                    break;
                case 0x15:
                    if (ram[0x486 + y] < 0x80) return y;
                    break;
            }
            ram[0x4D6] = (byte)y;
            if (ClassicStepState.Current?.Rules?.PrioritizeBallOwner == true) EndCallOnPickup(ram, y, movement);
            if (ram[0x486 + y] >= 0x80)
            {
                if (ram[0x492] < 0x80 && ram[0x42E + y] >= 0x80)
                {
                    Sound(ram, 0x43, rom);
                    SetMovement(ram, y, 2);
                    return SetBall(ram, (ram[0x5C] & 0x40) != 0 ? (byte)0x11 : (byte)0x12, rom);
                }
                CopyWetVelocity(ram, y);
                Sound(ram, 0x23, rom);
                return SetBall(ram, 9, rom);
            }
            bool landHigh = false;
            if (ram[0x50D] >= 0x80)
            {
                if (movement == 1) FaceBall(ram, y);
            }
            else if (movement != 0x20)
            {
                if (movement == 0x21 || movement == 0x1D) landHigh = true;
                else if (movement == 1) FaceBall(ram, y);
            }
            byte heightLow = ram[0x386 + x];
            if (landHigh)
            {
                if (heightLow >= 0x80 || heightLow == 0) return SetBall(ram, 3, rom);
                CopyWetVelocity(ram, y);
                Sound(ram, 0x23, rom);
                SetMovement(ram, y, 0x26);
                return SetBall(ram, 0x15, rom);
            }
            if (heightLow == 0) return SetBall(ram, 3, rom);
            CopyWetVelocity(ram, y);
            SetMovement(ram, y, 0x0B);
            Sound(ram, 0x23, rom);
            return SetBall(ram, 9, rom);
        }

        // E32.n: contact follows this player's animation. Close a call made without
        // the ball immediately, including the frame before a high reception starts.
        private static void EndCallOnPickup(Span<byte> ram, int player, int movement)
        {
            if (ram[0x650 + player] >= 0x80 || (ram[0x5C] & 0x40) != 0) return;
            int queued = ram[0x479 + player];
            if (queued == 0x11) ram[0x479 + player] = 0xFF;
            if (movement != 0x11) return;
            ClassicActionTransition.InitializeMovement(ram, player, 1);
            ram[0x74 + player] &= 0x80; // neutral frame, keep facing
            // A queued idle/walk/run would skip the first pad poll with the ball.
            if (queued == 1 || queued == 0x20 || queued == 0x21) ram[0x479 + player] = 0xFF;
        }

        /// <summary>AEAA..AF35.</summary>
        private static int Keeper(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if (Block(ram, x, rom)) return ram[0x1D];
            ram[0x4D6] = ram[0x1D];
            if (Restricted(ram, rom)) return 0x13;
            if ((ram[0x5C] & 0x40) != 0) return ram[0x1D];
            Sound(ram, 0x26, rom);
            int y = ram[0x1D];
            ram[0x4D6] = (byte)y;
            CopyWetVelocity(ram, y);
            if (ram[0x4F0] != 0)
            {
                int skill = ram[0x4FD + y] & 3;
                if (NesRandom.Next(ram) < ClassicCpuSpace.Bank06(rom, 0xB040 + skill))
                {
                    if (ram[0x486 + y] < 0x80) SetMovement(ram, y, 0x11);
                    return SetBall(ram, 0x17, rom);
                }
            }
            ram[0x492] |= 0x40;
            if ((ram[0x57] & 0x20) != 0) ram[0x5C] = 0x40;
            int movement = ram[0x459 + y] & 0x7F;
            if (ram[0x486 + y] >= 0x80) { if (movement != 0x3F) SetMovement(ram, y, 0x40); }
            else if (movement != 0x29) SetMovement(ram, y, 0x0C);
            ram[0x492] = 0x40;
            AdjustControl(ram, y, 2);
            return SetBall(ram, 0x0F, rom);
        }

        /// <summary>AF36.</summary>
        private static int Deflect(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int y = ram[0x1D];
            if (((ram[0x3F6 + x] ^ ram[0x4A3 + y]) & 0x80) == 0) return y;
            ram[0x4D6] = (byte)y;
            Sound(ram, 0x26, rom);
            return SetBall(ram, 0x10, rom);
        }

        /// <summary>AF50. True when the original pops its return address and finishes AD41.</summary>
        private static bool Restricted(Span<byte> ram, ClassicPrgRom rom)
        {
            if ((ram[0x5C] & 0x0C) == 0) return false;
            ram[0x4D6] = ram[0x1D];
            SetBall(ram, 0x13, rom);
            return true;
        }

        /// <summary>AF63..B02F. Shot-power duel; true when the original exits AD41 through B02A.</summary>
        private static bool Block(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            int y;
            if (ram[0x525] != 0 && ram[0x492] >= 0x80)
            {
                if ((ram[0x4F0] | ram[0x4C9]) == 0) y = 3;
                else if (!Duel(ram, out y)) return true;
            }
            else
            {
                if ((ram[0x4F0] | ram[0x4C9]) == 0) return false;
                if (!Duel(ram, out y)) return true;
            }
            // AF9C
            ram[0x1E] = (byte)y;
            bool carry = false;
            int a = ClassicCpuSpace.Adc((y << 1) & 0xFF, ram[0x1E], ref carry);
            ram[0x1E] = (byte)a;
            y = a;
            a = ClassicCpuSpace.Bank06(rom, 0xB030 + y);
            if (ram[0x50D] >= 0x80) { carry = false; a = ClassicCpuSpace.Adc(a, 1, ref carry); }
            ram[0x1E] = (byte)y;
            if (ram[0x525] != 0)
            {
                y = 9; ram[0x1E] = 9;
                a = ClassicCpuSpace.Adc(a, 1, ref carry);
            }
            int player = ram[0x1D];
            Damage(ram, player, a);
            Damage(ram, 0x0C, 8);
            a = ram[0x4E4 + player];
            bool take;
            if (player >= 0x0A)
            {
                // AFD2: A is reloaded from $067C+Y; a negative value is then compared as if it were HP.
                a = ram[0x67C + player];
                if (a < 0x80)
                {
                    carry = false;
                    a = ClassicCpuSpace.Adc(ClassicCpuSpace.Bank06(rom, 0xB03C + (ram[0x4FD + player] & 3)), ram[0x4E4 + player], ref carry);
                    if (a >= ram[0x4F0]) return false;
                    take = (ram[0x300] & 1) == 0;
                }
                else take = a >= ram[0x4F0];
            }
            else take = a >= ram[0x4F0];
            if (take)
            {
                MatchFact.Contact(ram, player, 0x17);
                ClassicBallMotion.ResetPower(ram);
                ram[0x465] = 0x17;
                ram[0x4D6] = (byte)player;
            }
            y = ram[0x1E];
            Sound(ram, ClassicCpuSpace.Bank06(rom, 0xB032 + y), rom);
            SetMovement(ram, ram[0x1D], ClassicCpuSpace.Bank06(rom, 0xB031 + y));
            player = ram[0x1D];
            if (ram[0x459 + player] == 6)
            {
                if (ram[0x4F0] == 0) ram[0x525] = 0x10;
            }
            else KnockBack(ram, x, player);
            return true;
        }

        /// <summary>AF85..AF9B. False when the touching object is already the owner (B02A exit).</summary>
        private static bool Duel(Span<byte> ram, out int y)
        {
            y = 0;
            if (ram[0x1D] == ram[0x4D6]) return false;
            if (ram[0x510] != 0) { y = ram[0x510] >= 4 ? 2 : 1; }
            return true;
        }

        /// <summary>9EA5: HP[Y] -= A, clamped at zero; $21 = A.</summary>
        private static void Damage(Span<byte> ram, int y, int amount)
        {
            ram[0x21] = (byte)amount;
            int hp = ram[0x4E4 + y] - amount;
            ram[0x4E4 + y] = (byte)(hp < 0 ? 0 : hp);
        }

        /// <summary>9E8B: same facing as the ball advances the player's movement number.</summary>
        private static void KnockBack(Span<byte> ram, int x, int y)
        {
            if (((ram[0x4A3 + x] ^ ram[0x4A3 + y]) & 0x80) != 0) return;
            ram[0x459 + y]++;
        }

        /// <summary>B044: face toward the ball's X (high/low byte comparison only).</summary>
        private static void FaceBall(Span<byte> ram, int y)
        {
            int d = ((ram[0x320] | ram[0x333] << 8) - (ram[0x314 + y] | ram[0x327 + y] << 8)) & 0xFFFF;
            ram[0x4A3 + y] = (byte)(d >= 0x8000 ? 0x80 : 0);
        }

        /// <summary>B05D: a wet ball passes its planar velocity to the player.</summary>
        private static void CopyWetVelocity(Span<byte> ram, int y)
        {
            if (ram[0x50D] < 0x80) return;
            ram[0x3E8 + y] = ram[0x3F4]; ram[0x3F6 + y] = ram[0x402];
            ram[0x404 + y] = ram[0x410]; ram[0x412 + y] = ram[0x41E];
        }

        /// <summary>B07B: set movement if different; clears animation counters. $1E receives the movement.</summary>
        internal static void SetMovement(Span<byte> ram, int y, byte movement)
        {
            ram[0x1E] = movement;
            if ((ram[0x459 + y] & 0x7F) == movement) return;
            ram[0x459 + y] = movement;
            ram[0x87 + y] = ram[0x94 + y] = ram[0x46C + y] = 0;
        }

        /// <summary>A2D7: add to the low nibble of $0650+Y, clamped to 0..15.</summary>
        private static void AdjustControl(Span<byte> ram, int y, int delta)
        {
            ram[0x1C] = (byte)delta;
            int a = ((ram[0x650 + y] & 0x0F) + delta) & 0xFF;
            a = a >= 0x80 ? 0 : a >= 0x10 ? 0x0F : a;
            ram[0x1C] = (byte)a;
            ram[0x650 + y] = (byte)((ram[0x650 + y] & 0xF0) | a);
        }

        /// <summary>AD8B: ball movement and its state byte from tbl_AC4D.</summary>
        /// <summary>AD8B. Returns Y = movement (TAY).</summary>
        private static int SetBall(Span<byte> ram, byte movement, ClassicPrgRom rom)
        {
            MatchFact.Contact(ram, ram[0x4D6], movement);
            ram[0x465] = movement;
            ram[0x492] = ClassicCpuSpace.Bank06(rom, 0xAC4D + movement);
            return movement;
        }

        private static void Sound(Span<byte> ram, byte id, ClassicPrgRom rom) => ClassicSoundEffects.Request(ram, id, rom);
    }
}
