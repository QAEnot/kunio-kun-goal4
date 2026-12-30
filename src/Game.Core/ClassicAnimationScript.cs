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
            var cpu = ClassicImage.From(ram);
            int y = (index << 1) & 0xFF;
            int table = cpu.Scratch[0x30] | cpu.Scratch[0x31] << 8;
            cpu.Scratch[0x2C] = cpu.Scratch[0x2E] = Read(ram, rom, table + y, sourceBank);
            cpu.Scratch[0x2D] = cpu.Scratch[0x2F] = Read(ram, rom, table + ((y + 1) & 0xFF), sourceBank);
            if (Script(ram, rom, 0x2E, 0, sourceBank) == 0xFD)
            {
                y = (((cpu.Slot(x).AnimationDirection << 1) & 0xFF) + 1) & 0xFF;
                cpu.Scratch[0x2C] = Script(ram, rom, 0x2E, y, sourceBank);
                cpu.Scratch[0x2D] = Script(ram, rom, 0x2E, (y + 1) & 0xFF, sourceBank);
            }
            Interpret(ram, x, rom, end, new Source(rom, sourceBank, null));
        }

        /// <summary>E27.f: a custom super's script (same commands and RAM effects; the bytes are not in the ROM, so the pointer
        /// scratch <c>$2C-$2F</c> is cleared instead of read from a table).</summary>
        public static void Run(Span<byte> ram, int x, byte[] script, ClassicPrgRom rom, EndHandler end)
        {
            var cpu = ClassicImage.From(ram);
            if (script is null) throw new ArgumentNullException(nameof(script));
            cpu.Scratch[0x2C] = cpu.Scratch[0x2D] = cpu.Scratch[0x2E] = cpu.Scratch[0x2F] = 0;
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
            var cpu = ClassicImage.From(ram);
            int y;
            for (int iterations = 0; iterations < 1024; iterations++)
            {
                y = (cpu.Slot(x).AnimationFrame << 1) & 0xFF;
                byte command = source.At(ram, y);
                switch (command)
                {
                    case 0:
                        cpu.Slot(x).Animation = source.At(ram, (y + 1) & 0xFF);
                        return;
                    case 0xFF:
                        cpu.Scratch[0x44] = (byte)y;
                        end(ram, x, rom);
                        cpu.Slot(x).Animation = source.At(ram, (cpu.Scratch[0x44] - 1) & 0xFF);
                        return;
                    case 0xFE:
                        cpu.Slot(x).AnimationFrame = cpu.Slot(x).AnimationTimer = 0;
                        continue;
                    case 0xFC:
                        cpu.Slot(x).AnimationFrame = source.At(ram, (y + 1) & 0xFF);
                        cpu.Slot(x).AnimationTimer = 0;
                        continue;
                    case 0xF0:
                        if ((cpu.Slot(x).StateFlags & 0x40) != 0) cpu.Ball.QueuedAction = source.At(ram, (y + 1) & 0xFF);
                        cpu.Slot(x).AnimationFrame++;
                        continue;
                    case 0xF1:
                        ClassicSoundEffects.Request(ram, source.At(ram, (y + 1) & 0xFF), rom);
                        cpu.Slot(x).AnimationFrame++;
                        continue;
                    case 0xF2:
                        cpu.MatchFlags = source.At(ram, (y + 1) & 0xFF);
                        cpu.Slot(10).Control = (byte)((cpu.Slot(10).Control & 0x7F) | cpu.Team(0).SavedKeeper);
                        cpu.Slot(11).Control = (byte)((cpu.Slot(11).Control & 0x7F) | cpu.Team(1).SavedKeeper);
                        cpu.Slot(x).AnimationFrame++;
                        continue;
                }
                cpu.Scratch[0x1C] = command;
                cpu.Slot(x).AnimationTimer++;
                if (cpu.Slot(x).AnimationTimer <= command)
                {
                    cpu.Slot(x).Animation = source.At(ram, (y + 1) & 0xFF);
                    return;
                }
                cpu.Slot(x).AnimationFrame++;
                cpu.Slot(x).AnimationTimer = 0;
            }
            throw new InvalidOperationException("Animation script did not reach a frame in 1024 commands.");
        }

        /// <summary>LDA (zp),Y with the pointer re-read from RAM.</summary>
        private static byte Script(Span<byte> ram, ClassicPrgRom rom, int zp, int y, int bank) =>
            Read(ram, rom, ClassicImage.From(ram).ScratchWord(zp).Value + y, bank);

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address, int bank) =>
            ClassicCpuSpace.Read(ram, rom, address, bank);
    }
}
