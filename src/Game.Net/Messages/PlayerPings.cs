using System;

namespace Kunio.Game.Net.Messages
{
    /// <summary>0x24 S→C. A complete, disposable snapshot indexed by player id minus one.
    /// Both here and in the client Ping's echo field zero means unknown, one means 0 ms.</summary>
    public sealed class PlayerPings : Message
    {
        internal const int MaxRttMs = 10_000;
        internal const int IntervalMs = 1000, ExpiryMs = 3 * IntervalMs;
        private readonly ushort[] _samples;

        public PlayerPings(uint timeMs, ReadOnlySpan<ushort> samples)
        {
            Wire.Range(samples.Length, 0, Welcome.MaxPlayerId, nameof(samples));
            foreach (ushort encoded in samples) Wire.Range(encoded, 0, MaxRttMs + 1, nameof(samples));
            TimeMs = timeMs;
            _samples = samples.ToArray();
        }

        public override MessageType Type => MessageType.PlayerPings;
        public uint TimeMs { get; }
        public int Milliseconds(int id) => id > 0 && id <= _samples.Length ? _samples[id - 1] - 1 : -1;

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U32(TimeMs);
            w.U8((byte)_samples.Length);
            foreach (ushort value in _samples) w.U16(value);
        }

        internal static PlayerPings ReadBody(ref SpanReader r)
        {
            uint time = r.U32();
            int count = r.U8();
            Wire.Range(count, 0, Welcome.MaxPlayerId, nameof(count));
            Span<ushort> samples = stackalloc ushort[count];
            for (int i = 0; i < count; i++) samples[i] = r.U16();
            return new PlayerPings(time, samples);
        }
    }
}
