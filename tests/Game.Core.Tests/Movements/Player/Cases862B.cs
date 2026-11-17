namespace Kunio.Game.Core.Tests;

public static partial class PlayerMovementCases
{
    private static readonly bool R862B_27 = Case(0x862B, 0x27, i => (byte)(i / 2 % 2)); // A1F7 variant 1: subtype 0, 1 or keep (06:A287); 9927 clears it
}
