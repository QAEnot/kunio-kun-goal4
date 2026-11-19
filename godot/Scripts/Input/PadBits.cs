namespace Kunio.Client.Input;

/// <summary>NES pad byte bits in read order A, B, Select, Start, Up, Down, Left, Right = bit 7..0 (Core ClassicPadPoll).</summary>
public static class PadBits
{
    public const byte A = 0x80, B = 0x40, Select = 0x20, Start = 0x10, Up = 0x08, Down = 0x04, Left = 0x02, Right = 0x01;

    /// <summary>All eight bits with their settings names, bit 7 first.</summary>
    public static readonly (string Name, byte Bit)[] All =
    {
        ("a", A), ("b", B), ("select", Select), ("start", Start), ("up", Up), ("down", Down), ("left", Left), ("right", Right),
    };
}
