namespace Kunio.Game.Core.Tests;

public static partial class PlayerMovementCases
{
    private static readonly bool R838D_16 = Case(0x838D, 0x16, i => (byte)(i % 2)); // two subtypes (06:838D sets Y high & 1)
}
