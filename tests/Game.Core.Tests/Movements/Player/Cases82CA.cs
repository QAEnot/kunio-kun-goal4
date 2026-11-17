namespace Kunio.Game.Core.Tests;

public static partial class PlayerMovementCases
{
    private static readonly bool R82CA_0C = Case(0x82CA, 0x0C, i => (byte)(i % 3)); // bounded animation subtypes
}
