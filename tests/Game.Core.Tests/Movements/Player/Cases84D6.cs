namespace Kunio.Game.Core.Tests;

public static partial class PlayerMovementCases
{
    private static readonly bool R84D6_26 = Case(0x84D6, 0x26, i => (byte)(i % 3)); // bounded animation subtypes
}
