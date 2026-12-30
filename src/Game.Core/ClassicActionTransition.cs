using System;

namespace Kunio.Game.Core
{
    /// <summary>Literal player/ball action and state transitions. Not a match step or action handler.</summary>
    public static class ClassicActionTransition
    {
        /// <summary>06:AB0B..AB51, including the weather/surface prefix before AB2A.</summary>
        public static void ApplyBallRequestWithWeather(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            Validate(ram, objectIndex);
            if ((cpu.WeatherEffect & 0x7F) == 1)
            {
                // 06:9856 resets power/super state independently of request acceptance.
                cpu.Ball.Health = cpu.Ball.ActionTimer = cpu.ShotPhase = 0;
                cpu.SpecialShot = 0x80;
                ClassicStepState.CurrentPasses?.Reset();                  // E17.c: the hack's 9856 also clears $078F
                if (cpu.Ball.StateFlags < 0x80 && cpu.Slot(objectIndex).Surface > 0 && cpu.Slot(objectIndex).Surface < 3)
                    cpu.ElectricTimer = 0xFF;
            }
            ApplyBallRequest(ram, objectIndex, rom);
        }

        /// <summary>06:AB52..ABB2: reconstruct ball state and propagate owner/team possession flags.</summary>
        public static void UpdateBallState(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            Validate(ram, objectIndex);
            cpu.Team(0).SideFlags &= 0x7F; cpu.Team(1).SideFlags &= 0x7F;
            cpu.Scratch[0x1C] = (byte)(cpu.Slot(objectIndex).ZHigh >= 0x80 ? 0x20 : 0);
            int movement = cpu.Slot(objectIndex).Movement & 0x7F;
            cpu.Ball.StateFlags = (byte)(Read(rom, 0xAC4D + movement) | cpu.Scratch[0x1C]);
            int owner = cpu.LastOwner;
            if ((cpu.Ball.StateFlags & 0x40) != 0)
            {
                cpu.Slot(owner).StateFlags |= 0x40;
                cpu.Ball.StateFlags |= (byte)(cpu.Slot(owner).StateFlags & 0x80);
                cpu.Team((owner & 1)).SideFlags |= 0x80;
            }
            if ((cpu.Ball.StateFlags & 0x10) != 0) cpu.Slot(owner).StateFlags |= 0x10;
        }

        /// <summary>
        /// 06:AB2A..AB51: consumes $0485 using the fixed ball-state nibble
        /// and AC4D priorities. Distinct from AA14's generic ball rules;
        /// the AB0B weather/surface prefix is not included here.
        /// </summary>
        public static void ApplyBallRequest(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            Validate(ram, objectIndex);
            int request = cpu.Ball.QueuedAction;
            if (request >= 0x80) return;
            cpu.Scratch[0x1C] = (byte)(Read(rom, 0xAC4D + request) & 0x0F);
            if ((cpu.Ball.StateFlags & 0x0F) <= cpu.Scratch[0x1C]) cpu.Slot(objectIndex).Movement = (byte)request;
            cpu.Ball.QueuedAction = 0xFF;
        }

        public static void ApplyPending(Span<byte> ram, int objectIndex, ClassicPrgRom rom, bool ballRules = false)
        {
            var cpu = ClassicImage.From(ram);
            Validate(ram, objectIndex);
            var item = cpu.Slot(objectIndex);
            int table = SetTable(ram, rom, ballRules);
            if ((cpu.WeatherEffect & 0x7F) == 1 && item.StateFlags < 0x80 &&
                (item.Skill & 1) == 0 && item.Surface > 0 && item.Surface < 3)
                item.QueuedAction = 6;
            int action = item.QueuedAction;
            if (action >= 0x80 || item.Movement < 0x80) return;
            int state = item.StateFlags;
            byte flags = Read(rom, table + ((action << 1) & 0xFF));
            bool rejected = ((state & 0x40) == 0 && (flags & 0x40) != 0) ||
                ((state & 0x20) != 0 && (flags & 0x20) == 0) ||
                ((state & 0x80) != 0 && (flags & 0x80) == 0);
            if (!rejected)
            {
                int currentPriority = Read(rom, table + ((item.Movement << 1) & 0xFF) + 1);
                if (currentPriority == 0)
                {
                    if ((item.Movement & 0x7F) != action) item.Movement = (byte)action;
                }
                else
                {
                    cpu.Scratch[0x1C] = (byte)currentPriority;
                    int nextPriority = Read(rom, table + (action << 1) + 1);
                    if (nextPriority > currentPriority && (item.Movement & 0x7F) != action)
                        item.Movement = (byte)action;
                }
            }
            item.QueuedAction = 0xFF;
        }

        public static void UpdateState(Span<byte> ram, int objectIndex, ClassicPrgRom rom, bool ballRules = false)
        {
            var cpu = ClassicImage.From(ram);
            Validate(ram, objectIndex);
            var item = cpu.Slot(objectIndex);
            int table = SetTable(ram, rom, ballRules);
            cpu.Scratch[0x1C] = (byte)(item.ZHigh >= 0x80 && item.ZLow < 0xF8 ? 0x20 : 0);
            cpu.Scratch[0x1D] = (byte)(item.StateFlags & 8);
            byte flags = Read(rom, table + ((item.Movement << 1) & 0xFF));
            cpu.Scratch[0x1D] = (byte)((((flags & 4) << 1) & cpu.Scratch[0x1D]) ^ cpu.Scratch[0x1D]);
            item.StateFlags = (byte)((flags & 0x89) | cpu.Scratch[0x1C] | cpu.Scratch[0x1D]);
        }

        /// <summary>06:802D through indirect JMP, without executing the selected handler.</summary>
        public static ushort ResolveHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            Validate(ram, objectIndex);
            int address = 0x803F + ((cpu.MovementAt(objectIndex) << 1) & 0xFF);
            cpu.Scratch[0x2C] = Read(rom, address);
            cpu.Scratch[0x2D] = Read(rom, address + 1);
            return (ushort)(cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8);
        }

        /// <summary>06:9927: mark initialization and reset the three animation counters.</summary>
        public static void InitializeMovement(Span<byte> ram, int objectIndex, byte movement)
        {
            var cpu = ClassicImage.From(ram);
            Validate(ram, objectIndex);
            var item = cpu.Slot(objectIndex);
            item.Movement = (byte)(movement | 0x80);
            item.AnimationTimer = 0;
            item.AnimationFrame = 0;
            item.AnimationDirection = 0;
        }

        private static int SetTable(Span<byte> ram, ClassicPrgRom rom, bool ball)
        {
            var cpu = ClassicImage.From(ram);
            int address = ball ? 0xAC67 : 0xAC65;
            cpu.Scratch[0x2C] = Read(rom, address);
            cpu.Scratch[0x2D] = Read(rom, address + 1);
            return cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8;
        }

        private static byte Read(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(6, (ushort)address));

        internal static void Validate(Span<byte> ram, int x)
        {
            if (ram.Length != 0x800) throw new ArgumentException("Classic RAM must contain 2048 bytes.", nameof(ram));
            if ((uint)x > 12) throw new ArgumentOutOfRangeException(nameof(x));
        }
    }
}
