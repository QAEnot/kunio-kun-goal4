using Kunio.Game.Audio;

namespace Kunio.Game.Audio.Tests;

public sealed class ApuRestTests
{
    private const int Rate = 48000;

    // NESdev "APU Triangle": f = fCPU / (32 * (t + 1)).
    [Theory]
    [InlineData(0x07E)] // ~440.4 Hz
    [InlineData(0x0D5)] // ~261.4 Hz
    [InlineData(0x2F9)] // ~73.4 Hz
    public void TriangleFrequency(int period)
    {
        var apu = new ApuSynth(Rate) { OutputFilters = false };
        apu.Write(0x4015, 0x04);
        apu.Write(0x4008, 0xFF); // control (halt), linear reload 127
        apu.Write(0x400A, (byte)period);
        apu.Write(0x400B, (byte)(0x08 | (period >> 8)));
        apu.StepCpu(7457); // the linear counter is loaded on the first quarter frame

        var s = new float[Rate];
        apu.Render(s);
        double expected = 1_789_773.0 / (32.0 * (period + 1));
        Assert.InRange(RisingEdges(s), expected - 1, expected + 1);
    }

    // NESdev "APU Triangle": the sequencer only advances while both the linear and the length counter are non-zero.
    [Fact]
    public void TriangleLinearCounterStops()
    {
        var apu = new ApuSynth(Rate);
        apu.Write(0x4015, 0x04);
        apu.Write(0x4008, 0x02); // no control, linear reload 2
        apu.Write(0x400A, 0x40);
        apu.Write(0x400B, 0x08);
        apu.ClockQuarter();      // reload flag -> linear 2, flag cleared (control clear)
        Assert.Equal(2, apu.Triangle.Linear);
        apu.ClockQuarter();
        apu.ClockQuarter();
        Assert.Equal(0, apu.Triangle.Linear);
        int step = apu.Triangle.Step;
        apu.StepCpu(10_000);
        Assert.Equal(step, apu.Triangle.Step);
    }

    // NESdev "APU Noise" NTSC period table (CPU cycles).
    [Theory]
    [InlineData(0x0, 4)]
    [InlineData(0x5, 96)]
    [InlineData(0x8, 202)]
    [InlineData(0x9, 254)]
    [InlineData(0xC, 762)]
    [InlineData(0xF, 4068)]
    public void NoisePeriodTable(int index, int period)
    {
        var apu = new ApuSynth(Rate);
        apu.Write(0x400E, (byte)index);
        Assert.Equal(period, apu.Noise.Period);

        // The shift register advances once per period: after period * 3 cycles it has shifted 3 times.
        int shifts = 0, last = apu.Noise.Shift;
        for (int c = 0; c < period * 3; c++)
        {
            apu.StepCpu(1);
            if (apu.Noise.Shift != last) { shifts++; last = apu.Noise.Shift; }
        }
        Assert.Equal(3, shifts);
    }

    // NESdev "APU Noise": long mode (feedback bit 1) has period 32767, short mode (bit 6) 93 or 31.
    [Theory]
    [InlineData(false, 32767)]
    [InlineData(true, 93)]
    public void NoiseLfsrPeriod(bool shortMode, int expected)
    {
        var apu = new ApuSynth(Rate);
        apu.Write(0x400E, (byte)(shortMode ? 0x80 : 0x00));
        int start = apu.Noise.Shift;
        for (int i = 1; i <= 40000; i++)
        {
            apu.StepCpu(4);
            if (apu.Noise.Shift == start)
            {
                Assert.Equal(expected, i);
                return;
            }
        }
        Assert.Fail("LFSR did not repeat");
    }

    // NESdev "APU DMC" NTSC rate table (CPU cycles): $0 -> 428 (4181.71 Hz), $F -> 54 (33143.9 Hz).
    [Theory]
    [InlineData(0x0, 428)]
    [InlineData(0x4, 286)]
    [InlineData(0x9, 160)]
    [InlineData(0xD, 84)]
    [InlineData(0xF, 54)]
    public void DmcRateTable(int index, int rate)
    {
        var apu = new ApuSynth(Rate);
        apu.Write(0x4010, (byte)index);
        Assert.Equal(rate, apu.Dmc.Rate);
    }

    // NESdev "APU DMC": address = $C000 + A * 64, length = L * 16 + 1; bytes are read in order; without the loop
    // flag playback stops after the last byte, with it the sample restarts from the start address.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DmcFetchesSample(bool loop)
    {
        var reads = new List<int>();
        var apu = new ApuSynth(Rate, a => { reads.Add(a); return 0xFF; }) { OutputFilters = false };
        apu.Write(0x4010, (byte)((loop ? 0x40 : 0x00) | 0x0F)); // rate 54
        apu.Write(0x4011, 0x00);
        apu.Write(0x4012, 0x05);  // $C140
        apu.Write(0x4013, 0x01);  // 17 bytes
        apu.Write(0x4015, 0x10);

        apu.StepCpu(54 * 8 * 40);   // 40 bytes' worth of output

        var first = Enumerable.Range(0xC140, 17).ToList();
        Assert.Equal(first, reads.Take(17).ToList());
        if (loop)
        {
            Assert.True(reads.Count > 17);
            Assert.Equal(first.Take(reads.Count - 17), reads.Skip(17).Take(17).ToList());
            Assert.True(apu.Dmc.Active);
        }
        else
        {
            Assert.Equal(17, reads.Count);
            Assert.False(apu.Dmc.Active);
        }
        // All bits set: the level rises by 2 per bit and stops at 126 (it only rises while <= 125).
        Assert.Equal(126, apu.Dmc.Level);
    }

    // NESdev "APU DMC": the fetch address wraps from $FFFF to $8000.
    [Fact]
    public void DmcAddressWraps()
    {
        var reads = new List<int>();
        var apu = new ApuSynth(Rate, a => { reads.Add(a); return 0; });
        apu.Write(0x4010, 0x0F);
        apu.Write(0x4012, 0xFF);  // $FFC0
        apu.Write(0x4013, 0x04);  // 65 bytes
        apu.Write(0x4015, 0x10);
        apu.StepCpu(54 * 8 * 70);
        Assert.Equal(65, reads.Count);
        Assert.Equal(0xFFFF, reads[63]);
        Assert.Equal(0x8000, reads[64]);
    }

    // NESdev "APU": clearing $4015 bit 4 stops the sample (bytes remaining := 0).
    [Fact]
    public void DmcDisableStops()
    {
        var reads = 0;
        var apu = new ApuSynth(Rate, a => { reads++; return 0; });
        apu.Write(0x4010, 0x4F);
        apu.Write(0x4013, 0x10);
        apu.Write(0x4015, 0x10);
        apu.StepCpu(54 * 8 * 4);
        apu.Write(0x4015, 0x00);
        int at = reads;
        apu.StepCpu(54 * 8 * 20);
        Assert.False(apu.Dmc.Active);
        Assert.InRange(reads, at, at + 1); // at most the byte already being fetched
    }

    // NESdev "APU Mixer": both tables are 0 at index 0; maximum pulse_table[30] + tnd_table[202].
    [Fact]
    public void MixerSilenceAndMaximum()
    {
        Assert.Equal(0f, ApuMixer.Mix(0, 0, 0, 0, 0));
        double max = 95.52 / (8128.0 / 30 + 100) + 163.67 / (24329.0 / 202 + 100);
        Assert.Equal(max, ApuMixer.Mix(15, 15, 15, 15, 127), 5);
        Assert.Equal(max, ApuMixer.Max, 5);
        Assert.Equal(163.67 / (24329.0 / 45 + 100), ApuMixer.Mix(0, 0, 15, 0, 0), 5);
    }

    // Filters: silence stays 0; a constant (DC) level is removed by the high-passes.
    [Fact]
    public void FiltersRemoveDc()
    {
        var silent = new ApuSynth(Rate);
        silent.Write(0x4015, 0x00);
        silent.Write(0x4008, 0x00);
        var mixer = new ApuMixer(Rate);
        for (int i = 0; i < Rate; i++)
            Assert.Equal(0f, mixer.Filter(0f));

        float last = 0;
        for (int i = 0; i < Rate / 2; i++)
            last = mixer.Filter(0.5f);
        Assert.InRange(last, -1e-4f, 1e-4f);

        // With the filters on, the power-up triangle offset decays to ~0 as well.
        var s = new float[Rate];
        silent.Render(s);
        Assert.InRange(s[^1], -1e-4f, 1e-4f);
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
