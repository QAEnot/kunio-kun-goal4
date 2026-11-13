using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Replay of a <see cref="ClassicMatch"/>: the start state, four pad bytes per step and a
    /// state hash after every <see cref="CheckpointInterval"/> steps (and after the last one).
    /// The ROM is not included; <see cref="RomSha256"/> names the image it was made with.
    /// Binary layout (little-endian): "KNRP", u16 version = 1, 32-byte ROM SHA-256,
    /// u32 step count, u32 checkpoint interval, 2048-byte start state, steps × 4 pad bytes,
    /// then one (u32 step, u64 hash) pair per checkpoint, preceded by its u32 count.
    /// </summary>
    public sealed class ClassicReplay
    {
        public const ushort Version = 1;
        private static readonly byte[] Magic = { (byte)'K', (byte)'N', (byte)'R', (byte)'P' };

        public ClassicReplay(byte[] romSha256, byte[] start, int checkpointInterval = 20)
        {
            if (romSha256 is null || romSha256.Length != 32) throw new ArgumentException("A 32-byte SHA-256 is required.", nameof(romSha256));
            if (start is null || start.Length != ClassicMatch.StateSize) throw new ArgumentException("Invalid start state.", nameof(start));
            if (checkpointInterval < 1) throw new ArgumentOutOfRangeException(nameof(checkpointInterval));
            RomSha256 = (byte[])romSha256.Clone();
            Start = (byte[])start.Clone();
            CheckpointInterval = checkpointInterval;
        }

        public byte[] RomSha256 { get; }
        public byte[] Start { get; }
        public int CheckpointInterval { get; }
        public List<byte[]> Pads { get; } = new List<byte[]>();
        public SortedDictionary<int, ulong> Checkpoints { get; } = new SortedDictionary<int, ulong>();

        /// <summary>Plays the start state forward with <paramref name="pads"/> and records checkpoints.</summary>
        public static ClassicReplay Record(ClassicPrgRom rom, byte[] romSha256, byte[] start, IEnumerable<byte[]> pads, int checkpointInterval = 20)
        {
            var replay = new ClassicReplay(romSha256, start, checkpointInterval);
            var match = new ClassicMatch(rom, start);
            foreach (byte[] p in pads)
            {
                match.Step(p);
                replay.Pads.Add((byte[])p.Clone());
                if (match.Steps % checkpointInterval == 0) replay.Checkpoints[(int)match.Steps] = match.Hash();
            }
            replay.Checkpoints[replay.Pads.Count] = match.Hash();
            return replay;
        }

        /// <summary>
        /// Replays all steps. Returns the first step whose hash differs from the recorded
        /// checkpoint, or -1 when every checkpoint matches.
        /// </summary>
        public int Verify(ClassicPrgRom rom, out ulong finalHash)
        {
            var match = new ClassicMatch(rom, Start);
            int mismatch = -1;
            if (Checkpoints.TryGetValue(0, out ulong h0) && h0 != match.Hash()) mismatch = 0;
            foreach (byte[] p in Pads)
            {
                match.Step(p);
                int step = (int)match.Steps;
                if (mismatch < 0 && Checkpoints.TryGetValue(step, out ulong h) && h != match.Hash()) mismatch = step;
            }
            finalHash = match.Hash();
            return mismatch;
        }

        public byte[] Serialize()
        {
            int size = 4 + 2 + 32 + 4 + 4 + ClassicMatch.StateSize + Pads.Count * 4 + 4 + Checkpoints.Count * 12;
            var data = new byte[size];
            var span = data.AsSpan();
            Magic.CopyTo(span);
            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(4), Version);
            RomSha256.CopyTo(span.Slice(6));
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(38), Pads.Count);
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(42), CheckpointInterval);
            Start.CopyTo(span.Slice(46));
            int o = 46 + ClassicMatch.StateSize;
            foreach (byte[] p in Pads) { p.CopyTo(span.Slice(o)); o += 4; }
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(o), Checkpoints.Count); o += 4;
            foreach (KeyValuePair<int, ulong> c in Checkpoints)
            {
                BinaryPrimitives.WriteInt32LittleEndian(span.Slice(o), c.Key);
                BinaryPrimitives.WriteUInt64LittleEndian(span.Slice(o + 4), c.Value);
                o += 12;
            }
            return data;
        }

        public static ClassicReplay Deserialize(ReadOnlySpan<byte> data)
        {
            if (data.Length < 46 + ClassicMatch.StateSize + 4 || !data.Slice(0, 4).SequenceEqual(Magic))
                throw new FormatException("Not a Kunio replay.");
            if (BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(4)) != Version) throw new FormatException("Unsupported replay version.");
            int steps = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(38));
            int interval = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(42));
            int o = 46 + ClassicMatch.StateSize;
            if (steps < 0 || interval < 1 || (long)o + steps * 4L + 4 > data.Length) throw new FormatException("Truncated replay.");
            var replay = new ClassicReplay(data.Slice(6, 32).ToArray(), data.Slice(46, ClassicMatch.StateSize).ToArray(), interval);
            for (int i = 0; i < steps; i++, o += 4) replay.Pads.Add(data.Slice(o, 4).ToArray());
            int count = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(o)); o += 4;
            if (count < 0 || o + count * 12L != data.Length) throw new FormatException("Invalid checkpoint table.");
            for (int i = 0; i < count; i++, o += 12)
                replay.Checkpoints[BinaryPrimitives.ReadInt32LittleEndian(data.Slice(o))] = BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(o + 4));
            return replay;
        }
    }
}
