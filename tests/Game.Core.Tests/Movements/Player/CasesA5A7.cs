namespace Kunio.Game.Core.Tests;

public static partial class PlayerMovementCases
{
    private static readonly bool RA5A7_01 = Case(0xA5A7, 0x01);
    private static readonly bool RA5A7_09 = Case(0xA5A7, 0x09, i => (byte)(i % 3)); // 06:A5A7 ball-action script has subtypes 0..2
    private static readonly bool RA5A7_0A = Case(0xA5A7, 0x0A, i => (byte)(i % 3)); // 06:A5A7 ball-action script has subtypes 0..2
}
