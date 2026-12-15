using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 07:CEBD animation-script interpreter. The caller has set $30/$31 (script table)
    /// and $32/$33 (end handler, executed by the $FF command through JMP ($32)).
    /// Scripts are read with <paramref name="sourceBank"/> mapped at $8000-$BFFF.
    /// </summary>
    internal static class ClassicAnimationScript
    {
        public delegate void EndHandler(Span<byte> ram, int objectIndex, ClassicPrgRom rom);

        public static void Run(Span<byte> ram, int x, byte index, ClassicPrgRom rom, int sourceBank, EndHandler end)
        {
            int y = (index << 1) & 0xFF;
            int table = ram[0x30] | ram[0x31] << 8;
            ram[0x2C] = ram[0x2E] = Read(ram, rom, table + y, sourceBank);
            ram[0x2D] = ram[0x2F] = Read(ram, rom, table + ((y + 1) & 0xFF), sourceBank);
            if (Script(ram, rom, 0x2E, 0, sourceBank) == 0xFD)
            {
                y = (((ram[0x46C + x] << 1) & 0xFF) + 1) & 0xFF;
                ram[0x2C] = Script(ram, rom, 0x2E, y, sourceBank);
                ram[0x2D] = Script(ram, rom, 0x2E, (y + 1) & 0xFF, sourceBank);
            }
            Interpret(ram, x, rom, end, new Source(rom, sourceBank, null));
        }

        /// <summary>E27.f: a custom super's script (same commands and RAM effects; the bytes are not in the ROM, so the pointer
        /// scratch <c>$2C-$2F</c> is cleared instead of read from a table).</summary>
        public static void Run(Span<byte> ram, int x, byte[] script, ClassicPrgRom rom, EndHandler end)
        {
            if (script is null) throw new ArgumentNullException(nameof(script));
            ram[0x2C] = ram[0x2D] = ram[0x2E] = ram[0x2F] = 0;
            Interpret(ram, x, rom, end, new Source(rom, 0, script));
        }

        private readonly struct Source
        {
            private readonly ClassicPrgRom _rom;
            private readonly int _bank;
            private readonly byte[]? _bytes;

            public Source(ClassicPrgRom rom, int bank, byte[]? bytes) { _rom = rom; _bank = bank; _bytes = bytes; }

            public byte At(Span<byte> ram, int y) =>
                _bytes is null ? Script(ram, _rom, 0x2C, y, _bank) : y < _bytes.Length ? _bytes[y] : (byte)0xFF;
        }

        private static void Interpret(Span<byte> ram, int x, ClassicPrgRom rom, EndHandler end, Source source)
        {
            int y;
            for (int iterations = 0; iterations < 1024; iterations++)
            {
                y = (ram[0x94 + x] << 1) & 0xFF;
                byte command = source.At(ram, y);
                switch (command)
                {
                    case 0:
                        ram[0x74 + x] = source.At(ram, (y + 1) & 0xFF);
                        return;
                    case 0xFF:
                        ram[0x44] = (byte)y;
                        end(ram, x, rom);
                        ram[0x74 + x] = source.At(ram, (ram[0x44] - 1) & 0xFF);
                        return;
                    case 0xFE:
                        ram[0x94 + x] = ram[0x87 + x] = 0;
                        continue;
                    case 0xFC:
                        ram[0x94 + x] = source.At(ram, (y + 1) & 0xFF);
                        ram[0x87 + x] = 0;
                        continue;
                    case 0xF0:
                        if ((ram[0x486 + x] & 0x40) != 0) ram[0x485] = source.At(ram, (y + 1) & 0xFF);
                        ram[0x94 + x]++;
                        continue;
                    case 0xF1:
                        ClassicSoundEffects.Request(ram, source.At(ram, (y + 1) & 0xFF), rom);
                        ram[0x94 + x]++;
                        continue;
                    case 0xF2:
                        ram[0x5C] = source.At(ram, (y + 1) & 0xFF);
                        ram[0x65A] = (byte)((ram[0x65A] & 0x7F) | ram[0x68C]);
                        ram[0x65B] = (byte)((ram[0x65B] & 0x7F) | ram[0x68D]);
                        ram[0x94 + x]++;
                        continue;
                }
                ram[0x1C] = command;
                ram[0x87 + x]++;
                if (ram[0x87 + x] <= command)
                {
                    ram[0x74 + x] = source.At(ram, (y + 1) & 0xFF);
                    return;
                }
                ram[0x94 + x]++;
                ram[0x87 + x] = 0;
            }
            throw new InvalidOperationException("Animation script did not reach a frame in 1024 commands.");
        }

        /// <summary>LDA (zp),Y with the pointer re-read from RAM.</summary>
        private static byte Script(Span<byte> ram, ClassicPrgRom rom, int zp, int y, int bank) =>
            Read(ram, rom, (ram[zp] | ram[zp + 1] << 8) + y, bank);

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address, int bank) =>
            ClassicCpuSpace.Read(ram, rom, address, bank);
    }
}
