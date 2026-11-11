namespace Kunio.Game.Core
{
    /// <summary>Pure state transition from 07:EE35..EE59, file 0x1EE45.</summary>
    public static class NesRandom
    {
        /// <summary>
        /// State packs RAM $45 in the low byte and $46 in the high byte.
        /// The routine rotates the low byte first; its result in A is the new low byte.
        /// No seed repair is applied: zero remains zero, as in the original routine.
        /// Call scheduling and reset seeding belong to the caller.
        /// </summary>
        public static ushort Advance(ushort state)
        {
            int low = state & 0xFF;
            int high = state >> 8;
            int feedback = ((low ^ high) >> 1) & 1;
            return (ushort)((low >> 1) | (feedback << 7) |
                (((high >> 1) | ((low & 1) << 7)) << 8));
        }
    }
}
