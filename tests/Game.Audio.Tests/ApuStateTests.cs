using System.Runtime.InteropServices;
using Kunio.Game.Audio;

namespace Kunio.Game.Audio.Tests;

public sealed class ApuStateTests
{
    private const int Rate = 48000;

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ReusedCheckpointContinuesAllChannelsExactly(bool filters, bool fiveStep)
    {
        static byte Read(int address) => (byte)(address ^ (address >> 5));
        var live = new ApuSynth(Rate, Read) { OutputFilters = filters };
        var checkpoint = new ApuSynth(Rate, Read);
        var restored = new ApuSynth(Rate, Read);
        live.Write(0x4017, fiveStep ? (byte)0x80 : (byte)0);
        live.Write(0x4015, 0x0F);
        // Both pulse sweeps, a held triangle, short noise and a looping DMC fetch.
        byte[] registers = [0xA3, 0xAB, 0x61, 0x18, 0x64, 0x94, 0xD4, 0x19,
            0xBC, 0, 0x3A, 0x18, 0x22, 0, 0x85, 0x18, 0x4C, 0x42, 0xFF, 0x05];
        for (int i = 0; i < registers.Length; i++) live.Write(0x4000 + i, registers[i]);
        live.Write(0x4015, 0x1F);
        live.Render(new float[713]);
        foreach (int length in new[] { 1, 793, 803, 4097 })
        {
            checkpoint.CopyStateFrom(live);
            var expected = new float[length];
            live.Render(expected);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                restored.CopyStateFrom(checkpoint);
                Assert.Equal(filters, restored.OutputFilters);
                var actual = new float[length];
                restored.Render(actual);
                Assert.True(MemoryMarshal.AsBytes(expected.AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(actual.AsSpan())));
                Assert.Equal(live.QuarterClocks, restored.QuarterClocks);
                Assert.Equal(live.HalfClocks, restored.HalfClocks);
                restored.Write(0x4015, 0);
                restored.Write(0x4000, 0);
                restored.Write(0x4017, 0);
                restored.StepCpu(29781);
            }
        }
    }

    [Fact]
    public void CopyPreservesDestinationMemoryReader()
    {
        int reads = 0;
        var source = new ApuSynth(Rate);
        source.Write(0x4010, 0x4F);
        source.Write(0x4013, 1);
        source.Write(0x4015, 0x10);
        var destination = new ApuSynth(Rate, _ => { reads++; return 0; });
        destination.CopyStateFrom(source);
        destination.StepCpu(2000);
        Assert.True(reads > 0);
    }

    [Fact]
    public void RejectsMissingOrIncompatibleSource()
    {
        var synth = new ApuSynth(Rate);
        Assert.Throws<ArgumentNullException>(() => synth.CopyStateFrom(null!));
        Assert.Throws<ArgumentException>(() => synth.CopyStateFrom(new ApuSynth(44100)));
    }

    [Fact]
    public void SavingAFrameReusesStorage()
    {
        var synth = new ApuSynth(Rate);
        var checkpoint = new ApuSynth(Rate);
        checkpoint.CopyStateFrom(synth);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) checkpoint.CopyStateFrom(synth);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
