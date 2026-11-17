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
            ClassicActionTransition.Validate(ram, x);
            if (ram[0x459 + x] < 0x80) ClassicActionTransition.InitializeMovement(ram, x, ram[0x459 + x]);
            int owner = FollowOwner(ram, x, rom);
            if (ram[0x399 + x] < 0x80)
                ram[0x399 + x] = ram[0x386 + x] = ram[0x373 + x] = ram[0x42E + x] = ram[0x420 + x] = 0;
            if (ram[0x486 + owner] >= 0x80) ram[0x485] = 1;
            ClassicBallMotion.AnimateRoll(ram, x, rom);
        }

        /// <summary>
        /// 06:8E50: 9927 when fresh; 972F; animation $0074,X := 4; when $050D != 0: $0087,X++ and
        /// animation 5 while it is below 4, then $050D := 0. When the owner's movement is started
        /// (bit 7) and not 2: ball movement $0465 := $11 and animation 0.
        /// </summary>
        internal static void Run8E50(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, x);
            if (ram[0x459 + x] < 0x80) ClassicActionTransition.InitializeMovement(ram, x, ram[0x459 + x]);
            int owner = FollowOwner(ram, x, rom);
            ram[0x74 + x] = 4;
            if (ram[0x50D] != 0)
            {
                ram[0x87 + x]++;
                if (ram[0x87 + x] < 4) ram[0x74 + x] = 5;
                ram[0x50D] = 0;
            }
            byte m = ram[0x459 + owner];
            if (m >= 0x80 && (m & 0x7F) != 2)
            {
                ram[0x465] = 0x11;
                ram[0x74 + x] = 0;
            }
        }

        /// <summary>06:972F: 977B; vertical position/velocity cleared on surface 0; the ball takes the
        /// owner's ($04D6) X, Y + 1 and planar velocity. Returns Y = owner.</summary>
        private static int FollowOwner(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicBallPass.UpdateSurface(ram, x, rom);
            if (ram[0x130 + x] == 0) ram[0x373 + x] = ram[0x386 + x] = ram[0x399 + x] = 0;
            int y = ram[0x4D6];
            ram[0x314 + x] = ram[0x314 + y];
            ram[0x327 + x] = ram[0x327 + y];
            int pos = (ram[0x34D + y] | ram[0x360 + y] << 8) + 1;
            ram[0x34D + x] = (byte)pos;
            ram[0x360 + x] = (byte)(pos >> 8);
            ram[0x3E8 + x] = ram[0x3E8 + y];
            ram[0x3F6 + x] = ram[0x3F6 + y];
            ram[0x404 + x] = ram[0x404 + y];
            ram[0x412 + x] = ram[0x412 + y];
            return y;
        }
    }
}
