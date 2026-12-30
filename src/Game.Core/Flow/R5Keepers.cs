using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>R5 Turbo, E28.f/g. The CPU chooses an order, then an action at its next decision tick.</summary>
    internal static class R5Keepers
    {
        // 06:936A -> 07:BCBA. Outside the zone a keeper can always jump.
        // Inside, the signed high byte has to point toward this goal.
        internal static bool CanJumpForBall(ReadOnlySpan<byte> ram, int side)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.Team(side).KeeperInArea >= 0x80) return true;
            int vx = cpu.Ball.VelocityXHigh;
            return vx != 0 && vx != 0xFF && (vx >> 7) != side;
        }

        // FE:D556, after the temporary anchor has been restored.
        internal static int PositionClass(Span<byte> ram, int keeper)
        {
            var cpu = ClassicImage.From(ram);
            int owner = cpu.LastOwner & 1;
            if (owner != (keeper & 1) && cpu.Team(owner).SideFlags >= 0x80 && cpu.Ball.ZLow >= 0x18 &&
                ClassicAiMath.Distance(ram, 12, keeper) < 0x60) return 0;
            return ClassicAiTeam.TopBits(ram, keeper);
        }

        // Measured displacement in pixels relative to the stock keeper slots.
        // Each goal has three profiles (classes 1 and 2 share the middle one).
        // Columns run from the upper touch line to the lower one in local angles.
        private static readonly (int X, int Y)[,] Offsets =
        {
            { (-2,-4), (0,-2), (0,-6), (0,-5), (0,1), (0,0), (0,0), (-4,7) },
            { (0,-10), (0,-9), (0,-10), (0,-6), (0,0), (0,0), (0,0), (0,0) },
            { (0,0), (0,0), (-11,-17), (0,-13), (0,0), (-4,0), (0,-15), (0,-20) },
            { (0,-14), (0,-14), (0,-2), (0,-6), (0,0), (0,3), (0,2), (2,6) },
            { (2,-5), (0,0), (7,-4), (4,-6), (0,0), (0,0), (0,0), (0,3) },
            { (0,1), (18,3), (9,-7), (16,-3), (-4,-3), (0,0), (0,-4), (-12,-1) }
        };

        internal static void AdjustPosition(Span<byte> ram, int keeper, int kind, int sector)
        {
            var cpu = ClassicImage.From(ram);
            int profile = kind == 0 ? 0 : kind == 3 ? 2 : 1;
            var delta = Offsets[3 * (keeper & 1) + profile, sector];
            cpu.Slot(keeper).TargetXLow = (byte)(cpu.Slot(keeper).TargetXLow + delta.X);
            cpu.Slot(keeper).TargetYLow = (byte)(cpu.Slot(keeper).TargetYLow + delta.Y);
        }

        // 07:A452–A4A6 and FE:D410. High possession uses the same $38
        // limit for all four keeper classes, even outside the keeper zone.
        internal static bool RunsOut(ReadOnlySpan<byte> ram, int side, int distance, byte classLimit)
        {
            var cpu = ClassicImage.From(ram);
            int ownerSide = cpu.LastOwner & 1;
            if (ownerSide != side && cpu.Team(ownerSide).SideFlags >= 0x80 && cpu.Ball.ZLow >= 0x20)
                return distance <= 0x38;
            return cpu.Team(side).KeeperInArea < 0x80 && distance <= classLimit;
        }

        // FE:D420, called from 07:A66E. True skips the slow-ball positioning branch.
        internal static bool Incoming(Span<byte> ram, int side)
        {
            var cpu = ClassicImage.From(ram);
            int move = cpu.Ball.Movement & 0x7F;
            if (move == 5 || move == 0x0A) return true;
            if (move != 4 && move != 6 && move != 8) return false;
            if (ClassicAiMath.Distance(ram, 12, 10 + side) >= 0x40) return true;
            int rise = unchecked((sbyte)cpu.Ball.VelocityZHigh);
            return move != 6 && (rise < -5 || rise >= 3);
        }

        // 07:A6E0–A790, A8B0. The left and right branches differ for a ball already behind the keeper.
        internal static void React(Span<byte> ram, int side)
        {
            var cpu = ClassicImage.From(ram);
            int vx = cpu.Ball.VelocityXHigh;
            bool right = vx < 0x80 && (side == 1 || (cpu.Mode & 0x20) != 0);
            if (!right && (side != 0 || (vx > 0 && vx < 0x80))) return;
            int keeper = 10 + side;
            int dx = (cpu.Slot(keeper).X) - (cpu.Ball.X);
            if (!right) dx = -dx;
            if (dx >= 256) return;
            if (dx < 0)
            {
                dx &= 0xFF;
                if (right && dx < 0xE8) return;
                if (right || dx < 0xE8) dx = 0;
            }
            int dy = (cpu.Slot(keeper).Y) - (cpu.Ball.Y);
            cpu.Scratch[0x1C] = (byte)dx;
            cpu.Scratch[0x1E] = unchecked((byte)(dy < 0 ? -dy : dy));
            cpu.Slot(10 + side).AiOrder = Order(ram, side);
        }

        // 07:AC50. Each axis uses its own absolute velocity high byte, with strict bounds.
        internal static byte Order(Span<byte> ram, int side)
        {
            var cpu = ClassicImage.From(ram);
            bool special = cpu.ShotPhase != 0;
            if (cpu.Scratch[0x1C] < Reach(cpu.Ball.VelocityXHigh, special) && cpu.Scratch[0x1E] < Reach(cpu.Ball.VelocityYHigh, special))
                return cpu.Team(side).KeeperInArea >= 0x80 ? (byte)0x26 : (byte)0x0E;
            if ((cpu.Mode & 3) == 0 && side == 1 && NesRandom.Next(ram) < 0xA0) return 0;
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
            var cpu = ClassicImage.From(ram);
            if ((cpu.Ball.Health | cpu.Ball.ActionTimer) == 0) return true;
            int bonus = (cpu.Slot(x).Behavior & 3) switch { 0 => 20, 1 => 15, 2 => 12, _ => 8 };
            return ((cpu.Slot(x).Health + bonus) & 255) >= cpu.Ball.Health;
        }

        // 07:ACF0, low byte only.
        internal static int Height(ReadOnlySpan<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            return (cpu.Ball.ZLow + (cpu.Ball.VelocityZHigh < 128 ? 4 * cpu.Ball.VelocityZHigh : 0)) & 255;
        }

        // 07:AB90 and AD24. A close save can stop the keeper's run.
        internal static void CloseSave(Span<byte> ram, int x, int height, bool catchable)
        {
            var cpu = ClassicImage.From(ram);
            cpu.Slot(x).NewAngle = 0xFF;
            bool highClass = cpu.Slot(x).Behavior >= 0x80;
            byte action;
            if (!catchable) action = height < 0x1D ? (byte)0x22 : (byte)0x54;
            else if (highClass && height < 0x1B) action = 0x22;
            else action = highClass && cpu.Ball.ActionTimer != 0 ? (byte)0x54 : (byte)0x52;
            cpu.Slot(x).QueuedAction = action;
            if (action != 0x52 || height < 0x1B) return;
            if (cpu.Slot(x).StateFlags < 0x80)
                cpu.Slot(x).VelocityXLow = cpu.Slot(x).VelocityXHigh = cpu.Slot(x).VelocityYLow = cpu.Slot(x).VelocityYHigh = 0;
            cpu.Slot(x).NewAngle = cpu.Scratch[0x1E] >= 0x80 ? (byte)0x80 : (byte)0;
        }
    }
}
