using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Literal 04:B850..B8A7 kickoff input routing. RAM-only contract;
    /// does not execute the requested action or advance the match.
    /// </summary>
    public static class ClassicKickoffInput
    {
        public static void Route(Span<byte> ram, ClassicPrgRom rom)
        {
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            int owner = ram[0x4D6];
            int pad = 0;
            if ((ram[0x650] & ram[0x651] & 0x80) == 0)
            {
                while (pad < 4 && ram[0x568 + pad] != owner) pad++;
                if (pad < 4)
                {
                    int press = ram[0x08 + pad];
                    // The original leaves X as the PAD index on these branches.
                    if ((press & 0x80) != 0) { ram[0x479 + pad] = 0x0A; return; }
                    if ((press & 0x40) != 0) { ram[0x479 + pad] = 9; return; }
                    // Start/Select are intentionally read from P1, not owner pad.
                    // A receiver's Select must not launch the other side's kickoff.
                    int mask = ClassicStepState.Current?.Passes.RestartCall > 0 ? 0x10 : 0x30;
                    if ((ram[0x08] & mask) != 0) { ram[0x479 + pad] = 0x0A; return; }
                    int direction = (ram[0x04 + pad] >> 2) & 3;
                    // Index 3 reads the adjacent opcode byte in the original ROM.
                    ram[0x4B0 + owner] = rom.ReadByte(ClassicRomAddress.Source(4, (ushort)(0xB8A8 + direction)));
                    return;
                }
            }
            if ((ram[0x300] & 0x1F) != 0) return;
            ram[0x67E + owner] = (byte)(owner | 0x12);
            ram[0x479 + owner] = 0x0A;
        }
    }
}
