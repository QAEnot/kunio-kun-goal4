using System;

namespace Kunio.Game.Core
{
    public static partial class ClassicBallMovementTable
    {
        private static readonly bool R8E21 = Add(0x8E21, Ball8E21.Run8E21);
        private static readonly bool R8E50 = Add(0x8E50, Ball8E21.Run8E50);
    }

    /// <summary>Ball handlers 06:8E21 ($11) and 06:8E50 ($12); both follow the owner through 972F.</summary>
    internal static class Ball8E21
    {
        /// <summary>06:8E21: 9927 when fresh; 972F; when $0399 is not negative the vertical state
        /// ($0399, $0386, $0373, $042E, $0420) is cleared; $0485 := 1 when the owner's $0486 bit 7 is
        /// set; 9642.</summary>
        internal static void Run8E21(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).Movement < 0x80) ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
            int owner = FollowOwner(ram, x, rom);
            if (cpu.Slot(x).ZHigh < 0x80)
                cpu.Slot(x).ZHigh = cpu.Slot(x).ZLow = cpu.Slot(x).ZFraction = cpu.Slot(x).VelocityZHigh = cpu.Slot(x).VelocityZLow = 0;
            if (cpu.Slot(owner).StateFlags >= 0x80) cpu.Ball.QueuedAction = 1;
            ClassicBallMotion.AnimateRoll(ram, x, rom);
        }

        /// <summary>
        /// 06:8E50: 9927 when fresh; 972F; animation $0074,X := 4; when $050D != 0: $0087,X++ and
        /// animation 5 while it is below 4, then $050D := 0. When the owner's movement is started
        /// (bit 7) and not 2: ball movement $0465 := $11 and animation 0.
        /// </summary>
        internal static void Run8E50(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).Movement < 0x80) ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
            int owner = FollowOwner(ram, x, rom);
            cpu.Slot(x).Animation = 4;
            if (cpu.WetTimer != 0)
            {
                cpu.Slot(x).AnimationTimer++;
                if (cpu.Slot(x).AnimationTimer < 4) cpu.Slot(x).Animation = 5;
                cpu.WetTimer = 0;
            }
            byte m = cpu.Slot(owner).Movement;
            if (m >= 0x80 && (m & 0x7F) != 2)
            {
                cpu.Ball.Movement = 0x11;
                cpu.Slot(x).Animation = 0;
            }
        }

        /// <summary>06:972F: 977B; vertical position/velocity cleared on surface 0; the ball takes the
        /// owner's ($04D6) X, Y + 1 and planar velocity. Returns Y = owner.</summary>
        private static int FollowOwner(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicBallPass.UpdateSurface(ram, x, rom);
            if (cpu.Slot(x).Surface == 0) cpu.Slot(x).ZFraction = cpu.Slot(x).ZLow = cpu.Slot(x).ZHigh = 0;
            int y = cpu.LastOwner;
            cpu.Slot(x).XLow = cpu.Slot(y).XLow;
            cpu.Slot(x).XHigh = cpu.Slot(y).XHigh;
            int pos = (cpu.Slot(y).Y) + 1;
            cpu.Slot(x).YLow = (byte)pos;
            cpu.Slot(x).YHigh = (byte)(pos >> 8);
            cpu.Slot(x).VelocityXLow = cpu.Slot(y).VelocityXLow;
            cpu.Slot(x).VelocityXHigh = cpu.Slot(y).VelocityXHigh;
            cpu.Slot(x).VelocityYLow = cpu.Slot(y).VelocityYLow;
            cpu.Slot(x).VelocityYHigh = cpu.Slot(y).VelocityYHigh;
            return y;
        }
    }
}
