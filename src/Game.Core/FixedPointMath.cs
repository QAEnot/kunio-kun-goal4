namespace Kunio.Game.Core
{
    /// <summary>Integer arithmetic recovered from 06:9BAD..9BCD (file 0x19BBD).</summary>
    public static class FixedPointMath
    {
        /// <summary>Adds signed 8.8 velocity to a raw 16.8 position, wrapping at 24 bits.</summary>
        public static int AddVelocity(int position, short velocity) =>
            unchecked(position + velocity) & 0xFFFFFF;
    }
}
