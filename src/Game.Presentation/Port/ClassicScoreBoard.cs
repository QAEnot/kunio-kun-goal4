using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    /// <summary>
    /// The PPU part of far call $05 (01:B8A1, score screen after a goal or a half): 01:B55C team names and scores on
    /// the scoreboard, 01:B955 the field border rows. RAM effects as in Core's <c>ClassicCrowdSetup</c>.
    /// </summary>
    public static class ClassicScoreBoard
    {
        private const int Bank = 1;

        /// <summary>01:B55C..B5EA: for both teams the name (B5F3, or B858 on sub-screen 7) and the score digits
        /// (one or two, B6D8), then the two tiles at $256F/$2570.</summary>
        public static void Scores(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            var game = new ClassicImage(ram);
            var scratch = game.Scratch;
            Check(ram, rom, bus);
            for (int x = 0; x < 2; x++)                                             // B55C, B5B4-B5B9
            {
                scratch[0x2C] = 0x24;                                               // B55E-B560
                scratch[0x2D] = Rom(rom, 0xB5EB + x);                               // B562-B565
                scratch[0x1C] = (byte)(game.Team(x).Identity & 0x0F);               // B567-B56C
                Name(ram, rom, bus);                                                // B56E
                int score = game.Team(x).Score;
                if ((score & 0xF0) == 0)                                            // B571-B576
                {
                    scratch[0x2C] = 0x25; scratch[0x2D] = Rom(rom, 0xB5ED + x);     // B578-B57F
                    scratch[0x1C] = (byte)score;                                    // B581-B584
                    Digit(ram, rom, bus);                                           // B586
                }
                else
                {
                    scratch[0x2C] = 0x25; scratch[0x2D] = Rom(rom, 0xB5EF + x);     // B58C-B593
                    scratch[0x1C] = (byte)(score >> 4);                             // B595-B59C
                    Digit(ram, rom, bus);                                           // B59E
                    scratch[0x2C] = 0x25; scratch[0x2D] = Rom(rom, 0xB5F1 + x);     // B5A1-B5A8
                    scratch[0x1C] = (byte)(score & 0x0F);                           // B5AA-B5AF
                    Digit(ram, rom, bus);                                           // B5B1
                }
            }
            for (int lo = 0x6F; lo <= 0x70; lo++)                                   // B5BC-B5E7
            {
                bus.Read(0x2002);
                bus.Write(0x2006, 0x25); bus.Write(0x2006, (byte)lo);
                bus.Write(0x2007, 0x36); bus.Write(0x2007, 0x46);
            }
        }

        /// <summary>01:B955..B9A7: the six-byte border pattern of the ground (B9A8[$05FB &amp; $0F]) down columns $2300 and
        /// $2700 rows 0..$1F, PPUCTRL +32.</summary>
        public static void Border(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            var game = new ClassicImage(ram);
            var scratch = game.Scratch;
            Check(ram, rom, bus);
            int y = ((game.Surface & 0x0F) << 1) & 0xFF;                            // B955-B95B
            scratch[0x2C] = Rom(rom, 0xB9A8 + y);                                   // B95C-B95F
            scratch[0x2D] = Rom(rom, 0xB9A9 + y);                                   // B961-B964
            int pattern = scratch[0x2C] | scratch[0x2D] << 8;
            foreach (int hi in new[] { 0x23, 0x27 })                                // B966-B979
            {
                scratch[0x1C] = (byte)hi; scratch[0x1D] = 0;
                game.ControlShadow |= 0x04; bus.Write(0x2000, game.ControlShadow);  // B97D-B983
                do
                {
                    bus.Read(0x2002);                                               // B986
                    bus.Write(0x2006, scratch[0x1C]); bus.Write(0x2006, scratch[0x1D]); // B989-B990
                    for (int i = 0; i < 6; i++) bus.Write(0x2007, ClassicCpuSpace.Read(ram, rom, pattern + i, Bank));   // B993-B99D
                    scratch[0x1D]++;                                                // B99F
                }
                while (scratch[0x1D] < 0x20);                                       // B9A1-B9A5
            }
        }

        // B5F3 (B858 on sub-screen 7)
        private static void Name(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            var game = new ClassicImage(ram);
            var scratch = game.Scratch;
            if (game.Subscreen == 0x07)                                             // B5F3-B5F9
            {
                game.ControlShadow &= 0xFB; bus.Write(0x2000, game.ControlShadow);  // B858-B85E
                for (int row = 0; row < 2; row++)                                   // B861-B896
                {
                    bus.Read(0x2002);
                    bus.Write(0x2006, 0x24); bus.Write(0x2006, (byte)(row == 0 ? 0xCC : 0xEC));
                    for (int i = 0; i < 8; i++) bus.Write(0x2007, (byte)(Rom(rom, 0xB899 + i) + (row == 0 ? 0 : 0x10)));
                }
                return;
            }
            game.ControlShadow &= 0xFB; bus.Write(0x2000, game.ControlShadow);      // B5FC-B602
            int y = (scratch[0x1C] << 1) & 0xFF;                                    // B605-B608
            scratch[0x2E] = Rom(rom, 0xB650 + y); scratch[0x2F] = Rom(rom, 0xB651 + y); // B609-B611
            int name = scratch[0x2E] | scratch[0x2F] << 8;
            bus.Read(0x2002);                                                       // B615
            bus.Write(0x2006, scratch[0x2C]); bus.Write(0x2006, scratch[0x2D]);     // B618-B61F
            for (int i = 0; i < 8; i++) bus.Write(0x2007, ClassicCpuSpace.Read(ram, rom, name + i, Bank));   // B622-B62A
            bus.Read(0x2002);                                                       // B62E
            bus.Write(0x2006, scratch[0x2C]); bus.Write(0x2006, (byte)(scratch[0x2D] + 0x20));   // B631-B63B
            for (int i = 0; i < 8; i++)                                             // B63E-B64D
            {
                int t = ClassicCpuSpace.Read(ram, rom, name + i, Bank);
                bus.Write(0x2007, (byte)(t == 0x35 ? t : t + 0x10));
            }
        }

        // B6D8: a 6x4 digit, written as four columns of six bytes with PPUCTRL +32
        private static void Digit(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            var game = new ClassicImage(ram);
            var scratch = game.Scratch;
            game.ControlShadow |= 0x04; bus.Write(0x2000, game.ControlShadow);      // B6D8-B6DE
            int y = (scratch[0x1C] << 1) & 0xFF;                                    // B6E1-B6E4
            scratch[0x2E] = Rom(rom, 0xB754 + y); scratch[0x2F] = Rom(rom, 0xB755 + y); // B6E5-B6ED
            int digit = scratch[0x2E] | scratch[0x2F] << 8;
            for (int column = 0; column < 4; column++)                              // B6EF-B751
            {
                if (column > 0) scratch[0x2D]++;                                    // B708, B721, B73A
                bus.Read(0x2002);
                bus.Write(0x2006, scratch[0x2C]); bus.Write(0x2006, scratch[0x2D]);
                for (int i = 0; i < 6; i++) bus.Write(0x2007, ClassicCpuSpace.Read(ram, rom, digit + column * 6 + i, Bank));
            }
        }

        private static void Check(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
        }

        private static byte Rom(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(Bank, (ushort)address));
    }
}
