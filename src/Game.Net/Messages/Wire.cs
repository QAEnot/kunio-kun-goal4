using System;
using System.Buffers.Binary;
using System.Text;

namespace Kunio.Game.Net.Messages
{
    /// <summary>Little-endian writer over a caller's buffer; a full buffer throws <see cref="ArgumentException"/>.</summary>
    internal ref struct SpanWriter
    {
        private readonly Span<byte> _buffer;

        public SpanWriter(Span<byte> buffer)
        {
            _buffer = buffer;
            Position = 0;
        }

        public int Position { get; private set; }

        private Span<byte> Take(int count)
        {
            if (_buffer.Length - Position < count) throw new ArgumentException("The buffer is too small.", "buffer");
            Span<byte> part = _buffer.Slice(Position, count);
            Position += count;
            return part;
        }

        public void U8(byte value) => Take(1)[0] = value;
        public void U16(ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(Take(2), value);
        public void U32(uint value) => BinaryPrimitives.WriteUInt32LittleEndian(Take(4), value);
        public void I32(int value) => BinaryPrimitives.WriteInt32LittleEndian(Take(4), value);
        public void U64(ulong value) => BinaryPrimitives.WriteUInt64LittleEndian(Take(8), value);
        public void Bytes(ReadOnlySpan<byte> value) => value.CopyTo(Take(value.Length));

        /// <summary>U8 length, then the UTF-8 bytes (the message checked the length on construction).</summary>
        public void String(string value)
        {
            int length = Wire.Utf8.GetByteCount(value);
            U8((byte)length);
            Wire.Utf8.GetBytes(value, Take(length));
        }
    }

    /// <summary>Little-endian reader; anything short throws <see cref="FormatException"/>.</summary>
    internal ref struct SpanReader
    {
        private readonly ReadOnlySpan<byte> _data;
        private int _position;

        public SpanReader(ReadOnlySpan<byte> data)
        {
            _data = data;
            _position = 0;
        }

        private ReadOnlySpan<byte> Take(int count)
        {
            if (_data.Length - _position < count) throw new FormatException("The message is truncated.");
            ReadOnlySpan<byte> part = _data.Slice(_position, count);
            _position += count;
            return part;
        }

        public byte U8() => Take(1)[0];
        public ushort U16() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));
        public uint U32() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
        public int I32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));
        public ulong U64() => BinaryPrimitives.ReadUInt64LittleEndian(Take(8));
        public ReadOnlySpan<byte> Bytes(int count) => Take(count);

        /// <summary>The bytes not read yet (nothing is consumed).</summary>
        public ReadOnlySpan<byte> Rest => _data.Slice(_position);

        public string String()
        {
            int length = U8();
            if (length > Wire.MaxStringBytes) throw new FormatException($"A string is at most {Wire.MaxStringBytes} bytes.");
            return Wire.Utf8.GetString(Take(length));                   // invalid UTF-8 throws (strict decoder)
        }

        /// <summary>Every message has an exact length: trailing bytes are malformed.</summary>
        public void End()
        {
            if (_position != _data.Length) throw new FormatException("Trailing bytes after the message.");
        }
    }

    internal static class Wire
    {
        /// <summary>"S" of NETPLAY.md §3: U8 length + UTF-8, at most 32 bytes.</summary>
        public const int MaxStringBytes = 32;

        /// <summary>Strict: invalid bytes throw instead of becoming U+FFFD, so a string always round-trips.</summary>
        public static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        public static string CheckString(string? value, string name)
        {
            if (value is null) throw new ArgumentNullException(name);
            if (Utf8.GetByteCount(value) > MaxStringBytes) throw new ArgumentException($"At most {MaxStringBytes} UTF-8 bytes.", name);
            return value;
        }

        public static byte[] CheckBytes(ReadOnlySpan<byte> value, int length, string name)
        {
            if (value.Length != length) throw new ArgumentException($"Exactly {length} bytes.", name);
            return value.ToArray();
        }

        public static void Range(int value, int min, int max, string name)
        {
            if (value < min || value > max) throw new ArgumentOutOfRangeException(name, value, $"{min}..{max}");
        }
    }
}
