namespace Kunio.Game.Core
{
    /// <summary>Button edge calculation from 07:EDF7..EE00 (file 0x1EE07).</summary>
    public static class InputEdges
    {
        /// <summary>Returns only buttons which became held since the previous input sample.</summary>
        public static byte Pressed(byte previousHold, byte currentHold) =>
            (byte)((previousHold ^ currentHold) & currentHold);
    }
}
