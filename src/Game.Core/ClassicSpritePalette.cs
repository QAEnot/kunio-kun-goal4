using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Sprite palette selection in the ball object step (07:D5EF, exported as 0x01D5FF)
    /// and the palette buffer builder 07:D0D5 with its colour helper 07:D15F.
    /// Presentation data, ported literally because the step is compared on all RAM.
    /// <list type="bullet">
    /// <item>D5EF: unless weather effect $0466 (low 7 bits) is 1, the sprite palette number
    /// $05AE becomes 07:D617[0/1/2] by bits 7/6 of the wet-ball timer $050D; on a change the
    /// buffer is rebuilt and $06D9 = $3F requests the PPU upload.</item>
    /// <item>D0D5: 32 colours into $06DC.. from background palettes $05AC/$05AD (pointer table
    /// 07:D2FB) and, unless $05B2 bit 0, sprite palettes $05AE..$05B1 (07:D1B7), each adjusted
    /// for brightness $05B4; then colour 0 is copied to every fourth entry.</item>
    /// </list>
    /// D0D5 leaves X = 16 or 32. <see cref="SelectForBall"/> returns the X register the caller
    /// continues with: the object step calls 06:B2A4 next with that X.
    /// </summary>
    public static class ClassicSpritePalette
    {

        /// <summary>07:D5EF. Returns the X register at RTS.</summary>
        public static int SelectForBall(Span<byte> ram, int x, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if ((cpu.WeatherEffect & 0x7F) == 0x01) return x;
            int y = 0;
            int wet = cpu.WetTimer;
            if ((wet & 0x80) == 0)
            {
                y++;
                if ((wet & 0x40) == 0) y++;
            }

            byte palette = Fixed(rom, 0xD617 + y);
            if (palette == cpu.SpritePalette(0)) return x;
            cpu.SpritePalette(0) = palette;
            x = BuildBuffer(ram, rom);
            cpu.PaletteAddressHigh = 0x3F;
            return x;
        }

        /// <summary>
        /// 07:D0D5. Returns the X register at RTS. <paramref name="sourceBank"/> is the bank mapped at
        /// $8000-$BFFF during the call (06 in the object step, 01 inside far $1E); it only matters for
        /// palette pointers outside the fixed bank.
        /// </summary>
        public static int BuildBuffer(Span<byte> ram, ClassicPrgRom rom, int sourceBank = 6)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int x = 0;
            cpu.PaletteAddressLow = 0;
            cpu.PaletteCount = 0x10;
            cpu.Scratch[0x1C] = 0;
            do
            {
                // D0E3
                int y = (cpu.BackgroundPalette(((x >> 3) & 1)) << 1) & 0xFF;
                cpu.Scratch[0x2C] = Fixed(rom, 0xD2FB + y);
                cpu.Scratch[0x2D] = Fixed(rom, 0xD2FC + y);
                do
                {
                    // D0F9
                    y = ((x >> 2) & 1) << 1;
                    int table = cpu.Scratch[0x2C] | cpu.Scratch[0x2D] << 8;
                    cpu.Scratch[0x30] = ClassicCpuSpace.Read(ram, rom, table + y, sourceBank);
                    cpu.Scratch[0x31] = ClassicCpuSpace.Read(ram, rom, table + ((y + 1) & 0xFF), sourceBank);
                    x = Colours(ram, rom, x, sourceBank);
                } while ((x & 0x07) != 0);
            } while ((x & 0x0F) != 0);

            if ((cpu.FadeFlags & 0x01) == 0)
            {
                cpu.PaletteCount = (byte)(cpu.PaletteCount + 0x10);
                do
                {
                    // D128
                    int y = (cpu.SpritePalette(((x >> 2) & 3)) << 1) & 0xFF;
                    cpu.Scratch[0x30] = Fixed(rom, 0xD1B7 + y);
                    cpu.Scratch[0x31] = Fixed(rom, 0xD1B8 + y);
                    x = Colours(ram, rom, x, sourceBank);
                } while ((x & 0x0F) != 0);
            }

            // D149
            if (cpu.PaletteCount == 0) return x;
            byte backdrop = cpu.Palette(0);
            for (int y = 4; y < 0x20; y += 4) cpu.Palette(y) = backdrop;
            return x;
        }

        // 07:D15F: four colours from ($30) into $06DC+X, brightness-adjusted.
        private static int Colours(Span<byte> ram, ClassicPrgRom rom, int x, int sourceBank)
        {
            var cpu = ClassicImage.From(ram);
            int y = 0;
            do
            {
                int a;
                int brightness = cpu.Brightness;
                if (brightness == 0) a = 0x0F;
                else
                {
                    a = ClassicCpuSpace.Read(ram, rom, (cpu.Scratch[0x30] | cpu.Scratch[0x31] << 8) + y, sourceBank);
                    if (x >= cpu.Scratch[0x1C] && a >= brightness)
                        a = (((a & 0x0F) | brightness) - 0x10) & 0xFF;
                }

                cpu.Palette(x) = (byte)a;
                y++;
                x = (x + 1) & 0xFF;
            } while ((x & 0x03) != 0);
            return x;
        }

        private static byte Fixed(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
    }
}
