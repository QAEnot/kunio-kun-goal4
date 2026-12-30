using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Camera, literal ports. far $1B = 03:BCF1 computes the next camera position into
    /// $F0..$F3 from the followed object $03AD (low nibble; bit 7 skips X, bit 6 resets the lead
    /// offset): target = object - $80 (X plus the lead $05F6, which moves by 8 toward $D0 or $30
    /// by the owner's team), step = (camera - target) / 8 limited to ±8, then edge clamps by
    /// sub-screen $59. 07:CAEE copies $F0..$F3 into the camera $EC..$EF.
    /// The camera is read by simulation code (goal flag 06:BCF6, weather placement 01:BA8B/BA2E,
    /// visibility 01:BBCB), so it belongs to the Core step.
    /// </summary>
    public static class ClassicCamera
    {
        /// <summary>Far $1B. The far-call wrapper's RAM effects are applied by the caller.</summary>
        public static void Follow(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            int mode = cpu.CameraTarget, y = mode & 0x0F;
            if ((mode & 0x80) == 0)
            {
                int target = cpu.Slot(y).X - 0x80;
                if ((mode & 0x40) != 0) cpu.CameraOffset = 0;
                else
                {
                    if ((cpu.LastOwner & 1) != 0) { if (cpu.CameraOffset != 0xD0) cpu.CameraOffset -= 8; }
                    else if (cpu.CameraOffset != 0x30) cpu.CameraOffset += 8;
                    int lead = cpu.CameraOffset;
                    target += lead >= 0x80 ? lead - 0x100 : lead;
                }
                Step(cpu, cpu.Camera.ScrollX, target, cpu.Camera.ProjectionXWord);
            }

            // BDC2
            Step(cpu, cpu.Camera.ScrollY, cpu.Slot(y).Y - 0x80, cpu.Camera.ProjectionYWord);

            // BE3D: clamps
            int x = cpu.Camera.ProjectionX;
            if (cpu.Subscreen == 0x05 || cpu.Subscreen >= 0x08)
            {
                if (cpu.Camera.ProjectionXHigh == 0) { if (cpu.Camera.ProjectionXLow < 0x30) x = 0x0030; }
                else if (cpu.Camera.ProjectionXLow >= 0xD0) x = 0x01D0;
                cpu.Camera.ProjectionXWord.Write(x);
                cpu.Camera.ProjectionYWord.Write(0);
                return;
            }
            if (cpu.Camera.ProjectionXHigh < 0x01 && cpu.Camera.ProjectionXLow < 0x40) cpu.Camera.ProjectionXWord.Write(0x0040);
            if (cpu.Camera.ProjectionXHigh >= 0x02 && cpu.Camera.ProjectionXLow >= 0xC0) cpu.Camera.ProjectionXWord.Write(0x02C0);
            if (cpu.Camera.ProjectionYHigh >= 0x80) cpu.Camera.ProjectionYWord.Write(0);
            if (cpu.Camera.ProjectionYHigh >= 0x01 || cpu.Camera.ProjectionYLow >= 0xAF) cpu.Camera.ProjectionYWord.Write(0x00AF);
        }

        /// <summary>07:CAEE.</summary>
        public static void Apply(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            cpu.Camera.ScrollXLow = cpu.Camera.ProjectionXLow;
            cpu.Camera.ScrollXHigh = cpu.Camera.ProjectionXHigh;
            cpu.Camera.ScrollYLow = cpu.Camera.ProjectionYLow;
            cpu.Camera.ScrollYHigh = cpu.Camera.ProjectionYHigh;
        }

        // BD56..BDC1 (and BDD1..BE3C for Y): $1C/$1D = step, copy = camera - step.
        private static void Step(ClassicImage cpu, int camera, int target, ClassicWord projection)
        {
            int d = (camera - target) & 0xFFFF;
            cpu.Scratch[0x1C] = (byte)d; cpu.Scratch[0x1D] = (byte)(d >> 8);
            if (cpu.Scratch[0x1D] < 0x80)
            {
                if (cpu.Scratch[0x1D] >= 0x01) { cpu.Scratch[0x1D] = 0; cpu.Scratch[0x1C] = 8; }
                else { cpu.Scratch[0x1D] = 0; int a = cpu.Scratch[0x1C] >> 3; cpu.Scratch[0x1C] = (byte)(a >= 8 ? 8 : a); }
            }
            else if (cpu.Scratch[0x1D] != 0xFF) { cpu.Scratch[0x1D] = 0xFF; cpu.Scratch[0x1C] = 0xF8; }
            else
            {
                int a = (cpu.Scratch[0x1C] >> 3) | 0xE0;                           // three SEC/ROR
                cpu.Scratch[0x1C] = (byte)(a >= 0xF8 ? a : 0xF8);
            }
            int result = (camera - (cpu.Scratch[0x1C] | cpu.Scratch[0x1D] << 8)) & 0xFFFF;
            projection.Write(result);
        }
    }
}
