namespace Kunio.Game.Core.Tests;

public static partial class PlayerMovementCases
{
    private static readonly bool R825F_07 = Case(0x825F, 0x07, i => (byte)(i % 3)); // script 06:A848 lists subtypes 0..2 (9927 clears, A1F7 variant 2 adds at most 2)
}
