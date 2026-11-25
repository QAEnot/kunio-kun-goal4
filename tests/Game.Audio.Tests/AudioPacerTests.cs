using Kunio.Game.Audio;

namespace Kunio.Game.Audio.Tests;

public sealed class AudioPacerTests
{
    private const int Rate = 48000;
    private const double NesRate = 1_789_773.0 / 29_780.5;
    private const int Capacity = 8192;
    private const int Target = 1920;          // 40 ms (ApuPlayer.TargetSamples)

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
        Assert.Equal(-AudioPacer.MaxAdjust - AudioPacer.FastDrain, high.Adjust, 6);
    }

    /// <summary>A start-up burst leaves 120 ms (3 × the target) in the buffer and the device takes one nominal frame
    /// per frame: after 2 s the buffer is under 1.25 × the target and it never falls under half of it (E4.11; with the
    /// ±1 % range alone the excess took 10-15 s to go).</summary>
    [Fact]
    public void DrainsAStartupExcessQuickly()
    {
        var pacer = new AudioPacer(Rate, NesRate, Target);
        double buffered = 3 * Target, min = buffered;
        for (int frame = 0; frame < 600; frame++)
        {
            buffered += pacer.NextFrame((int)buffered) - Rate / NesRate;
            min = System.Math.Min(min, buffered);
            if (frame == 120) Assert.InRange(buffered, 0, Target * 1.25);
        }
        Assert.InRange(min, Target * 0.5, Target);
        Assert.InRange(buffered, Target * 0.8, Target * 1.2);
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
    [InlineData(33.3, 0.002)]      // a slow host (30 fps): two frames per host frame. At 20 fps (three frames per 50 ms) a 40 ms target underruns about once in 10 min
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
