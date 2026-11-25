using System;
using System.Collections.Generic;
using Kunio.Game.Core;

namespace Kunio.Game.Content.Packs
{
    /// <summary>
    /// The DMC samples the sound driver can play (E8.e). The APU fetches them itself, so the read inventory of Core
    /// (E8.a) does not contain them. The driver takes a sample from stream command $1E (00:8600: $0741 = $4012 address
    /// byte, $0753 = $4013 length byte) and writes it in 00:865F; a sample is <c>L * 16 + 1</c> bytes at CPU
    /// <c>$C000 + A * 64</c>. There is no sample table in the ROM, so the set is found by running the ported driver:
    /// every sound id $01..$7F is requested on a cleared driver and updated for <see cref="FramesPerSound"/> frames, and
    /// each $4012/$4013 pair written is collected. The pointer table 00:89FD (read by 00:8006 for ids $01..$7F) has
    /// <see cref="SoundCount"/> entries: ids $01..$50 point into bank 00 ($8AAC..$AB4F); from id $51 ($8A9D) the bytes are
    /// <c>4F 04 AB 8A 05 AB 8A ...</c>, not stream pointers (id $51 would point to RAM $044F), up to the first stream at $8AAC.
    /// </summary>
    public static class ClassicDmcSamples
    {
        public const int FramesPerSound = 3600;
        public const int SoundCount = 0x50;

        /// <summary>A sample: <c>$4012</c> and <c>$4013</c> values, CPU address and length in bytes.</summary>
        public readonly struct Sample : IEquatable<Sample>
        {
            public Sample(byte address, byte length) { AddressByte = address; LengthByte = length; }
            public byte AddressByte { get; }
            public byte LengthByte { get; }
            public int CpuAddress => 0xC000 + AddressByte * 64;
            public int Length => LengthByte * 16 + 1;
            public bool Equals(Sample other) => AddressByte == other.AddressByte && LengthByte == other.LengthByte;
            public override bool Equals(object? obj) => obj is Sample s && Equals(s);
            public override int GetHashCode() => AddressByte << 8 | LengthByte;
            public override string ToString() => $"$4012={AddressByte:X2} $4013={LengthByte:X2} (${CpuAddress:X4}, {Length} bytes)";
        }

        /// <summary>Runs every sound and returns the samples, sorted by address, with the sound ids that use them.
        /// Ids whose stream leaves the modelled driver paths are added to <paramref name="failedSounds"/>.</summary>
        public static SortedDictionary<int, (Sample Sample, List<int> Sounds)> Find(ClassicPrgRom rom, List<int>? failedSounds = null)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            var found = new SortedDictionary<int, (Sample, List<int>)>();
            var ram = new byte[0x800]; // CPU RAM (ClassicRam.Size);
            for (int sound = 1; sound <= SoundCount; sound++)
            {
                Array.Clear(ram, 0, ram.Length);
                int address = -1, length = -1;
                var apu = new ClassicApu();
                apu.Write = (a, v) =>
                {
                    if (a == 0x4012) address = v;
                    else if (a == 0x4013) length = v;
                    else if (a == 0x4015 && (v & 0x10) != 0 && address >= 0 && length >= 0)
                    {
                        var s = new Sample((byte)address, (byte)length);
                        int key = s.GetHashCode();
                        if (!found.TryGetValue(key, out var entry)) found[key] = entry = (s, new List<int>());
                        if (!entry.Item2.Contains(sound)) entry.Item2.Add(sound);
                    }
                };
                try
                {
                    ClassicSoundDriver.Request(ram, rom, 0, apu);
                    ClassicSoundDriver.Request(ram, rom, (byte)sound, apu);
                    for (int f = 0; f < FramesPerSound; f++) ClassicSoundDriver.Update(ram, rom, apu);
                }
                catch (NotSupportedException)
                {
                    failedSounds?.Add(sound);                                   // samples found up to that point are kept
                }
            }
            return found;
        }

        /// <summary>The PRG ranges (offsets in the 128 KiB PRG) of the samples: the fixed bank $C000-$FFFF is PRG
        /// 0x1C000-0x1FFFF. A sample running past $FFFF would wrap to $8000 (switchable): rejected.</summary>
        public static List<(int Start, int Length)> PrgRanges(IEnumerable<Sample> samples)
        {
            var ranges = new List<(int Start, int Length)>();
            foreach (Sample s in samples)
            {
                if (s.CpuAddress + s.Length > 0x10000)
                    throw new NotSupportedException($"DMC sample {s} wraps past $FFFF.");
                ranges.Add((0x1C000 + s.CpuAddress - 0xC000, s.Length));
            }
            ranges.Sort((a, b) => a.Start.CompareTo(b.Start));
            var merged = new List<(int Start, int Length)>();
            foreach ((int start, int length) in ranges)
            {
                if (merged.Count > 0 && start <= merged[merged.Count - 1].Start + merged[merged.Count - 1].Length)
                {
                    (int ms, int ml) = merged[merged.Count - 1];
                    merged[merged.Count - 1] = (ms, Math.Max(ms + ml, start + length) - ms);
                }
                else merged.Add((start, length));
            }
            return merged;
        }
    }
}
