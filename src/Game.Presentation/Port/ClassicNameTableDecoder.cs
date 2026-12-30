using System;
using System.Collections.Generic;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicNameTableDecoder
    {
        private static void Validate(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (bus is null) throw new ArgumentNullException(nameof(bus));
        }

        /// <summary>07:E8E6: map the compressed CHR screen, decode it and restore sprite CHR banks.</summary>
        public static void E8E6(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)
        {
            Validate(ram, rom, bus);
            var game = new ClassicImage(ram);
            var scratch = game.Scratch;
            byte s0 = game.SpriteBank(0), s1 = game.SpriteBank(1), s2 = game.SpriteBank(2), s3 = game.SpriteBank(3); // E8E6-E8F5
            int x = scratch[0x1F]; // E8F6-E8F8
            game.BackgroundBank(0) = (byte)x; // E8F9
            x = (x + 2) & 0xFF; game.BackgroundBank(1) = (byte)x; // E8FC-E8FE
            x = (x + 2) & 0xFF; game.SpriteBank(0) = (byte)x; // E901-E903
            game.SpriteBank(1) = (byte)(++x); game.SpriteBank(2) = (byte)(++x); game.SpriteBank(3) = (byte)(++x); // E906-E90F
            int y = (scratch[0x20] << 1) & 0xFF; // E912-E915
            scratch[0x2C] = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xEB42 + y))); // E916-E919
            scratch[0x2D] = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xEB43 + y))); // E91B-E91E
            scratch[0x2A] = 0; // E920-E922
            ClassicBanks.SpriteChr(ram, bus); // E924
            ClassicBanks.BackgroundChr(ram, bus); // E927
            E941(ram, rom, bus); // E92A
            game.SpriteBank(3) = s3; game.SpriteBank(2) = s2; game.SpriteBank(1) = s1; game.SpriteBank(0) = s0; // E92D-E93A
            ClassicBanks.SpriteChr(ram, bus); // E93D
        }

        /// <summary>07:E9D2: read one stream byte into $1C, advancing $2C/$2D; CPU source bank defaults to 06.</summary>
        public static void E9D2(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, int sourceBank = 6)
        {
            Validate(ram, rom, bus);
            var game = new ClassicImage(ram);
            var scratch = game.Scratch;
            int pointer = scratch[0x2C] | scratch[0x2D] << 8;
            byte a;
            if (scratch[0x2A] >= 0x80) // E9D4-E9D8
                a = ClassicCpuSpace.Read(ram, rom, pointer, sourceBank);
            else
            {
                // E9D4 also makes a CPU read here, but BIT replaces its flags and the PPU
                // reads replace its value. Valid CHR streams stay within internal RAM mirrors.
                if (pointer >= 0x2000)
                    throw new NotSupportedException("07:E9D4: CHR stream left pattern memory and the dummy CPU read reaches I/O.");
                bus.Read(0x2002); // E9DA
                game.Slot(3).VelocityYHigh = scratch[0x2D]; // E9DD-E9DF: intentional object-RAM clobber
                bus.Write(0x2006, scratch[0x2D]); // E9E2
                bus.Write(0x2006, scratch[0x2C]); // E9E5-E9E7
                bus.Read(0x2007); // E9EA: discard stale buffer
                a = bus.Read(0x2007); // E9ED
            }
            scratch[0x1C] = a; // E9F0
            scratch[0x2C]++; // E9F2
            if (scratch[0x2C] == 0) scratch[0x2D]++; // E9F4-E9F6
        }

        /// <summary>07:E9F9: write $1C to the PPU destination $2E/$2F and advance that pointer.</summary>
        public static void E9F9(Span<byte> ram, PpuBus bus)
        {
            ClassicRam.Validate(ram);
            if (bus is null) throw new ArgumentNullException(nameof(bus));
            var scratch = new ClassicImage(ram).Scratch;
            bus.Read(0x2002); // E9F9
            bus.Write(0x2006, scratch[0x2F]); // E9FC-E9FE
            bus.Write(0x2006, scratch[0x2E]); // EA01-EA03
            bus.Write(0x2007, scratch[0x1C]); // EA06-EA08
            scratch[0x2E]++; // EA0B
            if (scratch[0x2E] == 0) scratch[0x2F]++; // EA0D-EA0F
        }

        /// <summary>07:E941: decode the selected CHR or CPU stream; shared entry for the E8BA loader.</summary>
        public static void E941(Span<byte> ram, ClassicPrgRom rom, PpuBus bus, int sourceBank = 6)
        {
            Validate(ram, rom, bus);
            var scratch = new ClassicImage(ram).Scratch;
            bus.Write(0xA000, 0); // E941-E943
            var visited = new HashSet<int>();
            while (true) // E946
            {
                int pointer = scratch[0x2C] | scratch[0x2D] << 8;
                if (!visited.Add(pointer))
                    throw new NotSupportedException("07:E946: compressed stream revisits a command address without a terminator.");
                E9D2(ram, rom, bus, sourceBank); // E946
                int command = scratch[0x1C]; // E949
                if (command == 0) return; // E94B
                int kind = command >> 6; // E94D-E952
                scratch[0x0C] = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xE955 + kind * 2))); // EC8F dispatch effects
                scratch[0x0D] = rom.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xE956 + kind * 2)));
                int x = command & 0x3F;
                switch (kind)
                {
                    case 0: // E95E-E96C: one-byte run
                        E9D2(ram, rom, bus, sourceBank);
                        do { E9F9(ram, bus); x = (x - 1) & 0xFF; } while (x != 0);
                        break;
                    case 1: // E96F-E97D: literals, zero count means 256
                        do { E9D2(ram, rom, bus, sourceBank); E9F9(ram, bus); x = (x - 1) & 0xFF; } while (x != 0);
                        break;
                    case 2: // E980-E9A0: two adjacent runs of the same value
                        scratch[0x1D] = (byte)x;
                        E9D2(ram, rom, bus, sourceBank); scratch[0x1E] = scratch[0x1C];
                        E9D2(ram, rom, bus, sourceBank);
                        x = scratch[0x1D];
                        do { E9F9(ram, bus); x = (x - 1) & 0xFF; } while (x != 0);
                        x = scratch[0x1E];
                        do { E9F9(ram, bus); x = (x - 1) & 0xFF; } while (x != 0);
                        break;
                    default: // E9A3-E9CF: repeat a literal block, rewinding its source each time
                        scratch[0x1D] = (byte)x;
                        E9D2(ram, rom, bus, sourceBank); scratch[0x1E] = scratch[0x1C];
                        scratch[0x32] = scratch[0x2C]; scratch[0x33] = scratch[0x2D];
                        do
                        {
                            x = scratch[0x1E];
                            scratch[0x2C] = scratch[0x32]; scratch[0x2D] = scratch[0x33];
                            do { E9D2(ram, rom, bus, sourceBank); E9F9(ram, bus); x = (x - 1) & 0xFF; } while (x != 0);
                            scratch[0x1D]--;
                        } while (scratch[0x1D] != 0);
                        break;
                }
            }
        }
    }
}
