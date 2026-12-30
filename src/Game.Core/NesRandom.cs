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

        /// <summary>
        /// The complete 07:EE35 call on RAM: scratch $0C receives bit 1 of $45,
        /// $45/$46 advance, and the new $45 is returned (the original's A).
        /// X/Y are preserved by the original, so callers need no register model.
        /// </summary>
        public static byte Next(System.Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            if (ram.Length != 0x800) throw new System.ArgumentException("Classic RAM must contain 2048 bytes.", nameof(ram));
            cpu.Scratch[0x0C] = (byte)(cpu.RandomLow & 2);
            ushort next = Advance((ushort)(cpu.RandomLow | cpu.RandomHigh << 8));
            cpu.RandomLow = (byte)next; cpu.RandomHigh = (byte)(next >> 8);
            return cpu.RandomLow;
        }
    }
}
