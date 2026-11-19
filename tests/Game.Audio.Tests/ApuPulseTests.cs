using Kunio.Game.Audio;

namespace Kunio.Game.Audio.Tests;

public sealed class ApuPulseTests
{
    private const int Rate = 48000;

    // NESdev "APU Length Counter": index -> length, e.g. $00 -> 10, $01 -> 254, $03 -> 2, $1F -> 30.
    [Theory]
    [InlineData(0x00, 10)]
    [InlineData(0x01, 254)]
    [InlineData(0x03, 2)]
    [InlineData(0x08, 160)]
    [InlineData(0x0C, 14)]
    [InlineData(0x18, 192)]
    [InlineData(0x1F, 30)]
    public void LengthLoadUsesTable(int index, int expected)
    {
        var apu = NewApu();
        apu.Write(0x4015, 0x03);
        apu.Write(0x4003, (byte)(index << 3));
        apu.Write(0x4007, (byte)(index << 3));
        Assert.Equal(expected, apu.Pulse1.Length);
        Assert.Equal(expected, apu.Pulse2.Length);
    }

    // NESdev "APU Length Counter": writing the length register while the channel is disabled does not load it.
    [Fact]
    public void LengthNotLoadedWhenDisabled()
    {
        var apu = NewApu();
        apu.Write(0x4003, 0x08);
        Assert.Equal(0, apu.Pulse1.Length);
    }

    // NESdev "APU Pulse": f = fCPU / (16 * (t + 1)).
    [Theory]
    [InlineData(0x0FD)] // ~440.4 Hz
    [InlineData(0x1AB)] // ~261.6 Hz
    [InlineData(0x07F)] // ~873.9 Hz
    [InlineData(0x400)] // ~109.2 Hz
    public void PulseFrequency(int period)
    {
        foreach (int channel in new[] { 0, 1 })
        {
            var apu = NewApu();
            int b = 0x4000 + 4 * channel;
            apu.Write(0x4015, 0x03);
            apu.Write(b + 0, 0xBF);  // duty 50 %, halt, constant volume 15
            apu.Write(b + 1, 0x08);  // sweep off, negate (target stays in range)
            apu.Write(b + 2, (byte)period);
            apu.Write(b + 3, (byte)(0x08 | (period >> 8)));

            var samples = new float[Rate];
            apu.Render(samples);
            double expected = 1_789_773.0 / (16.0 * (period + 1));
            Assert.InRange(RisingEdges(samples), expected - 1, expected + 1);
        }
    }

    // NESdev "APU Sweep": the channel is muted when the current period is < 8 ...
    [Fact]
    public void SweepMutesShortPeriod()
    {
        var apu = ConstantTone(period: 7, sweep: 0x08);
        Assert.True(apu.Pulse1.SweepMuted);
        Assert.True(Silent(apu));
    }

    // ... or when the target period is > $7FF, even with the sweep disabled.
    [Fact]
    public void SweepMutesTargetOverflow()
    {
        var apu = ConstantTone(period: 0x600, sweep: 0x01); // disabled, shift 1: target $900
        Assert.Equal(0x900, apu.Pulse1.TargetPeriod);
        Assert.True(apu.Pulse1.SweepMuted);
        Assert.True(Silent(apu));
    }

    // NESdev "APU Sweep": pulse 1 negates with ones' complement (period - change - 1), pulse 2 with two's.
    [Fact]
    public void SweepNegateDiffersBetweenChannels()
    {
        var apu = NewApu();
        apu.Write(0x4001, 0x89); // enabled, period 0, negate, shift 1
        apu.Write(0x4005, 0x89);
        apu.Write(0x4002, 0x00); apu.Write(0x4003, 0x01); // $100
        apu.Write(0x4006, 0x00); apu.Write(0x4007, 0x01);
        Assert.Equal(0x100 - 0x80 - 1, apu.Pulse1.TargetPeriod);
        Assert.Equal(0x100 - 0x80, apu.Pulse2.TargetPeriod);

        apu.ClockHalf(); // divider 0, reload set: period := target, divider := 0
        Assert.Equal(0x7F, apu.Pulse1.Period);
        Assert.Equal(0x80, apu.Pulse2.Period);
    }

    // NESdev "APU Envelope": start flag -> decay 15; with V = 0 the divider expires on every quarter frame,
    // so the decay level reaches 0 after 15 more clocks and stays there without the loop flag.
    [Fact]
    public void EnvelopeDecaysToZero()
    {
        var apu = NewApu();
        apu.Write(0x4015, 0x01);
        apu.Write(0x4000, 0x80); // duty 50 %, no loop, envelope, V = 0
        apu.Write(0x4003, 0x08);

        apu.ClockQuarter();
        Assert.Equal(15, apu.Pulse1.Envelope.Output);
        for (int i = 0; i < 14; i++) apu.ClockQuarter();
        Assert.Equal(1, apu.Pulse1.Envelope.Output);
        apu.ClockQuarter();
        Assert.Equal(0, apu.Pulse1.Envelope.Output);
        apu.ClockQuarter();
        Assert.Equal(0, apu.Pulse1.Envelope.Output);
    }

    // NESdev "APU Envelope": with the loop flag the decay level wraps from 0 back to 15.
    [Fact]
    public void EnvelopeLoops()
    {
        var apu = NewApu();
        apu.Write(0x4000, 0xA0); // loop, V = 0
        apu.Write(0x4003, 0x08);
        for (int i = 0; i < 16; i++) apu.ClockQuarter();
        Assert.Equal(0, apu.Pulse1.Envelope.Output);
        apu.ClockQuarter();
        Assert.Equal(15, apu.Pulse1.Envelope.Output);
    }

    // NESdev "APU Frame Counter" (NTSC): 4-step sequence is 29830 CPU cycles with 4 quarter and 2 half clocks;
    // 5-step is 37282 with 4 and 2; writing $4017 with bit 7 set clocks both immediately.
    [Fact]
    public void FrameCounterSequences()
    {
        var four = NewApu();
        four.Write(0x4017, 0x40);
        four.StepCpu(29830);
        Assert.Equal((4, 2), (four.QuarterClocks, four.HalfClocks));
        four.StepCpu(29830);
        Assert.Equal((8, 4), (four.QuarterClocks, four.HalfClocks));

        var five = NewApu();
        five.Write(0x4017, 0xC0);
        Assert.Equal((1, 1), (five.QuarterClocks, five.HalfClocks));
        five.StepCpu(37282);
        Assert.Equal((5, 3), (five.QuarterClocks, five.HalfClocks));
        five.StepCpu(29830); // inside the second sequence: steps 1-3 only
        Assert.Equal((8, 4), (five.QuarterClocks, five.HalfClocks));
    }

    // NESdev "APU Length Counter": half-frame clocks decrement unless halted; 0 silences the channel.
    [Fact]
    public void LengthCounterExpires()
    {
        var apu = NewApu();
        apu.Write(0x4015, 0x01);
        apu.Write(0x4000, 0x9F); // no halt, constant 15
        apu.Write(0x4001, 0x08);
        apu.Write(0x4002, 0xFD);
        apu.Write(0x4003, 0x18); // index 3 -> length 2
        apu.ClockHalf();
        Assert.Equal(1, apu.Pulse1.Length);
        apu.ClockHalf();
        Assert.Equal(0, apu.Pulse1.Length);
        Assert.True(Silent(apu));
    }

    // NESdev "APU" status register: clearing an enable bit sets the length counter to 0 (silence).
    [Fact]
    public void StatusZeroSilences()
    {
        var apu = ConstantTone(period: 0xFD, sweep: 0x08);
        Assert.False(Silent(apu));
        apu.Write(0x4015, 0x00);
        Assert.Equal(0, apu.Pulse1.Length);
        Assert.True(Silent(apu));
    }

    // NESdev "APU Mixer" lookup table: pulse_table[30] = 95.52 / (8128 / 30 + 100) ~ 0.2575 above the TND level.
    [Fact]
    public void MixerPeak()
    {
        var apu = NewApu();
        apu.Write(0x4015, 0x03);
        foreach (int b in new[] { 0x4000, 0x4004 })
        {
            apu.Write(b + 0, 0xFF); // duty 75 %, constant 15
            apu.Write(b + 1, 0x08);
            apu.Write(b + 2, 0xFD);
            apu.Write(b + 3, 0x08);
        }
        var s = new float[Rate / 10];
        apu.Render(s);
        Assert.Equal(95.52 / (8128.0 / 30 + 100), s.Max() - s.Min(), 3);
    }

    // Raw levels: no output filters. The triangle holds step 0 (level 15) at power-up, a constant offset.
    internal static ApuSynth NewApu() => new ApuSynth(Rate) { OutputFilters = false };

    private static ApuSynth ConstantTone(int period, byte sweep)
    {
        var apu = NewApu();
        apu.Write(0x4015, 0x01);
        apu.Write(0x4000, 0xBF);
        apu.Write(0x4001, sweep);
        apu.Write(0x4002, (byte)period);
        apu.Write(0x4003, (byte)(0x08 | (period >> 8)));
        return apu;
    }

    private static bool Silent(ApuSynth apu)
    {
        var s = new float[Rate / 10];
        apu.Render(s);
        return s.All(v => v == s[0]);
    }

    private static int RisingEdges(float[] samples)
    {
        float threshold = (samples.Max() + samples.Min()) / 2;
        int edges = 0;
        for (int i = 1; i < samples.Length; i++)
            if (samples[i - 1] < threshold && samples[i] >= threshold)
                edges++;
        return edges;
    }
}
