using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Marker objects $0E..$12, literal ports:
    /// <list type="bullet">
    /// <item><c>06:BECC</c>: unless $5C bit 1, runs 07:CBD6 and then 07:EB8C (sprite list) for
    /// X = $0E (or $0F on sub-screen 1) .. $12.</item>
    /// <item><c>07:CBD6</c>: handler by movement $0459+X through 07:CBE8 (bit 7 is set on first
    /// run): 0 nothing; 1 the ball ($0C); 2..5 the object from 07:CD29 (bit 7: the controlled
    /// player $0568+n, hidden with animation $7F when none, when $0650 bit 7, or in the $57
    /// bit-5 mode while that player is invisible). The animation comes from 07:CD23. On screen
    /// (X 8..$FF, Y $18..$DF from the camera copy $F0..$F3) the marker floats $20 above the
    /// target; otherwise it moves to the overview position camera + 07:CD1F/CD21 ($60, $CD) + target / 16
    /// with Z = 0, or hides on sub-screen 1.</item>
    /// </list>
    /// The first subtraction at CC52 has no SEC: the borrow is bit 7 of the movement byte at entry
    /// (ASL at CBD9). Gameplay names are working hypotheses.
    /// </summary>
    public static class ClassicMarkers
    {
        /// <summary>06:BECC.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if ((ram[0x5C] & 0x02) != 0) return;
            int x = ram[0x59] == 0x01 ? 0x0F : 0x0E;
            for (; x < 0x13; x++)
            {
                Update(ram, x, rom);
                ClassicSpriteOrder.Append(ram, x, rom);
            }
        }

        /// <summary>07:CBD6.</summary>
        public static void Update(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int movement = ram[0x459 + x];
            int index = (movement << 1) & 0xFF;
            int carry = movement >> 7;
            int handler = Fixed(rom, 0xCBE8 + index) | Fixed(rom, 0xCBE9 + index) << 8;
            ram[0x2C] = (byte)handler;                                                  // JMP ($2C)
            ram[0x2D] = (byte)(handler >> 8);
            int y;
            switch (handler)
            {
                case 0xCBF4: return;
                case 0xCBF5:
                    ram[0x459 + x] |= 0x80;
                    ram[0x74 + x] = 0x84;
                    y = 0x0C;
                    ram[0x44] = 0x0C;
                    Overview(ram, x, y, rom);
                    return;
                case 0xCC0B:
                    ram[0x459 + x] |= 0x80;
                    break;
                default:
                    throw new NotSupportedException($"Marker movement ${movement:X2} selects ${handler:X4} outside the 07:CBE8 handlers.");
            }

            int kind = ram[0x459 + x] & 0x7F;
            ram[0x74 + x] = Fixed(rom, 0xCD23 + kind);
            int target = Fixed(rom, 0xCD29 + kind);
            if (target >= 0x80)
            {
                int player = ram[0x568 + (target & 0x7F)];
                if (player < 0x80)
                {
                    ram[0x44] = (byte)player;
                    if (ram[0x650 + player] < 0x80 && ((ram[0x57] & 0x20) == 0 || ram[0xD9 + player] != 0)) goto Follow;
                }
                // CC41
                ram[0x74 + x] = 0x7F;
                target = 0;
            }
            ram[0x44] = (byte)target;                                                  // CC48

        Follow:
            // CC4A
            y = ram[0x44];
            ram[0x314 + x] = ram[0x314 + y];
            int d = ram[0x314 + y] - ram[0xF0] - (1 - carry);
            ram[0x1C] = (byte)d;
            carry = d < 0 ? 0 : 1;
            ram[0x327 + x] = ram[0x327 + y];
            d = ram[0x327 + y] - ram[0xF1] - (1 - carry);
            ClassicViewRule rule = ClassicStepState.CurrentRule;
            bool outside = rule == ClassicViewRule.Wide                                       // E11.g: the 16:9 view
                ? !WideView.Contains(ram[0xF0] | ram[0xF1] << 8, ram[0x314 + y] | ram[0x327 + y] << 8)
                : rule == ClassicViewRule.Fill                                                  // E19.b: the fill area
                ? !FillView.Contains(ram[0xF0] | ram[0xF1] << 8, ram[0x314 + y] | ram[0x327 + y] << 8)
                : (d & 0xFF) != 0 || ram[0x1C] < 0x08;
            if (outside) { Overview(ram, x, y, rom); return; }
            ram[0x34D + x] = ram[0x34D + y];
            d = ram[0x34D + y] - ram[0xF2];
            ram[0x1C] = (byte)d;
            carry = d < 0 ? 0 : 1;
            ram[0x360 + x] = ram[0x360 + y];
            d = ram[0x360 + y] - ram[0xF3] - (1 - carry);
            bool above;
            if (rule == ClassicViewRule.Fill)
            {
                // E19.b: the window's top moves up with the fill area's (camera Y − FillView.Top lines); the bottom stays.
                int camera = ram[0xF2] | ram[0xF3] << 8;
                int rel = (ram[0x34D + y] | ram[0x360 + y] << 8) - camera;
                above = rel < 0x18 - FillView.Up(camera) || rel >= 0xE0;
            }
            else above = (d & 0xFF) != 0 || ram[0x1C] < 0x18 || ram[0x1C] >= 0xE0;
            if (above) { Overview(ram, x, y, rom); return; }
            int z = (ram[0x386 + y] | ram[0x399 + y] << 8) + 0x20;
            ram[0x386 + x] = (byte)z;
            ram[0x399 + x] = (byte)(z >> 8);
        }

        // CC9C
        private static void Overview(Span<byte> ram, int x, int y, ClassicPrgRom rom)
        {
            if (ram[0x59] == 0x01) { ram[0x74 + x] = 0x7F; return; }
            int px = ram[0x314 + y] | ram[0x327 + y] << 8, py = ram[0x34D + y] | ram[0x360 + y] << 8;
            px >>= 4; py >>= 4;
            ram[0x2C] = (byte)px; ram[0x2D] = (byte)(px >> 8);
            ram[0x2E] = (byte)py; ram[0x2F] = (byte)(py >> 8);
            int mx = ((ram[0xF0] | ram[0xF1] << 8) + (Fixed(rom, 0xCD1F) | Fixed(rom, 0xCD20) << 8) + px) & 0xFFFF;
            int my = ((ram[0xF2] | ram[0xF3] << 8) + (Fixed(rom, 0xCD21) | Fixed(rom, 0xCD22) << 8) + py) & 0xFFFF;
            ram[0x314 + x] = (byte)mx; ram[0x327 + x] = (byte)(mx >> 8);
            ram[0x34D + x] = (byte)my; ram[0x360 + x] = (byte)(my >> 8);
            ram[0x386 + x] = 0; ram[0x399 + x] = 0;
        }

        private static byte Fixed(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
    }
}
