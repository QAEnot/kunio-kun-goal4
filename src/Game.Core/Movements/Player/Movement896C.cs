using System;

namespace Kunio.Game.Core
{
    public static partial class ClassicPlayerMovementTable
    {
        private static readonly bool R896C = Add(0x896C, Movement896C.Run);
    }

    /// <summary>
    /// Player handler 06:896C (movements $49, $4B, $4D, $4F; no movement-dependent code).
    /// On entry: 9927, sound $3C, vertical velocity $0420/$042E := 0, timer $04BD := ($05FD + 2) · 4.
    /// Every step: 8B6C when $04BD is 0, then A133 and the 8A1F tail.
    /// </summary>
    internal static class Movement896C
    {
        internal static void Run(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, x);
            if (cpu.Slot(x).Movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                ClassicSoundEffects.Request(ram, 0x3C, rom);
                cpu.Slot(x).VelocityZLow = cpu.Slot(x).VelocityZHigh = 0;
                cpu.Slot(x).ActionTimer = (byte)((cpu.WindStrength + 2) << 2);
            }
            if (cpu.Slot(x).ActionTimer == 0) ClassicPlayerAnimation.EndMovement(ram, x, rom);
            ClassicAirMovement.AngleBoost(ram, x, rom);
            ClassicAirMovement.Tail8A1F(ram, x, rom);
        }
    }
}
