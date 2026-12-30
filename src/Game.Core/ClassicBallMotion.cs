using System;

namespace Kunio.Game.Core
{
    /// <summary>Literal bank-06 ball launch/flight helpers. No targeting, collision search or match scheduler.</summary>
    public static class ClassicBallMotion
    {
        /// <summary>06:9CC9.</summary>
        public static void Stop(Span<byte> ram, int objectIndex)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            cpu.Slot(x).VelocityXLow = cpu.Slot(x).VelocityXHigh = cpu.Slot(x).VelocityYLow = cpu.Slot(x).VelocityYHigh =
                cpu.Slot(x).VelocityZLow = cpu.Slot(x).VelocityZHigh = cpu.Slot(x).GravityLow = cpu.Slot(x).GravityHigh = 0;
        }

        /// <summary>06:9856: clear ball power, action timer and super subtype; mark no super.</summary>
        public static void ResetPower(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Ball.Health = cpu.Ball.ActionTimer = cpu.ShotPhase = 0;
            cpu.SpecialShot = 0x80;
            ClassicStepState.CurrentPasses?.Reset();                      // E17.c: the hack's 9856 also clears $078F
        }

        /// <summary>06:9475. The original clamps positive remaining power up to ten.</summary>
        public static void DecayPower(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if ((cpu.ShotPhase | cpu.SpecialShot) == 0 || (cpu.Frame & 3) != 0) return;
            int power = cpu.Ball.Health - 1;
            cpu.Ball.Health = (byte)(power < 0 ? 0 : power < 10 ? 10 : power);
        }

        /// <summary>06:949C..94BE. Profile indexing wraps as an 8-bit ASL twice.</summary>
        public static void SetVerticalProfile(Span<byte> ram, int objectIndex, byte profile, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int index = ((profile << 2) + (cpu.WetTimer >= 0x80 ? 2 : 0)) & 0xFF;
            cpu.Slot(objectIndex).VelocityZLow = Read(rom, 0x94BF + index);
            cpu.Slot(objectIndex).VelocityZHigh = Read(rom, 0x94C0 + index);
            cpu.Slot(objectIndex).GravityLow = Read(rom, 0x94D7);
            cpu.Slot(objectIndex).GravityHigh = Read(rom, 0x94D8);
        }

        /// <summary>06:9867. Multiplies scratch $2C/$2D by signed vectors, retaining 24-bit intermediates.</summary>
        public static void ScalePlanarVelocity(Span<byte> ram, int objectIndex)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            cpu.Scratch[0x1D] = cpu.Scratch[0x2F] >= 0x80 ? (byte)0xFF : (byte)0;
            cpu.Scratch[0x1E] = cpu.Scratch[0x31] >= 0x80 ? (byte)0xFF : (byte)0;
            cpu.Scratch[0x1F] = cpu.Scratch[0x20] = 0;
            cpu.Slot(x).VelocityXLow = cpu.Slot(x).VelocityXHigh = cpu.Slot(x).VelocityYLow = cpu.Slot(x).VelocityYHigh = 0;
            while (cpu.Scratch.Read16(0x2C) != 0)
            {
                int factor = cpu.Scratch.Read16(0x2C);
                cpu.Scratch.Write16(0x2C, factor >> 1);
                if ((factor & 1) != 0)
                {
                    int vx = cpu.Scratch[0x1F] | cpu.Slot(x).VelocityXLow << 8 | cpu.Slot(x).VelocityXHigh << 16;
                    vx = (vx + cpu.Scratch.Read16(0x2E) + (cpu.Scratch[0x1D] << 16)) & 0xFFFFFF;
                    cpu.Scratch[0x1F] = (byte)vx; cpu.Slot(x).VelocityXLow = (byte)(vx >> 8); cpu.Slot(x).VelocityXHigh = (byte)(vx >> 16);
                    int vy = cpu.Scratch[0x20] | cpu.Slot(x).VelocityYLow << 8 | cpu.Slot(x).VelocityYHigh << 16;
                    vy = (vy + cpu.Scratch.Read16(0x30) + (cpu.Scratch[0x1E] << 16)) & 0xFFFFFF;
                    cpu.Scratch[0x20] = (byte)vy; cpu.Slot(x).VelocityYLow = (byte)(vy >> 8); cpu.Slot(x).VelocityYHigh = (byte)(vy >> 16);
                }
                int sx = (cpu.Scratch.Read16(0x2E) | cpu.Scratch[0x1D] << 16) << 1;
                cpu.Scratch.Write16(0x2E, sx); cpu.Scratch[0x1D] = (byte)(sx >> 16);
                int sy = (cpu.Scratch.Read16(0x30) | cpu.Scratch[0x1E] << 16) << 1;
                cpu.Scratch.Write16(0x30, sy); cpu.Scratch[0x1E] = (byte)(sy >> 16);
            }
        }

        /// <summary>06:A47D. Chooses the pass multiplier, including low-byte-only distance addition.</summary>
        public static void SelectPassProfile(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            cpu.Scratch.Write16(0x34, cpu.Scratch.Read16(0x38) >> 4);
            cpu.Scratch.Write16(0x36, cpu.Scratch.Read16(0x3A) >> 4);
            int sum = (cpu.Scratch[0x34] + cpu.Scratch[0x36]) & 0xFF;
            int index = (sum < 14 ? sum : 14) & 14;
            if (index < 5 && cpu.Ball.StateFlags < 0x80 && (cpu.Slot(objectIndex).ZLow == 0 || cpu.Slot(objectIndex).ZLow >= 0x80))
                index = 0x10;
            cpu.Scratch[0x2B] = (byte)index;
            cpu.Scratch[0x2C] = Read(rom, 0xA4C6 + index); cpu.Scratch[0x2D] = Read(rom, 0xA4C7 + index);
        }

        /// <summary>06:A4D8. Derives vertical launch velocity from the selected planar axis.</summary>
        public static void SetPassVerticalVelocity(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if (cpu.Scratch[0x2B] == 0x10) { cpu.Slot(x).VelocityZLow = cpu.Slot(x).VelocityZHigh = 0; return; }
            int vx = cpu.Slot(x).VelocityX;
            int vy = cpu.Slot(x).VelocityY;
            if ((vx & 0x8000) != 0) vx = (-vx) & 0xFFFF;
            if ((vy & 0x8000) != 0) vy = (-vy) & 0xFFFF;
            cpu.Scratch.Write16(0x2E, vx); cpu.Scratch.Write16(0x30, vy);
            cpu.Scratch[0x1C] = 0;
            int axis = vy >= vx ? 2 : 0;
            cpu.Scratch.Write16(0x2C, cpu.Scratch.Read16(0x2E + axis));
            cpu.Scratch[0x1D] = cpu.Scratch[0x38 + axis]; cpu.Scratch[0x1E] = cpu.Scratch[0x39 + axis];
            ClassicUnsignedMath.Divide24By16(ram);
            cpu.Scratch.Write16(0x2C, (cpu.Scratch[0x1C] << 8) >> 2);
            cpu.Scratch.Write16(0x2E, cpu.Scratch.Read16(0x2C));
            cpu.Slot(x).VelocityZLow = cpu.Scratch[0x2C];
            int high = cpu.Scratch[0x2D], maximum = Read(rom, 0xA5A6);
            if (high >= maximum) { cpu.Slot(x).VelocityZLow = 0; high = maximum; }
            cpu.Slot(x).VelocityZHigh = (byte)high;
            cpu.Scratch[0x1C] = (byte)(cpu.Slot(x).ZLow >> 4);
            cpu.Slot(x).VelocityZHigh = unchecked((byte)(cpu.Slot(x).VelocityZHigh - cpu.Scratch[0x1C]));
            cpu.Slot(x).GravityLow = 0x80; cpu.Slot(x).GravityHigh = 0;
        }

        /// <summary>06:98D3. Original wrapped countdown prediction; bounded guard rejects nonterminating states.</summary>
        public static void PredictFlightTimer(Span<byte> ram, int objectIndex)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, velocity = cpu.Slot(x).VelocityZ;
            if (velocity == 0) return;
            cpu.Scratch.Write16(0x2E, velocity); cpu.Scratch.Write16(0x2C, velocity << 2);
            cpu.FlightTimer = cpu.Scratch[0x2D];
            cpu.Scratch.Write16(0x30, cpu.Slot(x).ZFraction | cpu.Slot(x).ZLow << 8);
            for (int i = 0; i < 65536; i++)
            {
                if (cpu.Scratch[0x31] == 0 || cpu.Scratch[0x31] >= 0x80) return;
                cpu.FlightTimer = unchecked((byte)(cpu.FlightTimer + 1));
                cpu.Scratch.Write16(0x30, cpu.Scratch.Read16(0x30) - cpu.Scratch.Read16(0x2E));
                cpu.Scratch.Write16(0x2E, cpu.Scratch.Read16(0x2E) + (cpu.Slot(x).Gravity));
            }
            throw new InvalidOperationException("Original flight timer loop did not terminate within 65536 iterations.");
        }

        /// <summary>
        /// 06:9609, ball object step. While the electric-ball timer $0525 runs: in field state
        /// $5C bit 6 it is cleared; otherwise the wet-ball timer $050D is cleared and on odd step
        /// counts ($0300 bit 0) the timer decrements and animation $74+X becomes 7 | direction.
        /// Afterwards an animation number 7 (low 7 bits) is replaced by 3 | direction.
        /// 06:9642 (<see cref="AnimateRoll"/>) is a separate entry, not reached from here.
        /// </summary>
        public static void UpdateElectricTimer(Span<byte> ram, int objectIndex)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if (cpu.ElectricTimer != 0)
            {
                if ((cpu.MatchFlags & 0x40) != 0) cpu.ElectricTimer = 0;
                else
                {
                    cpu.WetTimer = 0;
                    if ((cpu.Frame & 0x01) != 0)
                    {
                        cpu.ElectricTimer--;
                        cpu.Slot(x).Animation = (byte)(0x07 | cpu.Slot(x).Facing);
                        return;
                    }
                }
            }

            if ((cpu.Slot(x).Animation & 0x7F) != 0x07) return;
            cpu.Slot(x).Animation = (byte)(0x03 | cpu.Slot(x).Facing);
        }

        /// <summary>06:9642. Uses absolute velocity high bytes, not total vector magnitude.</summary>
        public static void AnimateRoll(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            cpu.Scratch[0x1D] = cpu.Slot(x).Facing; cpu.Slot(x).Animation = (byte)(cpu.Slot(x).AnimationFrame & 3);
            int vx = cpu.Slot(x).VelocityX;
            int vy = cpu.Slot(x).VelocityY;
            if ((vx | vy | cpu.Slot(x).VelocityZLow | cpu.Slot(x).VelocityZHigh) != 0)
            {
                cpu.Scratch[0x1D] = (byte)((cpu.Slot(x).VelocityXHigh & 0x80) ^ 0x80);
                if ((vx & 0x8000) != 0) vx = (-vx) & 0xFFFF;
                if ((vy & 0x8000) != 0) vy = (-vy) & 0xFFFF;
                cpu.Scratch[0x1C] = (byte)(vx >> 8);
                int speed = ((vy >> 8) + cpu.Scratch[0x1C]) & 0xFF;
                int index = 0;
                while (speed < Read(rom, 0x96D0 + index))
                    if (++index >= 256) throw new InvalidOperationException("Ball animation threshold lookup did not terminate.");
                cpu.Slot(x).AnimationTimer = unchecked((byte)(cpu.Slot(x).AnimationTimer + 1));
                if (cpu.Slot(x).AnimationTimer >= Read(rom, 0x96D5 + index))
                {
                    cpu.Slot(x).AnimationTimer = 0;
                    cpu.Slot(x).AnimationFrame = (byte)(((cpu.Slot(x).AnimationFrame & 3) + 1) & 3);
                    cpu.Slot(x).Animation = cpu.Slot(x).AnimationFrame;
                }
            }
            cpu.Slot(x).Animation |= cpu.Scratch[0x1D];
        }

        private static byte Read(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(6, (ushort)address));
    }
}
