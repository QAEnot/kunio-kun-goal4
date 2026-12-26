using System;

namespace Kunio.Game.Core
{
    /// <summary>Complete 06:8E8F movement-04 handler; other ball handlers are not implied.</summary>
    public static class ClassicBallPass
    {
        /// <summary>06:8C9D through indirect JMP, without executing the selected handler.</summary>
        public static ushort ResolveHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int offset = (ram[0x459 + objectIndex] << 1) & 0xFF;
            ram[0x2C] = Read(rom, 0x8CAF + offset); ram[0x2D] = Read(rom, 0x8CB0 + offset);
            return (ushort)(ram[0x2C] | ram[0x2D] << 8);
        }

        public static void RunHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if ((ram[0x459 + x] & 0x7F) != 4) throw new NotSupportedException("Only ball movement 04 is implemented by this handler.");
            bool flat = false;
            if (ram[0x459 + x] < 0x80)
            {
                ClassicActionTransition.InitializeMovement(ram, x, ram[0x459 + x]);
                int owner = ram[0x4D6];
                ram[0x4A3 + x] = ram[0x4A3 + owner]; ram[0x4B0 + x] = ram[0x4B0 + owner];
                if (ram[0x399 + x] >= 0x80) ram[0x386 + x] = ram[0x399 + x] = 0;
                ClassicBallMotion.Stop(ram, x);
                ClassicPassSetup.Initialize(ram, x, rom);
                if (ClassicStepState.CurrentPasses is { } passes)          // E17.c: 0C:8EB9 -> 0C:6B52 (Flow.T358Passes)
                {
                    passes.AfterSetup(ram);
                    flat = passes.Flat(ram);
                }
                else flat = ram[0x2B] == 0x10;
                if (ClassicStepState.Current is { } state) state.Passes.RestartCall = 0;
                if ((ram[0x5C] & 0x40) == 0)
                    ClassicStepState.Current?.Facts?.Add(new MatchFact(ram[0x465] == 0x85 ? MatchAction.PassShot : MatchAction.Pass, owner));
            }
            ClassicBallMotion.AnimateRoll(ram, x, rom);
            ClassicMotionIntegrator.Integrate(ram, x);
            if (flat)
            {
                ram[0x420 + x] = ram[0x42E + x] = 0; ram[0x459 + x] = 7;
                return;
            }
            ClassicBallMotion.DecayPower(ram);
            if (ram[0x42E + x] >= 0x80) ram[0x459 + x] = 6;
            Land(ram, x, rom);
        }

        /// <summary>06:977B. Surface/footprint update used by the ball's landing path.</summary>
        public static void UpdateSurface(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if (ram[0xD9 + x] == 0) { ram[0x130 + x] = 0; return; }
            if (ram[0x58] != 0) return;
            ClassicTerrain.Sample(ram, x, rom);
            if (ram[0x130 + x] == 0 || (ram[0x492] & 0x10) != 0) return;
            if ((ram[0x492] & 0xC0) != 0 && ram[0x399 + x] < 0x80 && (ram[0x399 + x] | ram[0x386 + x]) != 0) return;
            ClassicTerrain.Footprint(ram, x);
        }

        /// <summary>06:97B1.</summary>
        public static void UpdateWetTimer(Span<byte> ram, int objectIndex)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            if (ram[0x130 + objectIndex] == 1 && ram[0x50D] != 0xFF) ram[0x50D]++;
        }

        /// <summary>06:983F.</summary>
        public static void ClampWetHeight(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            if (ram[0x399 + x] < 0x80) return;
            ram[0x399 + x] = 0xFF;
            byte lower = Read(rom, 0x9855);
            if (lower >= ram[0x386 + x]) ram[0x386 + x] = lower;
        }

        internal static void Land(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            if (ram[0x399 + x] < 0x80) return;
            UpdateSurface(ram, x, rom); UpdateWetTimer(ram, x);
            int wet = ram[0x130 + x] >= 2 ? 1 : 0;
            if (wet != 0) ClampWetHeight(ram, x, rom);
            else ram[0x386 + x] = ram[0x399 + x] = 0;
            if (ram[0x459 + x] >= 0x80) ram[0x459 + x] = Read(rom, 0x8FC6 + wet);
        }
        private static byte Read(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(6, (ushort)address));
    }

    public static partial class ClassicBallMovementTable
    {
        private static readonly bool R8E8F = Add(0x8E8F, ClassicBallPass.RunHandler);
    }
}
