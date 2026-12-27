using System;
using System.Diagnostics;

namespace Kunio.Client.Debug;

/// <summary>One writer per phase. Fixed storage for long smoke runs, no allocations per sample.
/// Percentiles are upper bounds in 10 microsecond buckets. The last bucket denotes overflow.</summary>
internal sealed class PhaseTiming
{
    private const int BucketUs = 10;
    private readonly int[] _buckets = new int[4097];
    private long _start, _bytesBefore;
    internal int Count { get; private set; }
    internal long TotalUs { get; private set; }
    internal long MaxUs { get; private set; }
    internal long AllocatedBytes { get; private set; }

    internal void Start()
    {
        _bytesBefore = GC.GetAllocatedBytesForCurrentThread();
        _start = Stopwatch.GetTimestamp();
    }

    internal void Stop()
    {
        long ticks = Stopwatch.GetTimestamp() - _start;
        Record(ticks * 1_000_000 / Stopwatch.Frequency, GC.GetAllocatedBytesForCurrentThread() - _bytesBefore);
    }

    internal void Record(long elapsedUs, long bytes)
    {
        Count++;
        TotalUs += elapsedUs;
        MaxUs = Math.Max(MaxUs, elapsedUs);
        AllocatedBytes += bytes;
        _buckets[Math.Min((elapsedUs + BucketUs - 1) / BucketUs, _buckets.Length - 1)]++;
    }

    internal string Percentile(int percent)
    {
        if (Count == 0) return "n/a";
        long rank = (Count * (long)percent + 99) / 100;
        for (int i = 0; i < _buckets.Length - 1; i++)
            if ((rank -= _buckets[i]) <= 0) return (i * BucketUs).ToString();
        return $">{(_buckets.Length - 2) * BucketUs}";
    }

    internal string Summary(string phase) => FormattableString.Invariant(
        $"KUNIO SMOKE PHASE {phase} count={Count} meanUs={TotalUs / (double)Math.Max(Count, 1):F1} p95Us={Percentile(95)} p99Us={Percentile(99)} maxUs={MaxUs} allocatedBytes={AllocatedBytes}");
}
