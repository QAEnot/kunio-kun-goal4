using System;

namespace Kunio.Game.Core
{
    public static class ClassicWeatherB
    {
        /// <summary>07:DB78: initialise or animate weather effect 3 and write twelve OAM sprites.</summary>
        public static void DB78(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (cpu.WeatherEffect == 0x83) // DB78-DB84
            {
                cpu.WeatherScreenX = 0x80; // DB86-DB88
                cpu.WeatherScreenY = 0x80; // DB8B
                cpu.Scratch[0x0C] = cpu.RandomLow; // DB8E-DB91
                cpu.Scratch[0x0D] = cpu.RandomHigh; // DB93-DB96
                int carry = 1; // DB7B: CMP #$83 sets carry, preserved until DB9E
                for (int x = 11; x >= 0; x--) // DB84, DBB2-DBB3
                {
                    cpu.Scratch[0x0D] = (byte)(cpu.Scratch[0x0C] ^ cpu.Scratch[0x0D]); // DB98-DB9C
                    int sum = cpu.Scratch[0x0D] + cpu.Scratch[0x0C] + carry; // DB9E
                    cpu.Scratch[0x0C] = (byte)sum; // DBA0
                    carry = sum >> 8;
                    cpu.ParticleSpeed(x) = 0; // DBA2-DBA4
                    cpu.ParticlePhase(x) = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xDCA5 + x))); // DBA7-DBAA
                    cpu.ParticleX(x) = cpu.Scratch[0x0C]; // DBAD-DBAF
                }
                cpu.WeatherEffect = 3; // DBB5-DBB7
            }
            if (cpu.WeatherEffect != 3) return; // DB7F-DB83
            if (cpu.MatchFlags < 0x80) // DBBA-DBBE: frozen state still emits OAM
            {
                for (int x = 11; x >= 0; x--) // DBC1, DC5E-DC61
                {
                    cpu.ParticlePhase(x)++; // DBC3
                    if (cpu.ParticlePhase(x) >= 0x6E) // DBC6-DBCB
                    {
                        cpu.ParticlePhase(x) = 0; // DBCD-DBCF
                        cpu.ParticleSpeed(x) = 0; // DBD2
                        int offset = ((cpu.RandomLow & 0x1E) - 0x0F) & 0xFF; // DBD5-DBDB
                        cpu.ParticleX(x) = (byte)(offset + cpu.WeatherScreenX); // DBDD-DBE1
                    }
                    int height = cpu.WeatherScreenY - cpu.ParticlePhase(x); // DBE4-DBE8
                    cpu.ParticleY(x) = height < 0 || height >= 0xC0 ? (byte)0xF9 : (byte)height; // DBEB-DBF6
                    int age = cpu.ParticlePhase(x); // DBF9
                    if (age < 0x14) // DBFC-DBFE
                    {
                        cpu.Scratch[0x0D] = 0; cpu.Scratch[0x0C] = 0; // DC0D-DC11
                    }
                    else if (age < 0x28) // DC00-DC02
                    {
                        cpu.Scratch[0x0D] = 1; cpu.Scratch[0x0C] = 0; // DC16-DC1C
                    }
                    else
                    {
                        cpu.Scratch[0x0D] = 1; cpu.Scratch[0x0C] = 1; // DC04-DC08
                    }
                    if (((cpu.WeatherScreenX - cpu.ParticleX(x)) & 0x80) == 0) // DC1E-DC24: CMP negative flag, not signed comparison
                    {
                        cpu.ParticleSpeed(x)++; // DC26-DC2C
                        if (cpu.ParticleSpeed(x) < 0x80) // DC2F
                            cpu.ParticleX(x) = (byte)(cpu.ParticleX(x) - cpu.Scratch[0x0C]); // DC31-DC37
                    }
                    else
                    {
                        cpu.ParticleSpeed(x)--; // DC3D-DC43
                        if (cpu.ParticleSpeed(x) >= 0x80) // DC46-DC48
                            cpu.ParticleX(x) = (byte)(cpu.ParticleX(x) + cpu.Scratch[0x0D]); // DC4B-DC51
                    }
                    cpu.ParticleX(x) = (byte)(cpu.ParticleX(x) + cpu.ParticleSpeed(x)); // DC54-DC5B
                }
            }
            for (int y = 0; y < 12; y++) // DC64-DC67, DC98-DCA1
            {
                int x = y << 2;
                byte height = 0xF9;
                if (y < cpu.Rain && cpu.ParticleY(y) < cpu.FixedHudLine) // DC68-DC76
                    height = cpu.ParticleY(y);
                cpu.OamY(x) = height; // DC79-DC7B
                cpu.OamTile(x) = 7; // DC7E-DC80
                cpu.OamAttributes(x) = cpu.ParticleSpeed(y) < 0x80 ? (byte)1 : (byte)0x41; // DC83-DC8F
                cpu.OamX(x) = cpu.ParticleX(y); // DC92-DC95
            }
        }
    }
}
