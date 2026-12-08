using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>
    /// E6.b: the humans of a match outside the four-pad line-up (research/notes/TWELVE_PLAYERS.md §3.1). The RAM has the records of
    /// four pads only (`$04/$08+pad`, the `$056C..$0584` columns, the T358 press counter); the records of all twelve humans live here,
    /// outside the 2 KiB RAM, like <see cref="T358Passes"/>, and go into the match's snapshot as <see cref="Size"/> bytes
    /// (<see cref="Save"/>). Human numbers are 1-12: odd numbers play for team 0 (even objects), even numbers for team 1 (odd objects).
    /// Input is not routed through it yet (E6.c); <see cref="MatchStarter"/> does not fill it yet (E6.d).
    /// </summary>
    public sealed class HumanControl
    {
        public const int Humans = 12;

        /// <summary>Bytes of <see cref="Record"/>: hold (`$04+pad`), press (`$08+pad`), the 7 gesture bytes in the order
        /// `$056C, $0570, $0574, $0578, $057C, $0580, $0584` (+pad), the T358 press counter (`$7BB0` low nibble).</summary>
        public const int RecordSize = 10;

        /// <summary>Bytes of <see cref="Save"/>: per human (1-12) the driven object, then its record.</summary>
        public const int Size = Humans * (1 + RecordSize);

        /// <summary>No object: the human drives nothing (the AI plays its position).</summary>
        public const byte None = 0xFF;

        /// <summary>The last object a human can drive ($0B; $0C is the ball).</summary>
        public const byte LastObject = 0x0B;

        private const int Counter = RecordSize - 1;
        private readonly byte[] _objects = new byte[Humans];
        private readonly byte[] _records = new byte[Humans * RecordSize];

        public HumanControl() => Clear();

        /// <summary>The object <paramref name="human"/> (1-12) drives, <see cref="None"/> for none.</summary>
        public byte Object(int human) => _objects[Index(human)];

        /// <summary>
        /// Gives <paramref name="human"/> (1-12) the object <paramref name="obj"/> (<see cref="None"/>: none). The object must be on the
        /// human's team (object &amp; 1 = (human - 1) &amp; 1) and not driven by another human.
        /// </summary>
        public void SetObject(int human, byte obj)
        {
            int index = Index(human);
            if (obj != None)
            {
                if (obj > LastObject) throw new ArgumentOutOfRangeException(nameof(obj), "Objects 0-$0B or $FF.");
                if ((obj & 1) != (index & 1)) throw new ArgumentException("The object is on the other team.", nameof(obj));
                for (int i = 0; i < Humans; i++)
                    if (i != index && _objects[i] == obj) throw new InvalidOperationException($"Human {i + 1} drives object {obj}.");
            }

            _objects[index] = obj;
        }

        /// <summary>The human (1-12) that drives <paramref name="obj"/>, 0 for none.</summary>
        public int HumanOf(int obj)
        {
            for (int i = 0; i < Humans; i++)
                if (_objects[i] == obj) return i + 1;
            return 0;
        }

        /// <summary>The pad record of <paramref name="human"/> (1-12), <see cref="RecordSize"/> bytes, writable.</summary>
        public Span<byte> Record(int human) => _records.AsSpan(Index(human) * RecordSize, RecordSize);

        /// <summary>Anything differs from a new <see cref="HumanControl"/> (no objects, empty records).</summary>
        public bool Active
        {
            get
            {
                foreach (byte o in _objects)
                    if (o != None) return true;
                foreach (byte b in _records)
                    if (b != 0) return true;
                return false;
            }
        }

        public void Save(Span<byte> bytes)
        {
            if (bytes.Length < Size) throw new ArgumentException($"{Size} bytes.", nameof(bytes));
            for (int i = 0; i < Humans; i++)
            {
                bytes[i * (1 + RecordSize)] = _objects[i];
                _records.AsSpan(i * RecordSize, RecordSize).CopyTo(bytes.Slice(i * (1 + RecordSize) + 1));
            }
        }

        /// <summary>Reads <see cref="Save"/>'s bytes; throws <see cref="ArgumentException"/> for bytes it cannot produce (an object
        /// above $0B other than $FF, on the other team or driven twice; a press counter above $0F) and then changes nothing.</summary>
        public void Load(ReadOnlySpan<byte> bytes)
        {
            if (bytes.Length < Size) throw new ArgumentException($"{Size} bytes.", nameof(bytes));
            int seen = 0;
            for (int i = 0; i < Humans; i++)
            {
                byte obj = bytes[i * (1 + RecordSize)];
                if (bytes[i * (1 + RecordSize) + 1 + Counter] > 0x0F) throw new ArgumentException("Unknown press counter.", nameof(bytes));
                if (obj == None) continue;
                if (obj > LastObject || (obj & 1) != (i & 1) || (seen & 1 << obj) != 0)
                    throw new ArgumentException("Unknown human object.", nameof(bytes));
                seen |= 1 << obj;
            }

            for (int i = 0; i < Humans; i++)
            {
                _objects[i] = bytes[i * (1 + RecordSize)];
                bytes.Slice(i * (1 + RecordSize) + 1, RecordSize).CopyTo(_records.AsSpan(i * RecordSize));
            }
        }

        /// <summary>No objects, empty records.</summary>
        public void Clear()
        {
            Array.Fill(_objects, None);
            Array.Clear(_records, 0, _records.Length);
        }

        private static int Index(int human)
        {
            if (human < 1 || human > Humans) throw new ArgumentOutOfRangeException(nameof(human), "Human numbers are 1-12.");
            return human - 1;
        }
    }
}
