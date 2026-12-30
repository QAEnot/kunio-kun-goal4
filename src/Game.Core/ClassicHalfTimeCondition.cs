using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// 07:C335 → 00:BF06, literal port: at the end of the half-time menu every player number
    /// X = $0B..0 gets its low nibble of $05D5+X (0..$0F) moved by one step per rule, up (+1, at most
    /// $0F) or down (−1, at least 0). The rule set is 00:BF1F[X] &amp; 3:
    /// <list type="bullet">
    /// <item>0: in the line-up (BF7C: up when the line-up row 00:BF98[1.5·slot + $0530] equals the
    /// player's role bits 00:BF1F[X] &amp; $F0, else down), down when not in the line-up (BFAA),
    /// up when team 0 trails (BFBA).</item>
    /// <item>1: BF7C, down when team 0 trails (BFC6), BFAA, up when team 0 leads (BFD2).</item>
    /// <item>2: BFBA, up when in the line-up (BFB2).</item>
    /// <item>3: random (07:EE35 result positive: up, negative: down).</item>
    /// </list>
    /// "In the line-up" means one of team 0's slots $0532 + 0, 2, …, $0A holds X. The rule dispatch
    /// (07:EC8F) leaves the handler address in $0C/$0D. Meaning of $05D5 (condition/morale) and
    /// of the roles is a working hypothesis.
    /// </summary>
    public static class ClassicHalfTimeCondition
    {
        /// <summary>07:C335 called with bank 06 mapped.</summary>
        public static void Run(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            for (int x = 0x0B; x >= 0; x--)
            {
                cpu.Scratch[0x1C] = (byte)(cpu.Condition(x) & 0x0F);
                int role = Bank00(rom, 0xBF1F + x);
                int kind = role & 0x03;
                int handler = Bank00(rom, 0xBF17 + kind * 2) | Bank00(rom, 0xBF18 + kind * 2) << 8;
                cpu.Scratch[0x0C] = (byte)handler;                                      // EC8F
                cpu.Scratch[0x0D] = (byte)(handler >> 8);
                switch (kind)
                {
                    case 0: LineUp(ram, rom, x, role); NotInLineUpDown(ram, x); TrailingUp(ram); break;
                    case 1: LineUp(ram, rom, x, role); TrailingDown(ram); NotInLineUpDown(ram, x); LeadingUp(ram); break;
                    case 2: TrailingUp(ram); if (Slot(ram, x) < 0x80) Up(ram); break;
                    default: if (NesRandom.Next(ram) < 0x80) Up(ram); else Down(ram); break;
                }
                cpu.Condition(x) = (byte)((cpu.Condition(x) & 0xF0) | cpu.Scratch[0x1C]);
            }
            cpu.BankSelect = 6;                                                      // C335 bank restore (07:EED3)
        }

        // BF7C
        private static void LineUp(Span<byte> ram, ClassicPrgRom rom, int x, int role)
        {
            var cpu = ClassicImage.From(ram);
            int slot = Slot(ram, x);
            if (slot >= 0x80) return;
            cpu.Scratch[0x1D] = (byte)slot;
            int y = ((slot >> 1) + slot + cpu.Team(0).Formation) & 0xFF;
            if ((role & 0xF0) == ClassicCpuSpace.Read(ram, rom, 0xBF98 + y, 0)) Up(ram);   // may run past $BFFF into the fixed bank
            else Down(ram);
        }

        // BFAA
        private static void NotInLineUpDown(Span<byte> ram, int x)
        {
            if (Slot(ram, x) >= 0x80) Down(ram);
        }

        // BFBA
        private static void TrailingUp(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.Team(0).Score != cpu.Team(1).Score && cpu.Team(0).Score < cpu.Team(1).Score) Up(ram);
        }

        // BFC6
        private static void TrailingDown(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.Team(0).Score != cpu.Team(1).Score && cpu.Team(0).Score < cpu.Team(1).Score) Down(ram);
        }

        // BFD2
        private static void LeadingUp(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            if (cpu.Team(0).Score > cpu.Team(1).Score) Up(ram);
        }

        /// <summary>BFE6: the team-0 slot (0, 2, …, $0A) whose player number is X, or $FE.</summary>
        private static int Slot(Span<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            int y = 0x0A;
            while (true)
            {
                if (x == cpu.Roster(y)) return y;
                y -= 2;
                if (y < 0) return y & 0xFF;
            }
        }

        // BF63
        private static void Up(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            int a = cpu.Scratch[0x1C] + 1;
            cpu.Scratch[0x1C] = (byte)(a >= 0x10 ? 0x0F : a);
        }

        // BF71
        private static void Down(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            int a = (cpu.Scratch[0x1C] - 1) & 0xFF;
            cpu.Scratch[0x1C] = (byte)(a < 0x80 ? a : 0);
        }

        private static byte Bank00(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(0, (ushort)address));
    }
}
