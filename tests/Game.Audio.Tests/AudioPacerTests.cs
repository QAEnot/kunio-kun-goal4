using Kunio.Game.Audio;

namespace Kunio.Game.Audio.Tests;

public sealed class AudioPacerTests
{
    private const int Rate = 48000;
    private const double NesRate = 1_789_773.0 / 29_780.5;
    private const int Capacity = 8192;
    private const int Target = 2400;          // 50 ms

    [Fact]
    public void NominalFrameIsRateOverFrameRate()
    {
        var pacer = new AudioPacer(Rate, NesRate, Target);
        long total = 0;
        for (int i = 0; i < 6000; i++) total += pacer.NextFrame(Target);
        Assert.Equal(Rate / NesRate * 6000, total, 1.0);
        Assert.Equal(0, pacer.Adjust);
    }

    [Fact]
    public void AdjustIsBoundedAndHasTheRightSign()
    {
        var low = new AudioPacer(Rate, NesRate, Target);
        var high = new AudioPacer(Rate, NesRate, Target);
        for (int i = 0; i < 1000; i++) { low.NextFrame(0); high.NextFrame(Capacity); }
        Assert.Equal(AudioPacer.MaxAdjust, low.Adjust, 6);
        Assert.Equal(-AudioPacer.MaxAdjust, high.Adjust, 6);
    }

    /// <summary>
    /// Ten simulated minutes: the device consumes 10 ms chunks by its own clock (<paramref name="deviceOffset"/> off
    /// the system clock); the host runs frames of <paramref name="hostMs"/> ± 2 ms and pushes every console frame the
    /// NES clock finds due. After the first second the buffer never runs dry and never overflows.
    /// </summary>
    [Theory]
    [InlineData(16.667, 0.002)]
    [InlineData(16.667, -0.002)]
    [InlineData(6.944, 0.001)]     // 144 Hz monitor
    [InlineData(50.0, 0.002)]      // a slow host: three frames per host frame
    public void KeepsTheBufferFilledWithoutDropsOrUnderruns(double hostMs, double deviceOffset)
    {
        var pacer = new AudioPacer(Rate, NesRate, Target);
        var random = new System.Random(7);
        const int Chunk = 480;
        double chunkPeriod = Chunk / (Rate * (1 + deviceOffset));
        double nextChunk = chunkPeriod, nextHost = 0, nesTime = 0;
        long buffered = Target, underruns = 0, overflows = 0, min = long.MaxValue, max = 0;
        for (double t = 0; t < 600; )
        {
            if (nextHost <= nextChunk)
            {
                t = nextHost;
                while (nesTime + 1 / NesRate <= t)
                {
                    nesTime += 1 / NesRate;
                    int n = pacer.NextFrame((int)buffered);
                    if (buffered + n > Capacity) { if (t > 1) overflows++; continue; }
                    buffered += n;
                }
                nextHost = t + (hostMs + (random.NextDouble() * 4 - 2)) / 1000;
            }
            else
            {
                t = nextChunk;
                if (buffered < Chunk) { if (t > 1) underruns++; buffered = 0; }
                else buffered -= Chunk;
                if (t > 1) { min = System.Math.Min(min, buffered); max = System.Math.Max(max, buffered); }
                nextChunk += chunkPeriod;
            }
        }
        Assert.Equal(0, underruns);
        Assert.Equal(0, overflows);
        Assert.InRange(min, 1, Target);
        Assert.InRange(max, Target, Capacity - 800);
        Assert.InRange(pacer.SmoothedFill, Target * 0.7, Target * 1.3);
    }
}
