namespace Kunio.Game.Core.Tests;

public static partial class PlayerMovementCases
{
    private static readonly bool R8A96_3E = Case(0x8A96, 0x3E, i => (byte)(i / 2 % 2)); // two subtypes (06:A287: 0, 1 or keep)
    private static readonly bool R8A96_3F = Case(0x8A96, 0x3F, i => (byte)(i / 2 % 2)); // two subtypes (06:A287: 0, 1 or keep)
}
