namespace Kunio.Game.Core.Tests;

public static partial class PlayerMovementCases
{
    private static readonly bool R8296_09 = Case(0x8296, 0x09, i => (byte)(i % 3)); // 06:A5A7 ball-action script has subtypes 0..2
}
