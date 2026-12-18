using System;
using System.Collections.Generic;

namespace Kunio.Game.Net.Messages
{
    /// <summary>0x19 S→C, reliable and ordered, only for peers advertising reports v1.</summary>
    public sealed class ReportChunk : Message
    {
        public const int MaxData = 4096, MaxTotal = 128 * 1024;
        private readonly byte[] _data;
        public override MessageType Type => MessageType.ReportChunk;
        public int Offset { get; }
        public int Total { get; }
        public ReadOnlySpan<byte> Data => _data;

        public ReportChunk(int offset, int total, ReadOnlySpan<byte> data)
        {
            Wire.Range(total, 1, MaxTotal, nameof(total));
            Wire.Range(offset, 0, total - 1, nameof(offset));
            Wire.Range(data.Length, 1, Math.Min(MaxData, total - offset), nameof(data));
            Offset = offset;
            Total = total;
            _data = data.ToArray();
        }

        public static IEnumerable<ReportChunk> Split(byte[] payload)
        {
            if (payload.Length > MaxTotal) yield break;
            for (int i = 0; i < payload.Length; i += MaxData)
                yield return new ReportChunk(i, payload.Length, payload.AsSpan(i, Math.Min(MaxData, payload.Length - i)));
        }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U32((uint)Offset);
            w.U32((uint)Total);
            w.U16((ushort)_data.Length);
            w.Bytes(_data);
        }

        internal static ReportChunk ReadBody(ref SpanReader r)
        {
            uint offset = r.U32(), total = r.U32();
            int count = r.U16();
            if (total > MaxTotal || offset >= total || count == 0 || count > MaxData || offset + count > total)
                throw new FormatException("Invalid match report chunk.");
            return new ReportChunk((int)offset, (int)total, r.Bytes(count));
        }
    }

    public sealed class ReportReceiver
    {
        private byte[]? _buffer;
        private int _next;

        public byte[]? Receive(ReportChunk part)
        {
            if (part.Offset == 0)
            {
                _next = 0;
                _buffer = new byte[part.Total];
            }
            if (_buffer == null || _buffer.Length != part.Total || _next != part.Offset)
            {
                _buffer = null;
                return null;
            }
            part.Data.CopyTo(_buffer.AsSpan(_next));
            _next += part.Data.Length;
            if (_next < _buffer.Length) return null;
            byte[] result = _buffer;
            _buffer = null;
            return result;
        }
    }
}
