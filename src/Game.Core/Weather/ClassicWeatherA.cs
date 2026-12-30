using System;

namespace Kunio.Game.Core
{
    public static class ClassicWeatherA
    {
        private static byte Read(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));

        /// <summary>07:D993: initialise or animate weather effect 1 and its twelve OAM sprites.</summary>
        public static void D993(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (cpu.WeatherEffect == 0x81) // D993-D99F
            {
                cpu.Scratch[0x0C] = 0; // D9A1
                do
                {
                    int y = cpu.Scratch[0x0C], x = y << 2; // D9A3-D9A8
                    byte a = Read(rom, 0xDA5E + y); // D9A9
                    cpu.OamY(x) = a; // D9AC
                    cpu.ParticleY(y) = a; // D9AF
                    cpu.OamTile(x) = Read(rom, 0xDA6A + y); // D9B2-D9B5
                    cpu.OamAttributes(x) = 1; // D9B8-D9BA
                    a = (byte)(Read(rom, 0xDA46 + y) + cpu.WeatherScreenX); // D9BD-D9C1
                    cpu.OamX(x) = a; // D9C4
                    cpu.ParticleX(y) = a; // D9C7
                    cpu.Scratch[0x0C]++; // D9CA
                } while (cpu.Scratch[0x0C] != 12); // D9CC-D9D0
                cpu.WeatherEffect = 1; // D9D2-D9D7
                return;
            }
            if (cpu.WeatherEffect != 1) return; // D99A-D99E
            for (int x = 0; x < 12; x++) // D9D8, DA15-DA18
            {
                cpu.CameraWork++; // D9DA
                if (cpu.CameraWork >= 11) cpu.CameraWork = 0; // D9DD-D9E6
                int y = cpu.CameraWork; // D9E9
                int a = (cpu.ParticleY(x) + 0x40) & 0xFF; // D9EC-D9F0
                if (a >= 0xBD) a -= 0xBD; // D9F2-D9F7
                cpu.ParticleY(x) = (byte)a; // D9F9
                a = cpu.ParticleX(x == 0 ? 11 : x - 1); // D9FC-DA08: wrap predecessor to particle 11
                a = (a + Read(rom, 0xDA52 + x)) & 0xFF; // DA0A-DA0B
                cpu.ParticleX(x) = (byte)(a + Read(rom, 0xDA76 + y)); // DA0E-DA12
            }
            for (int y = 0; y < 12; y++) // DA1A-DA1D, DA3F-DA43
            {
                int x = y << 2;
                byte a = cpu.ParticleY(y); // DA1E
                if (a >= cpu.WeatherScreenY) a = 0xF8; // DA21-DA26
                cpu.OamY(x) = a; // DA28
                cpu.OamTile(x) = Read(rom, 0xDA6A + y); // DA2C-DA2F
                cpu.OamAttributes(x) = 0; // DA33-DA35
                cpu.OamX(x) = cpu.ParticleX(y); // DA39-DA3C
            }
        }

        /// <summary>07:D891: initialise or animate weather effect 2, optionally writing twelve OAM sprites.</summary>
        public static void D891(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (cpu.WeatherEffect == 0x82) // D891-D89D
            {
                for (int y = 0; y < 12; y++) // D89D-D89F, D8BB-D8BE
                {
                    cpu.ParticleY(y) = (byte)(y >> 1); // D8A0-D8A1
                    cpu.ParticleX(y) = (byte)((Read(rom, 0xD899 + y) << 1) | (y & 1)); // D8A4-D8A8: carry from LSR
                    int a = Read(rom, 0xD8A1 + y) & 0x3F; // D8AB-D8AE
                    if (a >= 0x2F) a = 0; // D8B0-D8B4
                    cpu.ParticlePhase(y) = (byte)(a | 0x80); // D8B6-D8B8
                }
                cpu.WeatherEffect = 2; // D8C0-D8C2: falls through to animation
            }
            if (cpu.WeatherEffect != 2) return; // D898-D89C
            int wind = cpu.WeatherWorkLow; // D8C5
            if (wind >= 3 && wind < 0x80) // D8C8-D8CE
            {
                cpu.Scratch[0x0C] = 0x74; cpu.Scratch[0x0D] = 0x41; // D8D0-D8D8
            }
            else if (wind >= 0x80 && wind < 0xFE) // D8CA, D8DB-D8DD
            {
                cpu.Scratch[0x0C] = 0x74; cpu.Scratch[0x0D] = 1; // D8DF-D8E7
            }
            else
            {
                cpu.Scratch[0x0C] = 0x73; cpu.Scratch[0x0D] = 1; // D8EA-D8F0
            }
            for (int y = 0; y < 12; y++) // D8F2, D947-D94A
            {
                cpu.ParticleX(y) = (byte)(cpu.ParticleX(y) + 0x80); // D8F4-D8FA
                cpu.ParticlePhase(y)--; // D8FD-D903
                int a = cpu.ParticlePhase(y);
                if (a >= 0x80) // D906
                {
                    cpu.ParticleY(y) = (byte)(cpu.ParticleY(y) + 4); // D908-D90E
                    cpu.ParticleX(y) = (byte)(cpu.ParticleX(y) + cpu.WeatherWorkLow); // D911-D918
                }
                else if (a < 0x77) // D91E-D920
                {
                    cpu.StormIndex++; // D922
                    a = Read(rom, 0xD891 + cpu.StormIndex) & 0x3C; // D925-D92C: code bytes used as a table
                    if (a >= 0x2F) a = 0; // D92E-D932
                    cpu.ParticlePhase(y) = (byte)(a | 0x80); // D934-D936
                    cpu.ParticleY(y) = 0; // D939-D93B
                    cpu.ParticleX(y) = (byte)(cpu.ParticleX(y) + 0x58); // D93E-D944
                }
            }
            if (cpu.SceneSpriteCount == 0) return; // D94C-D94F
            for (int y = 0; y < 12; y++) // D951-D954, D981-D98F
            {
                int x = y << 2;
                cpu.OamY(x) = y < cpu.Rain ? cpu.ParticleY(y) : (byte)0xF9; // D955-D964
                cpu.OamTile(x) = cpu.ParticlePhase(y) >= 0x80 ? cpu.Scratch[0x0C] : (byte)0x76; // D967-D973
                cpu.OamAttributes(x) = cpu.Scratch[0x0D]; // D976-D978
                cpu.OamX(x) = cpu.ParticleX(y); // D97B-D97E
                if (y + 1 == cpu.SceneSpriteCount) break; // D98A-D98D
            }
        }
    }
}
