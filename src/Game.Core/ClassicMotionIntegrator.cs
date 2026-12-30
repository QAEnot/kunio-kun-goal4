using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Literal state transition of 06:9B95..9CC8 (file 0x19BA5..0x19CD8).
    /// Uses the Classic 2 KiB RAM layout to support differential verification.
    /// This is one subroutine call, not a frame or complete physics step.
    /// No collision, landing, action dispatch or call scheduling is implied.
    /// </summary>
    public static class ClassicMotionIntegrator
    {
        public static void Integrate(Span<byte> ram, int objectIndex)
        {
            var cpu = ClassicImage.From(ram);
            if (ram.Length != 0x800)
                throw new ArgumentException("Classic CPU RAM must contain 2048 bytes.", nameof(ram));
            if ((uint)objectIndex > 13)
                throw new ArgumentOutOfRangeException(nameof(objectIndex));

            var item = cpu.Slot(objectIndex);
            cpu.SavedXLow = item.XLow;
            cpu.SavedXHigh = item.XHigh;
            cpu.SavedYLow = item.YLow;
            cpu.SavedYHigh = item.YHigh;

            IntegrateAxis(ref item.XFraction, item.XWord, item.VelocityX);
            if (cpu.Screen != 1 && cpu.Screen != 3)
                IntegrateAxis(ref item.YFraction, item.YWord, item.VelocityY);
            if (objectIndex >= 13) return;

            // Position uses old Z velocity; gravity affects the next call.
            IntegrateAxis(ref item.ZFraction, item.ZWord, item.VelocityZ);
            if (objectIndex == 12 && cpu.FlightTimer != 0) cpu.FlightTimer--;

            if (item.ActionTimer == 0)
            {
                item.VelocityZWord.Add(-item.Gravity);
            }
            else
            {
                int decrement = objectIndex == 12 && (cpu.WetTimer & 0x80) != 0 && cpu.ShotPhase == 0 ? 2 : 1;
                int timer = item.ActionTimer - decrement;
                item.ActionTimer = (byte)(timer < 0 ? 0 : timer);
            }

            if (cpu.Screen != 0 || cpu.WindLevel == 0) return;
            if (objectIndex == 12)
            {
                if ((item.StateFlags & 0x20) != 0) return;
                if ((cpu.WetTimer & 0x80) != 0)
                {
                    // The ROM mutates the shared wind words before adding them.
                    cpu.WindX.Write(cpu.WindX.Value << 1);
                    cpu.WindY.Write(cpu.WindY.Value << 1);
                }
            }
            else if ((item.StateFlags & 0x80) == 0) return;

            item.VelocityXWord.Add(cpu.WindX.Value);
            item.VelocityYWord.Add(cpu.WindY.Value);
        }

        private static void IntegrateAxis(ref byte fraction, ClassicWord coordinate, ushort velocity)
        {
            int position = fraction | (coordinate.Value << 8);
            int result = FixedPointMath.AddVelocity(position, unchecked((short)velocity));
            fraction = unchecked((byte)result);
            coordinate.Write(result >> 8);
        }
    }
}
