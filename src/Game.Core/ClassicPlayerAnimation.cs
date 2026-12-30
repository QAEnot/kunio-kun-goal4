using System;

namespace Kunio.Game.Core
{
    /// <summary>06:A1F7 subtype selection and animation scripts for player movements 01/20/09/0A.</summary>
    public static class ClassicPlayerAnimation
    {
        private static readonly ClassicAnimationScript.EndHandler AnimationEnd = EndMovement;

        public static void SelectSubtype(Span<byte> ram, int objectIndex, byte variant, byte incomingY, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, kind = variant & 3;
            cpu.Scratch[0x44] = incomingY;
            int target = rom.ReadWord(ClassicRomAddress.Source(6, (ushort)(0xA1FE + kind * 2)));
            cpu.Scratch[0x0C] = unchecked((byte)target); cpu.Scratch[0x0D] = (byte)(target >> 8);
            if (kind == 1)
            {
                if (cpu.Slot(x).NewAngle != 0xFF) AssignSubtype(ram, x, Read(rom, 0xA287 + (cpu.Slot(x).NewAngle >> 5)));
                return;
            }
            if (kind == 2)
            {
                int y = (cpu.Slot(x).StateFlags & 0x20) != 0 ? 3 : incomingY;
                int difference = (cpu.Ball.Z - cpu.Slot(x).Z) & 0xFFFF;
                cpu.Scratch[0x1C] = unchecked((byte)difference);
                if ((difference & 0x8000) != 0 || cpu.Scratch[0x1C] >= Read(rom, 0xA2CD + y)) return;
                cpu.Slot(x).AnimationDirection = unchecked((byte)(cpu.Slot(x).AnimationDirection + 1));
                int side = ((cpu.Slot(x).X - cpu.Ball.X) & 0xFFFF) >> 8;
                if (((side ^ cpu.Slot(x).Facing) & 0x80) == 0)
                    cpu.Slot(x).AnimationDirection = unchecked((byte)(cpu.Slot(x).AnimationDirection + 1));
                return;
            }
            int script = cpu.MatchFlags;
            bool scriptContext = (script & 0x40) != 0 && (script & 0x20) == 0 &&
                ((script & 0x0F) == 0 ? !ClassicMatchFlow.HalfContinues(ram) : (script & 2) != 0);
            if (scriptContext)
            {
                int team = x & 1;
                if ((cpu.Team(team).SideFlags & 1) != 0) { AssignSubtype(ram, x, 4); return; }
                if (TeamRecord.Current(team)?.ScriptPose ?? (cpu.Team(team).Identity & 0x0F) != 0x0F)   // E7.n
                { AssignSubtype(ram, x, Read(rom, 0xA242 + (x >> 1))); return; }
            }
            if (x >= 10 && cpu.Team(x).Direction < 0x80 && (script & 0x40) == 0)
            { AssignSubtype(ram, x, 1); return; }
            int state = cpu.Slot(x).StateFlags & 0x11;
            AssignSubtype(ram, x, state == 0 ? 0 : (state & 1) != 0 ? 2 : 3);
        }

        /// <summary>
        /// 06:A5A7 -> 07:CEBD, restricted to ground movement streams 01/0F/20/21.
        /// Other script commands require their own gameplay/audio consumers.
        /// </summary>
        public static void AdvanceIdleOrMove(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int movement = cpu.Slot(objectIndex).Movement & 0x7F;
            if (movement != 1 && movement != 0x0F && movement != 0x20 && movement != 0x21) throw new NotSupportedException("Only idle/move animation streams are supported by this entry.");
            Advance(ram, objectIndex, rom);
        }

        /// <summary>06:A5A7 for player actions 09/0A, including their F0/F1 effects.</summary>
        public static void AdvanceBallAction(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int movement = cpu.Slot(objectIndex).Movement & 0x7F;
            if (movement != 9 && movement != 0x0A) throw new NotSupportedException("Only player action streams 09/0A are supported by this entry.");
            Advance(ram, objectIndex, rom);
        }

        /// <summary>06:A5A7 for any movement stream (used by handlers verified against the ROM).</summary>
        internal static void AdvanceAny(Span<byte> ram, int objectIndex, ClassicPrgRom rom) => Advance(ram, objectIndex, rom);

        private static void Advance(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            for (int i = 0; i < 4; i++) cpu.Scratch[0x30 + i] = Read(rom, 0xA5C2 + i);
            ClassicAnimationScript.Run(ram, x, cpu.Slot(x).Movement, rom, 6, AnimationEnd);
        }

        /// <summary>06:8B6C: next movement from 06:8BD5/8BCD; resets frame, frame timer and subtype.</summary>
        internal static void EndMovement(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            int value = Read(rom, 0x8BD5 + (cpu.Slot(x).Movement & 0x7F));
            if (value >= 0x80)
            {
                int index;
                if (value == 0x80)
                    index = (cpu.Slot(x).StateFlags & 0x10) != 0 || cpu.Slot(x).ZHigh >= 0x80 || cpu.Slot(x).ZLow == 0 ? 0 : 1;
                else if (value == 0x81) index = (cpu.Slot(x).StateFlags & 8) == 0 ? 2 : 3;
                else index = (value == 0x82 ? 4 : 6) + ((cpu.Slot(x).StateFlags & 0x40) == 0 ? 0 : 1);
                value = Read(rom, 0x8BCD + index);
            }
            cpu.Slot(x).Movement = (byte)value;
            cpu.Slot(x).AnimationFrame = cpu.Slot(x).AnimationTimer = cpu.Slot(x).AnimationDirection = 0;
        }

        private static void AssignSubtype(Span<byte> ram, int x, int value)
        { if (value < 0x80) ClassicImage.From(ram).Slot(x).AnimationDirection = (byte)value; }
        private static byte Read(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(address >= 0xC000 ? 7 : 6, (ushort)address));
    }
}
