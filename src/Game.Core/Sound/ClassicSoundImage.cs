using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// E14.h.5: the sound data of another build of the bank-00 driver, as the CPU sees it at $6000-$BFFF, with the address of its sound
    /// table (the original's 00:89FD). The T358 hack keeps the original's driver and data in PRG banks $10/$11 (with its state moved to
    /// $6000), moves the table to $BDAF, adds tunes $51-$55 there and $56 (the original's $0E) in the $6000 RAM copy of bank $3D
    /// (tasks/E14-new-ui/h-lineup-screen/5-music/NOTES.md). The driver (<see cref="ClassicSoundDriver"/>) reads $6000-$BFFF from the image and
    /// $C000-$FFFF from the ROM. A setting of the match (<see cref="ClassicStepState.Sound"/>), not part of the state.
    /// </summary>
    public sealed class ClassicSoundImage
    {
        public const int Start = 0x6000, Size = 0x6000;

        private readonly byte[] _bytes;

        public ClassicSoundImage(ReadOnlySpan<byte> bytes, ushort table)
        {
            if (bytes.Length != Size) throw new ArgumentException($"A sound image is {Size} bytes ($6000-$BFFF).", nameof(bytes));
            if (table < Start || table > Start + Size - 0x100) throw new ArgumentOutOfRangeException(nameof(table));
            _bytes = bytes.ToArray();
            Table = table;
        }

        /// <summary>The address of the sound table: two bytes (low, high) a sound 1-$7F.</summary>
        public ushort Table { get; }

        /// <summary>The byte at <paramref name="address"/> ($6000-$BFFF).</summary>
        public byte this[int address] => _bytes[address - Start];
    }
}
