using System;

namespace Kunio.Game.Core
{
    /// <summary>Complete 06:8E8F movement-04 handler; other ball handlers are not implied.</summary>
    public static class ClassicBallPass
    {
        /// <summary>06:8C9D through indirect JMP, without executing the selected handler.</summary>
        public static ushort ResolveHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int offset = (cpu.Slot(objectIndex).Movement << 1) & 0xFF;
            cpu.Scratch[0x2C] = Read(rom, 0x8CAF + offset); cpu.Scratch[0x2D] = Read(rom, 0x8CB0 + offset);
            return (ushort)(cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8);
        }

        public static void RunHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if ((cpu.Slot(x).Movement & 0x7F) != 4) throw new NotSupportedException("Only ball movement 04 is implemented by this handler.");
            bool flat = false;
            if (cpu.Slot(x).Movement < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, cpu.Slot(x).Movement);
                int owner = cpu.LastOwner;
                cpu.Slot(x).Facing = cpu.Slot(owner).Facing; cpu.Slot(x).NewAngle = cpu.Slot(owner).NewAngle;
                if (cpu.Slot(x).ZHigh >= 0x80) cpu.Slot(x).ZLow = cpu.Slot(x).ZHigh = 0;
                ClassicBallMotion.Stop(ram, x);
                ClassicPassSetup.Initialize(ram, x, rom);
                if (ClassicStepState.CurrentPasses is { } passes)          // E17.c: 0C:8EB9 -> 0C:6B52 (Flow.T358Passes)
                {
                    passes.AfterSetup(ram);
                    flat = passes.Flat(ram);
                }
                else flat = cpu.Scratch[0x2B] == 0x10;
                if (ClassicStepState.Current is { } state) state.Passes.RestartCall = 0;
                if ((cpu.MatchFlags & 0x40) == 0)
                    ClassicStepState.Current?.Facts?.Add(new MatchFact(cpu.Ball.Movement == 0x85 ? MatchAction.PassShot : MatchAction.Pass, owner));
            }
            ClassicBallMotion.AnimateRoll(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            if (flat)
            {
                cpu.Slot(x).VelocityZLow = cpu.Slot(x).VelocityZHigh = 0; cpu.Slot(x).Movement = 7;
                return;
            }
            ClassicBallMotion.DecayPower(ram);
            if (cpu.Slot(x).VelocityZHigh >= 0x80) cpu.Slot(x).Movement = 6;
            Land(ram, x, rom);
        }

        /// <summary>06:977B. Surface/footprint update used by the ball's landing path.</summary>
        public static void UpdateSurface(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if (cpu.Slot(x).Visibility == 0) { cpu.Slot(x).Surface = 0; return; }
            if (cpu.Screen != 0) return;
            ClassicTerrain.Sample(ram, x, rom);
            if (cpu.Slot(x).Surface == 0 || (cpu.Ball.StateFlags & 0x10) != 0) return;
            if ((cpu.Ball.StateFlags & 0xC0) != 0 && cpu.Slot(x).ZHigh < 0x80 && (cpu.Slot(x).ZHigh | cpu.Slot(x).ZLow) != 0) return;
            ClassicTerrain.Footprint(ram, x);
        }

        /// <summary>06:97B1.</summary>
        public static void UpdateWetTimer(Span<byte> ram, int objectIndex)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            if (cpu.Slot(objectIndex).Surface == 1 && cpu.WetTimer != 0xFF) cpu.WetTimer++;
        }

        /// <summary>06:983F.</summary>
        public static void ClampWetHeight(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if (cpu.Slot(x).ZHigh < 0x80) return;
            cpu.Slot(x).ZHigh = 0xFF;
            byte lower = Read(rom, 0x9855);
            if (lower >= cpu.Slot(x).ZLow) cpu.Slot(x).ZLow = lower;
        }

        internal static void Land(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.Slot(x).ZHigh < 0x80) return;
            UpdateSurface(ram, x, rom); UpdateWetTimer(ram, x);
            int wet = cpu.Slot(x).Surface >= 2 ? 1 : 0;
            if (wet != 0) ClampWetHeight(ram, x, rom);
            else cpu.Slot(x).ZLow = cpu.Slot(x).ZHigh = 0;
            if (cpu.Slot(x).Movement >= 0x80) cpu.Slot(x).Movement = Read(rom, 0x8FC6 + wet);
        }
        private static byte Read(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(6, (ushort)address));
    }

    public static partial class ClassicBallMovementTable
    {
        private static readonly bool R8E8F = Add(0x8E8F, ClassicBallPass.RunHandler);
    }
}
