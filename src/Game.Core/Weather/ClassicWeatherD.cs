using System;

namespace Kunio.Game.Core
{
    public static class ClassicWeatherD
    {
        private static byte Read(ClassicPrgRom rom, int address) =>
            rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));

        /// <summary>07:DCB1: initialise or animate weather effects 5/6 and write twelve OAM sprites.</summary>
        public static void DCB1(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int effect = cpu.WeatherEffect & 0x7F; // DCB1-DCB4
            if (effect != 5 && effect != 6) return; // DCB6-DCBE
            if (cpu.WeatherEffect >= 0x80) // DCBF-DCC2
            {
                int carry = 1; // DCCB: CMP #5; effect 5 starts with no borrow
                for (int y = 11; y >= 0; y--) // DCC4, DCE7-DCE8 / DD0F-DD10
                {
                    int a = Read(rom, 0xDDDB + y); // DCCF / DCF2
                    if (effect == 6) // DCC6-DCCD
                    {
                        a = (a ^ 0xFF) - 7; // DCF5-DCF8: SEC before SBC
                        carry = a >= 0 ? 1 : 0;
                    }
                    cpu.ParticleX(y) = (byte)a; // DCD2 / DCFA
                    a = Read(rom, 0xDDE7 + y) - cpu.Camera.ScrollYLow - (1 - carry); // DCD5-DCD8 / DCFD-DD00
                    carry = a >= 0 ? 1 : 0; // effect 5 propagates this borrow into the next particle
                    cpu.ParticleY(y) = (byte)a; // DCDB / DD03
                    cpu.ParticlePhase(y) = (byte)a; // DCDE / DD06
                    cpu.ParticleSpeed(y) = Read(rom, 0xDDF3 + y); // DCE1-DCE4 / DD09-DD0C
                }
                cpu.WeatherEffect = (byte)effect; // DCEA-DCEC / DD12-DD14
                cpu.WeatherTimer = 0; // DD17-DD19
            }
            if (cpu.MatchFlags < 0x80) // DD1C-DD20
            {
                cpu.WeatherTimer++; // DD23
                cpu.Scratch[0x0C] = (byte)(cpu.WeatherTimer & 3); // DD26-DD2B
                for (int y = 0; y < 12; y++) // DD2D, DD8C-DD8F
                {
                    cpu.Scratch[0x0D] = (byte)(y & 3); // DD2F-DD32
                    if (cpu.Scratch[0x0D] >= cpu.Scratch[0x0C]) // DD34-DD36
                    {
                        int a = cpu.ParticleX(y);
                        if (effect == 5) // DD38-DD3F
                        {
                            a += 2; // DD41-DD45
                            if (a > 0xFF) a = 0xFF; // DD47-DD49
                        }
                        else
                        {
                            a -= 2; // DD51-DD55
                            if (a < 0) a = 0; // DD57-DD59
                        }
                        cpu.ParticleX(y) = (byte)a; // DD4B / DD5B
                    }
                    if (cpu.Scratch[0x0D] == cpu.Scratch[0x0C]) // DD5E-DD62
                    {
                        cpu.ParticleSpeed(y)--; // DD64-DD6A
                        cpu.ParticleY(y) = (byte)(cpu.ParticleY(y) - cpu.ParticleSpeed(y)); // DD6D-DD74
                    }
                    cpu.ParticlePhase(y)--; // DD77-DD7D
                    if (cpu.ParticlePhase(y) >= 0x80) // DD80
                    {
                        cpu.ParticleSpeed(y) = 5; // DD82-DD84
                        cpu.ParticlePhase(y) = 0x70; // DD87-DD89
                    }
                }
            }
            for (int y = 0; y < 12; y++) // DD91-DD93, DDC5-DDCC
            {
                int x = y << 2;
                cpu.OamY(x) = cpu.ParticleY(y); // DD95-DD98
                cpu.OamX(x) = cpu.ParticleX(y); // DD9B-DD9E
                int a = cpu.OamAttributes(x);
                if (y < 9 && (cpu.ParticlePhase(y) & 7) == 0) // DDA1-DDAA
                    a = (a + 0x40) & 0xFF; // DDAC-DDB2
                else
                    a &= 0xC1; // DDB5-DDB8
                cpu.OamAttributes(x) = (byte)(a | 1); // DDBA-DDBC
                cpu.OamTile(x) = Read(rom, 0xDDFF + y); // DDBF-DDC2
            }
            if (cpu.WeatherTimer >= 0x38) cpu.WeatherEffect = 0; // DDCE-DDD7
        }
    }
}
