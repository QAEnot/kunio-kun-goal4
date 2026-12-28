using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>R5 Turbo, E28.f/g. The CPU chooses an order, then an action at its next decision tick.</summary>
    internal static class R5Keepers
    {
        // FE:D420, called from 07:A66E. True skips the slow-ball positioning branch.
        internal static bool Incoming(Span<byte> ram, int side)
        {
            int move = ram[0x465] & 0x7F;
            if (move == 5 || move == 0x0A) return true;
            if (move != 4 && move != 6 && move != 8) return false;
            if (ClassicAiMath.Distance(ram, 12, 10 + side) >= 0x40) return true;
            int rise = unchecked((sbyte)ram[0x43A]);
            return move != 6 && (rise < -5 || rise >= 3);
        }

        // 07:A6E0–A790, A8B0. The left and right branches differ for a ball already behind the keeper.
        internal static void React(Span<byte> ram, int side)
        {
            int vx = ram[0x402];
            bool right = vx < 0x80 && (side == 1 || (ram[0x57] & 0x20) != 0);
            if (!right && (side != 0 || (vx > 0 && vx < 0x80))) return;
            int keeper = 10 + side;
            int dx = (ram[0x314 + keeper] | ram[0x327 + keeper] << 8) - (ram[0x320] | ram[0x333] << 8);
            if (!right) dx = -dx;
            if (dx >= 256) return;
            if (dx < 0)
            {
                dx &= 0xFF;
                if (right && dx < 0xE8) return;
                if (right || dx < 0xE8) dx = 0;
            }
            int dy = (ram[0x34D + keeper] | ram[0x360 + keeper] << 8) - (ram[0x359] | ram[0x36C] << 8);
            ram[0x1C] = (byte)dx;
            ram[0x1E] = unchecked((byte)(dy < 0 ? -dy : dy));
            ram[0x666 + side] = Order(ram, side);
        }

        // 07:AC50. Each axis uses its own absolute velocity high byte, with strict bounds.
        internal static byte Order(Span<byte> ram, int side)
        {
            bool special = ram[0x510] != 0;
            if (ram[0x1C] < Reach(ram[0x402], special) && ram[0x1E] < Reach(ram[0x41E], special))
                return ram[0x686 + side] >= 0x80 ? (byte)0x26 : (byte)0x0E;
            if ((ram[0x57] & 3) == 0 && side == 1 && NesRandom.Next(ram) < 0xA0) return 0;
            return 5;
        }

        // Piecewise increments in the two 32-entry ranges at 07:AC9A and ACBA.
        // Keep their final saturated reach for custom shots beyond the measured range.
        private static int Reach(int velocity, bool special)
        {
            int speed = velocity >= 128 ? 256 - velocity : velocity;
            if (speed >= 29) return 255;
            int limit = (special ? 20 : 12) + 4 * speed;
            if (speed >= (special ? 1 : 10)) limit += 4;
            if (speed > 22) limit += 4 * (speed - 22);
            return limit;
        }

        // 07:AB63 uses the low two class bits, including the ADC wrap before CMP.
        internal static bool CanCatch(ReadOnlySpan<byte> ram, int x)
        {
            if ((ram[0x4F0] | ram[0x4C9]) == 0) return true;
            int bonus = (ram[0x4FD + x] & 3) switch { 0 => 20, 1 => 15, 2 => 12, _ => 8 };
            return ((ram[0x4E4 + x] + bonus) & 255) >= ram[0x4F0];
        }

        // 07:ACF0, low byte only.
        internal static int Height(ReadOnlySpan<byte> ram) =>
            (ram[0x392] + (ram[0x43A] < 128 ? 4 * ram[0x43A] : 0)) & 255;

        // 07:AB90 and AD24. A close save can stop the keeper's run.
        internal static void CloseSave(Span<byte> ram, int x, int height, bool catchable)
        {
            ram[0x4B0 + x] = 0xFF;
            bool highClass = ram[0x4FD + x] >= 0x80;
            byte action;
            if (!catchable) action = height < 0x1D ? (byte)0x22 : (byte)0x54;
            else if (highClass && height < 0x1B) action = 0x22;
            else action = highClass && ram[0x4C9] != 0 ? (byte)0x54 : (byte)0x52;
            ram[0x479 + x] = action;
            if (action != 0x52 || height < 0x1B) return;
            if (ram[0x486 + x] < 0x80)
                ram[0x3E8 + x] = ram[0x3F6 + x] = ram[0x404 + x] = ram[0x412 + x] = 0;
            ram[0x4B0 + x] = ram[0x1E] >= 0x80 ? (byte)0x80 : (byte)0;
        }
    }
}
