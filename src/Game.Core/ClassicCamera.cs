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
            ClassicRam.Validate(ram);
            int mode = ram[0x3AD], y = mode & 0x0F;
            if ((mode & 0x80) == 0)
            {
                int target = (ram[0x314 + y] | ram[0x327 + y] << 8) - 0x80;
                if ((mode & 0x40) != 0) ram[0x5F6] = 0;
                else
                {
                    if ((ram[0x4D6] & 1) != 0) { if (ram[0x5F6] != 0xD0) ram[0x5F6] -= 8; }
                    else if (ram[0x5F6] != 0x30) ram[0x5F6] += 8;
                    int lead = ram[0x5F6];
                    target += lead >= 0x80 ? lead - 0x100 : lead;
                }
                Step(ram, 0xEC, 0xED, target, 0xF0, 0xF1);
            }

            // BDC2
            Step(ram, 0xEE, 0xEF, (ram[0x34D + y] | ram[0x360 + y] << 8) - 0x80, 0xF2, 0xF3);

            // BE3D: clamps
            int x = ram[0xF0] | ram[0xF1] << 8;
            if (ram[0x59] == 0x05 || ram[0x59] >= 0x08)
            {
                if (ram[0xF1] == 0) { if (ram[0xF0] < 0x30) x = 0x0030; }
                else if (ram[0xF0] >= 0xD0) x = 0x01D0;
                Set(ram, 0xF0, x);
                Set(ram, 0xF2, 0);
                return;
            }
            if (ram[0xF1] < 0x01 && ram[0xF0] < 0x40) Set(ram, 0xF0, 0x0040);
            if (ram[0xF1] >= 0x02 && ram[0xF0] >= 0xC0) Set(ram, 0xF0, 0x02C0);
            if (ram[0xF3] >= 0x80) Set(ram, 0xF2, 0);
            if (ram[0xF3] >= 0x01 || ram[0xF2] >= 0xAF) Set(ram, 0xF2, 0x00AF);
        }

        /// <summary>07:CAEE.</summary>
        public static void Apply(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ram[0xEC] = ram[0xF0]; ram[0xED] = ram[0xF1]; ram[0xEE] = ram[0xF2]; ram[0xEF] = ram[0xF3];
        }

        // BD56..BDC1 (and BDD1..BE3C for Y): $1C/$1D = step, copy = camera - step.
        private static void Step(Span<byte> ram, int camLo, int camHi, int target, int outLo, int outHi)
        {
            int camera = ram[camLo] | ram[camHi] << 8;
            int d = (camera - target) & 0xFFFF;
            ram[0x1C] = (byte)d; ram[0x1D] = (byte)(d >> 8);
            if (ram[0x1D] < 0x80)
            {
                if (ram[0x1D] >= 0x01) { ram[0x1D] = 0; ram[0x1C] = 8; }
                else { ram[0x1D] = 0; int a = ram[0x1C] >> 3; ram[0x1C] = (byte)(a >= 8 ? 8 : a); }
            }
            else if (ram[0x1D] != 0xFF) { ram[0x1D] = 0xFF; ram[0x1C] = 0xF8; }
            else
            {
                int a = (ram[0x1C] >> 3) | 0xE0;                           // three SEC/ROR
                ram[0x1C] = (byte)(a >= 0xF8 ? a : 0xF8);
            }
            int result = (camera - (ram[0x1C] | ram[0x1D] << 8)) & 0xFFFF;
            ram[outLo] = (byte)result; ram[outHi] = (byte)(result >> 8);
        }

        private static void Set(Span<byte> ram, int low, int value) { ram[low] = (byte)value; ram[low + 1] = (byte)(value >> 8); }
    }
}
