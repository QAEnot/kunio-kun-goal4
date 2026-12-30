using System;

namespace Kunio.Game.Core
{
    /// <summary>Bank-06 field boundaries and height helpers; literal Classic RAM contracts.</summary>
    public static class ClassicFieldMotion
    {
        /// <summary>06:B7BA. Writes the boundary mask and candidate coordinates to scratch only.</summary>
        public static void FindBounds(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            var scratch = cpu.Scratch;
            ClassicActionTransition.Validate(ram, objectIndex);
            scratch[0x1C] = 0;
            if (cpu.Screen != 0) return;
            var item = cpu.Slot(objectIndex);
            int table = objectIndex == ClassicFieldState.BallIndex ? 2 : 0;
            scratch[0x1D] = (byte)table;
            int y = item.Y;
            scratch.Write16(0x30, y);
            int delta = (y - TableWord(rom, 0xB89C + table)) & 0xFFFF;
            scratch.Write16(0x2C, delta);
            if ((delta & 0x8000) != 0)
            {
                scratch.Write16(0x2C, 0);
                scratch.Write16(0x30, TableWord(rom, 0xB89C + table));
                scratch[0x1C]++;
            }
            else if (((y - TableWord(rom, 0xB8A0 + table)) & 0x8000) == 0)
            {
                int boundary = table | 4;
                scratch.Write16(0x30, TableWord(rom, 0xB89C + boundary));
                scratch[0x1C]++;
            }
            delta = scratch.Read16(0x2C) >> 3;
            scratch.Write16(0x2C, delta);
            int lower = (TableWord(rom, 0xB8A4 + table) - delta) & 0xFFFF;
            scratch.Write16(0x2E, lower);
            int position = item.X;
            scratch.Write16(0x32, position);
            if (((position - lower) & 0x8000) != 0)
            {
                delta = (-delta) & 0xFFFF;
                scratch.Write16(0x2C, delta);
                scratch.Write16(0x32, TableWord(rom, 0xB8A4 + table) + delta);
                scratch[0x1C] += 2;
            }
            else
            {
                int upper = (TableWord(rom, 0xB8A8 + table) + delta) & 0xFFFF;
                scratch.Write16(0x2E, upper);
                if (((position - upper) & 0x8000) == 0)
                {
                    scratch.Write16(0x32, TableWord(rom, 0xB8A4 + (table | 4)) + delta);
                    scratch[0x1C] += 2;
                }
            }
            if ((cpu.MatchFlags & 0x0C) != 0 && objectIndex == cpu.LastOwner && (cpu.Mode & 0x20) == 0)
                scratch[0x1C] = 0;
        }

        /// <summary>06:B8AC. Applies candidates without touching fractional position or velocity.</summary>
        public static void ApplyBounds(Span<byte> ram, int objectIndex)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            if (cpu.Scratch[0x1C] == 0) return;
            var item = cpu.Slot(objectIndex);
            item.YLow = cpu.Scratch[0x30];
            item.YHigh = cpu.Scratch[0x31];
            item.XLow = cpu.Scratch[0x32];
            item.XHigh = cpu.Scratch[0x33];
        }

        /// <summary>06:9F9B. State bit $10 attaches player height to the ball.</summary>
        public static void AttachHeight(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            var item = cpu.Slot(objectIndex);
            if ((item.StateFlags & 0x10) == 0) return;
            item.Surface = 0;
            int offset = (cpu.Ball.Movement & 0x7F) == 0x12 ? 2 : 0;
            int height = cpu.Ball.Z + TableWord(rom, 0x9FD6 + offset);
            item.ZLow = unchecked((byte)height);
            item.ZHigh = unchecked((byte)(height >> 8));
            item.VelocityZHigh = item.VelocityZLow = item.GravityHigh = item.GravityLow = 0;
        }

        /// <summary>07:CDCB. Chooses gravity/vertical velocity before integration.</summary>
        public static void PrepareHeight(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            var item = cpu.Slot(objectIndex);
            if (item.ZHigh < 0x80 && (item.ZHigh | item.ZLow) != 0)
            {
                item.GravityLow = 0x80; item.GravityHigh = 0;
                return;
            }
            if (item.Surface < 2)
            {
                item.ZFraction = item.ZLow = item.ZHigh = 0;
                return;
            }
            int index;
            if ((cpu.MatchFlags & 0x40) != 0) index = 12;
            else
            {
                int selector = ((item.Movement << 1) & 0xFF) + (item.Surface & 1);
                byte value = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xCE40 + selector)));
                if (value >= 0x80) { item.VelocityZLow = item.VelocityZHigh = 0; return; }
                index = (value << 1) & 0xFF;
            }
            item.VelocityZLow = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xCE30 + index)));
            item.VelocityZHigh = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xCE31 + index)));
            if (item.VelocityZHigh < 0x80 && item.ZHigh < 0x80)
                item.VelocityZLow = item.VelocityZHigh = 0;
        }

        /// <summary>06:9D29. XORs, rather than assigns, the animation's horizontal flip.</summary>
        public static void FlipAnimation(Span<byte> ram, int objectIndex)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            var item = cpu.Slot(objectIndex);
            int state = item.StateFlags;
            int flip = item.Facing & 0x80;
            if ((state & 0x40) != 0 && (state >= 0x80 || (state & 8) == 0) &&
                (cpu.Ball.Movement & 0x7F) == 9)
                flip = ((cpu.Ball.X - item.X) & 0x8000) != 0 ? 0x80 : 0;
            item.Animation ^= (byte)flip;
        }

        private static int TableWord(ClassicPrgRom rom, int address) =>
            rom.ReadWord(ClassicRomAddress.Source(6, (ushort)address));
    }
}
