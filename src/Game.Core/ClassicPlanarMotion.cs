using System;

namespace Kunio.Game.Core
{
    /// <summary>Literal planar movement helpers from source bank 06; no collision or action scheduling.</summary>
    public static class ClassicPlanarMotion
    {
        /// <summary>06:994C: choose speed profile, then execute the 99F3 shift/add vector calculation.</summary>
        public static void SetVelocity(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            var item = cpu.Slot(x);
            int row;
            if ((item.Movement & 0x7F) != 0x21)
            {
                // The ROM uses LDA #$1D / BEQ and LDA #$20 / BEQ here, not CMP.
                // Neither branch is taken, so every non-$21 movement reaches row 7.
                row = 7;
            }
            else if ((item.StateFlags & 0x11) != 0)
                row = (item.StateFlags & 0x10) != 0 ? 5 : 6;
            else
                row = item.SpeedType >= 0x80 ? 0 : item.Surface & 3;
            cpu.Scratch[0x1D] = (byte)row;
            cpu.Scratch[0x1E] = (byte)(item.SpeedType & 3);
            cpu.Scratch[0x1C] = Read(rom, 0x99BC + (row << 2) + cpu.Scratch[0x1E]);
            if (row < 5 && Flow.T358Bots.ForPlayer(x) == Flow.BotSpeed.R5 && item.Control >= 0x80)
            {
                // R5 0C:99A6, 3D:7540. Y remains the character index. SBC inherits
                // carry from CMP #6, or CPX against the taker on a set piece.
                if (cpu.Subscreen == 6 && x == cpu.LastOwner) cpu.Scratch[0x1C] = 0x40;
                else
                {
                    int borrow = (cpu.Subscreen == 6 ? x < cpu.LastOwner : cpu.Subscreen < 6) ? 1 : 0;
                    cpu.Scratch[0x1C] = unchecked((byte)(cpu.Scratch[0x1C] - Read(rom, 0x99E0 + cpu.Scratch[0x1E]) - borrow));
                }
            }
            else if (row < 5)
            {
                int penalty = cpu.Scratch[0x1E] + (cpu.WetTimer >= 0x80 ? 4 : 0);
                cpu.Scratch[0x1C] = unchecked((byte)(cpu.Scratch[0x1C] - Read(rom, 0x99E0 + penalty)));
            }
            CalculateVector(ram, x, rom);
        }

        /// <summary>06:99EB, caller-supplied profile byte.</summary>
        public static void SetProfileVelocity(Span<byte> ram, int objectIndex, byte profile, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            cpu.Scratch[0x1C] = (byte)((profile & 0x0F) << 4);
            CalculateVector(ram, objectIndex, rom);
        }

        private static void CalculateVector(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int offset = (cpu.Slot(x).MovementAngle & 0xE0) >> 3;
            for (int i = 0; i < 4; i++) cpu.Scratch[0x2C + i] = Read(rom, 0x9A57 + offset + i);
            int boost = Flow.T358Bots.VectorBoost(ram, x, Flow.T358Bots.ForPlayer(x));    // E28.a: T358's 16:9C20 for bots, not in the ROM
            if (boost != 0)
            {
                Flow.T358Bots.Boost(ram, 0x2C, boost);
                Flow.T358Bots.Boost(ram, 0x2E, boost);
            }
            cpu.Slot(x).VelocityXWord.Write(0);
            cpu.Slot(x).VelocityYWord.Write(0);
            do
            {
                bool carry = cpu.Scratch[0x1C] >= 0x80;
                cpu.Scratch[0x1C] = unchecked((byte)(cpu.Scratch[0x1C] << 1));
                if (carry)
                {
                    cpu.Slot(x).VelocityXWord.Add(cpu.Scratch.Read16(0x2C));
                    cpu.Slot(x).VelocityYWord.Add(cpu.Scratch.Read16(0x2E));
                }
                cpu.Scratch.Write16(0x2C, unchecked((short)cpu.Scratch.Read16(0x2C)) >> 1);
                cpu.Scratch.Write16(0x2E, unchecked((short)cpu.Scratch.Read16(0x2E)) >> 1);
            } while (cpu.Scratch[0x1C] != 0);
        }

        /// <summary>06:9A7A: signed, wrapping friction; zero on a result-sign change.</summary>
        public static void ApplyFriction(Span<byte> ram, int objectIndex, byte profile, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            var item = cpu.Slot(objectIndex);
            int index = (profile & 7) << 2;
            if (item.SpeedType < 0x80) index += item.Surface;
            index = (index << 1) & 0xFF;
            int amount = Read(rom, 0x9AFC + index) | Read(rom, 0x9AFD + index) << 8;
            FrictionAxis(item.VelocityXWord, amount);
            FrictionAxis(item.VelocityYWord, amount);
        }

        private static void FrictionAxis(ClassicWord velocity, int amount)
        {
            int old = velocity.Value;
            int next = (old >= 0x8000 ? old + amount : old - amount) & 0xFFFF;
            if (((old ^ next) & 0x8000) != 0) next = 0;
            velocity.Write(next);
        }

        /// <summary>06:9CE4.</summary>
        public static void UpdateFacing(Span<byte> ram, int objectIndex)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int angle = cpu.Slot(objectIndex).NewAngle;
            if (angle != 0xFF && (angle & 0x7F) != 0) cpu.Slot(objectIndex).Facing = (byte)(angle & 0x80);
        }

        /// <summary>06:9CF8.</summary>
        public static void UpdateAnimationFacing(Span<byte> ram, int objectIndex)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            if (cpu.Slot(objectIndex).AnimationDirection != 1) UpdateFacing(ram, objectIndex);
            else cpu.Slot(objectIndex).Facing = (byte)((cpu.Mode & 0x20) != 0 ? 0x80 : (objectIndex & 1) << 7);
        }

        /// <summary>06:9D19.</summary>
        public static void UpdateAngle(Span<byte> ram, int objectIndex)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            var item = cpu.Slot(objectIndex);
            item.MovementAngle = item.NewAngle == 0xFF ? (byte)(item.Facing | 0x40) : item.NewAngle;
        }

        private static byte Read(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(6, (ushort)address));
    }
}
