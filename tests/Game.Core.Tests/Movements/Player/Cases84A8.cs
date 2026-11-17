namespace Kunio.Game.Core.Tests;

public static partial class PlayerMovementCases
{
    private static readonly bool R84A8_28 = Case(0x84A8, 0x28, i => (byte)(i / 2 % 2)); // two subtypes (06:A287: 0, 1 or keep)
    private static readonly bool R84A8_29 = Case(0x84A8, 0x29, i => (byte)(i / 2 % 2)); // two subtypes (06:A287: 0, 1 or keep)
}
