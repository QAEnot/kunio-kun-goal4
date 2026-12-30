using System;

namespace Kunio.Game.Core
{
    public static class ClassicWeatherC
    {
        /// <summary>07:DA81: initialise or animate weather effect 4 and optionally emit twelve OAM sprites.</summary>
        public static void DA81(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (cpu.WeatherEffect == 0x84) // DA81-DA8F
            {
                cpu.Scratch[0x0C] = cpu.RandomLow; // DA91-DA94
                int x = cpu.RandomLow & 7; // DA96-DA98
                cpu.Scratch[0x0D] = cpu.RandomHigh; // DA99-DA9C
                int y = 11; // DA8F
                while (true)
                {
                    cpu.ParticleX(x) = cpu.Scratch[0x0C]; // DA9E-DAA0
                    cpu.ParticlePhase(x) = (byte)(cpu.Scratch[0x0C] ^ cpu.Scratch[0x0D]); // DAA3-DAA5
                    cpu.ParticleY(x) = (byte)(y << 4); // DAA8-DAAD
                    cpu.Scratch[0x0D] = (byte)(cpu.Scratch[0x0C] ^ cpu.Scratch[0x0D]); // DAB0-DAB4
                    cpu.Scratch[0x0C] = (byte)(cpu.Scratch[0x0D] + cpu.Scratch[0x0C]); // DAB6-DAB8: fourth ASL left carry zero for Y=0..11
                    x--; // DABA
                    if (x < 0) x = 11; // DABB-DABD
                    y -= 2; // DABF-DAC0
                    if (y >= 0) continue; // DAC1
                    if (y == -2) break; // DAC3-DAC5: second pass ends at $FE
                    y = 10; // DAC7-DAC9: first pass ended at $FF
                }
                cpu.WeatherEffect = 4; // DACC-DACE: falls through to animation
            }
            if (cpu.WeatherEffect != 4) return; // DA88-DA8C
            cpu.Scratch[0x0C] = cpu.WeatherWorkLow; // DAD1-DAD4
            cpu.Scratch[0x0D] = cpu.WeatherWorkHigh; // DAD6-DAD9
            for (int x = 11; x >= 0; x--) // DADB, DB33-DB34
            {
                int a = (cpu.ParticleX(x) + cpu.Scratch[0x0C]) & 0xFF; // DADD-DAE1
                cpu.ParticleX(x) = (byte)(a + 0x80); // DAE3-DAE6: independent CLC
                cpu.ParticleY(x) = (byte)(cpu.ParticleY(x) + cpu.Scratch[0x0D]); // DAE9-DAEF
                if ((cpu.ParticlePhase(x) & 0x40) != 0) // DAF2-DAF7
                {
                    cpu.ParticleX(x) = (byte)(cpu.ParticleX(x) + cpu.WeatherWorkLow); // DAF9-DB00
                    cpu.ParticleY(x) = (byte)(cpu.ParticleY(x) + cpu.WeatherWorkHigh); // DB03-DB0A
                }
                int carry = cpu.ParticleY(x) >= 0xB2 ? 1 : 0; // DB0D-DB12: CMP carry survives both wrap branches
                if (carry != 0)
                {
                    if (cpu.WeatherWorkHigh < 0x80) // DB14-DB17
                        cpu.ParticleY(x) = (byte)(cpu.ParticlePhase(x) & 7); // DB19-DB1E
                    else
                        cpu.ParticleY(x) = (byte)((cpu.ParticlePhase(x) & 3) | 0xB0); // DB21-DB28
                }
                cpu.ParticlePhase(x) = (byte)(cpu.ParticlePhase(x) + 1 + carry); // DB2B-DB30
            }
            if (cpu.SceneSpriteCount == 0) return; // DB36-DB3D
            for (int y = 0; y < 12; y++) // DB38-DB39, DB66-DB74
            {
                int x = y << 2;
                cpu.OamY(x) = y < cpu.Rain ? cpu.ParticleY(y) : (byte)0xF9; // DB3F-DB4E
                cpu.OamTile(x) = 7; // DB51-DB53
                cpu.OamAttributes(x) = (byte)((cpu.ParticlePhase(y) & 0xC0) | 1); // DB56-DB5D
                cpu.OamX(x) = cpu.ParticleX(y); // DB60-DB63
                if (y + 1 == cpu.SceneSpriteCount) break; // DB6B-DB6E
            }
        }
    }
}
