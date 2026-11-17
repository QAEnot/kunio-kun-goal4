namespace Kunio.Game.Core.Tests;

public static partial class PlayerMovementCases
{
    private static readonly bool R82B0_0A = Case(0x82B0, 0x0A, i => (byte)(i % 3)); // 06:A5A7 ball-action script has subtypes 0..2
}
