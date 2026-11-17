namespace Kunio.Game.Core.Tests;

public static partial class PlayerMovementCases
{
    private static readonly bool R8310_0B = Case(0x8310, 0x0B, i => (byte)(i % 3)); // bounded animation subtypes
}
