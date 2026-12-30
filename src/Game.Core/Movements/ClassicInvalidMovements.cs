using System;

namespace Kunio.Game.Core
{
    public static partial class ClassicPlayerMovementTable
    {
        // 06:803F has 93 handler words ($00..$5C); "entries" $5D..$5F are the code bytes after the table
        // (60 BD 59 04 30 06 = RTS / LDA $0459,X / BMI): BD60, 0459, 0630.
        private static readonly bool RBD60 = Add(0xBD60, ClassicInvalidMovements.Player, m => m == 0x5D);
        private static readonly bool R0459 = Add(0x0459, ClassicInvalidMovements.Player, m => m == 0x5E);
        private static readonly bool R0630 = Add(0x0630, ClassicInvalidMovements.Player, m => m == 0x5F);
    }

    public static partial class ClassicBallMovementTable
    {
        // 06:8CAF has 25 handler words ($00..$18); "entry" $19 is the RTS / LDA that follows (60 BD).
        private static readonly bool RBD60 = Add(0xBD60, ClassicInvalidMovements.Ball, m => m == 0x19);
    }

    /// <summary>
    /// Movement numbers past the end of the handler tables. No evidence that the game produces them:
    /// the next-movement table 06:8BD5 only yields $00..$54 (and the $80..$83 codes), and no
    /// <c>LDA/LDX/LDY #imm</c> followed by a store to $0459,X / $0465 loads them (ROM-wide byte search).
    /// Running them is reported explicitly instead of as "not ported".
    /// </summary>
    internal static class ClassicInvalidMovements
    {
        internal static void Player(Span<byte> ram, int x, ClassicPrgRom rom) =>
            throw new NotSupportedException($"Player movement ${ClassicImage.From(ram).Slot(x).Movement & 0x7F:X2} is an invalid table entry (past the end of 06:803F).");

        internal static void Ball(Span<byte> ram, int x, ClassicPrgRom rom) =>
            throw new NotSupportedException($"Ball movement ${ClassicImage.From(ram).Slot(x).Movement & 0x7F:X2} is an invalid table entry (past the end of 06:8CAF).");
    }
}
