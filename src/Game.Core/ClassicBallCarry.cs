using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Ball movement 03 (06:8D6A): the ball attached to its owner ($04D6), including
    /// the bank-04 offset routine 04:AF94 (far call $0C) and the dribble nudge, plus
    /// 06:9FE0, which releases the ball when the owner loses contact.
    /// Ball movement 02 (06:8D43): on entry 9927 and 9856 (power reset); then only far $0C
    /// (04:AF94) and the roll animation 9642 — held without surface, height or dribble handling.
    /// </summary>
    public static class ClassicBallCarry
    {
        public static void RunHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex;
            byte movement = ram[0x459 + x];
            if ((movement & 0x7F) == 2)
            {
                // 8D43
                if (movement < 0x80)
                {
                    ClassicActionTransition.InitializeMovement(ram, x, movement);
                    ClassicBallMotion.ResetPower(ram);
                }
                AttachToOwner(ram, x, rom);
                ClassicCpuSpace.FarCallEffects(ram, rom, 0x0C);
                ClassicBallMotion.AnimateRoll(ram, x, rom);
                return;
            }
            if ((movement & 0x7F) != 3) throw new NotSupportedException("Only ball movements 02/03 are implemented by this handler.");
            if (movement < 0x80) ClassicActionTransition.InitializeMovement(ram, x, movement);
            ClassicBallPass.UpdateSurface(ram, x, rom);
            ClassicBallPass.UpdateWetTimer(ram, x);
            ram[0x513] = ram[0x386 + x]; ram[0x514] = ram[0x399 + x];
            AttachToOwner(ram, x, rom);
            ClassicCpuSpace.FarCallEffects(ram, rom, 0x0C);
            ram[0x420 + x] = ram[0x42E + x] = 0;
            if (ram[0x399 + x] >= 0x80)
            {
                if (ram[0x513] >= 0x80) { ram[0x386 + x] = ram[0x513]; ram[0x399 + x] = ram[0x514]; }
                else ram[0x386 + x] = ram[0x399 + x] = 0;
            }
            ram[0x2C] = ram[0x2D] = 0;
            int owner = ram[0x4D6];
            ClassicActionTransition.Validate(ram, owner);
            int ownerMovement = ram[0x459 + owner] & 0x7F;
            if (ram[0x486 + owner] < 0x80 && ownerMovement > 0x20 && ownerMovement != 0x2F && ram[0x399 + x] < 0x80)
            {
                // Running dribble: a 0..3 pixel lead cycling with the frame counter, with a sound on 0.
                ram[0x2C] = (byte)((ram[0x300] & 7) >> 1);
                if (ram[0x2C] == 0) ClassicSoundEffects.Request(ram, 0x24, rom);
            }
            if (ram[0x4A3 + x] >= 0x80 && ram[0x2C] != 0)
            {
                ram[0x2C] = (byte)((ram[0x2C] ^ 0xFF) + 1);
                ram[0x2D] = 0xFF;
            }
            int position = (ram[0x314 + x] | ram[0x327 + x] << 8) + (ram[0x2C] | ram[0x2D] << 8);
            ram[0x314 + x] = (byte)position; ram[0x327 + x] = (byte)(position >> 8);
            if (ram[0x130 + x] != 2 && ram[0x399 + x] >= 0x80)
                ram[0x373 + x] = ram[0x386 + x] = ram[0x399 + x] = 0;
            ClassicBallMotion.AnimateRoll(ram, x, rom);
        }

        /// <summary>
        /// 04:AF94: copy the owner's velocity, position and facing, then add the per-animation offset
        /// (mirrored for a left-facing owner through the original EOR/carry negation).
        /// </summary>
        public static void AttachToOwner(Span<byte> ram, int objectIndex, ClassicPrgRom rom)
        {
            ClassicActionTransition.Validate(ram, objectIndex);
            int x = objectIndex, owner = ram[0x4D6];
            ClassicActionTransition.Validate(ram, owner);
            int a = Bank04(ram, rom, 0xB07C + (ram[0x459 + owner] & 0x7F));
            if (a >= 0x80)
            {
                int y = (a << 1) & 0xFF;
                ram[0x2C] = Bank04(ram, rom, 0xB0D8 + y);
                ram[0x2D] = Bank04(ram, rom, 0xB0D9 + y);
                a = Indirect(ram, rom, ram[0x46C + owner]);
            }
            ram[0x1D] = (byte)a;
            ram[0x1C] = ram[0x2F] = ram[0x31] = ram[0x33] = 0;
            foreach (int field in Copied) ram[field + x] = ram[field + owner];
            if (ram[0x4A3 + x] >= 0x80) ram[0x1C] = 0xFF;
            int table = (ram[0x1D] << 1) & 0xFF;
            ram[0x2C] = Bank04(ram, rom, 0xB0EF + table);
            ram[0x2D] = Bank04(ram, rom, 0xB0F0 + table);
            // B029: ASL then ADC without CLC, so bit 7 of the frame number enters as carry.
            int frame = ram[0x94 + owner];
            bool carry = (frame & 0x80) != 0;
            int index = ClassicCpuSpace.Adc((frame << 1) & 0xFF, frame, ref carry);

            carry = ram[0x1C] >= 0x80;
            int offset = Indirect(ram, rom, index);
            if (offset >= 0x80) ram[0x2F] = 0xFF;
            int lo = ClassicCpuSpace.Adc(offset ^ ram[0x1C], ram[0x314 + x], ref carry);
            ram[0x314 + x] = (byte)lo;
            ram[0x327 + x] = (byte)ClassicCpuSpace.Adc(ram[0x2F] ^ ram[0x1C], ram[0x327 + x], ref carry);

            AddSigned(ram, rom, (index + 1) & 0xFF, 0x31, 0x34D + x, 0x360 + x);
            AddSigned(ram, rom, (index + 2) & 0xFF, 0x33, 0x386 + x, 0x399 + x);
        }

        /// <summary>06:9FE0: the owner lost the ball; choose the next ball request by height.</summary>
        public static void Release(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ram[0x41E] = ram[0x410] = 0;
            if (ram[0x3A5] >= 0x80) { ram[0x485] = 1; return; }
            if ((ram[0x3A5] | ram[0x392]) == 0) { ram[0x485] = 7; return; }
            ram[0x456] = 0; ram[0x448] = 0x80;
            ram[0x485] = 6;
        }

        private static readonly int[] Copied =
            { 0x3E8, 0x3F6, 0x404, 0x412, 0x420, 0x42E, 0x314, 0x327, 0x34D, 0x360, 0x386, 0x399, 0x4A3 };

        private static void AddSigned(Span<byte> ram, ClassicPrgRom rom, int y, int sign, int lo, int hi)
        {
            bool carry = false;
            int offset = Indirect(ram, rom, y);
            if (offset >= 0x80) ram[sign] = 0xFF;
            ram[lo] = (byte)ClassicCpuSpace.Adc(offset, ram[lo], ref carry);
            ram[hi] = (byte)ClassicCpuSpace.Adc(ram[sign], ram[hi], ref carry);
        }

        private static byte Indirect(Span<byte> ram, ClassicPrgRom rom, int y) =>
            ClassicCpuSpace.Read(ram, rom, (ram[0x2C] | ram[0x2D] << 8) + y, 4);

        private static byte Bank04(Span<byte> ram, ClassicPrgRom rom, int address) => ClassicCpuSpace.Read(ram, rom, address, 4);
    }
}
