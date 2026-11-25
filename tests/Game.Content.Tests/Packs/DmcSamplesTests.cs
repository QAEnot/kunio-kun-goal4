using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Content.Tests.Packs;

/// <summary>E8.e: the DMC samples the sound driver plays.</summary>
public sealed class DmcSamplesTests(ITestOutputHelper output)
{
    // Every sound id $01..$50 runs 3600 frames on the ported driver without leaving its modelled paths, and the
    // $4012/$4013 pairs written are exactly two samples in the fixed bank.
    [SkippableFact]
    public void DriverPlaysTwoSamples()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        ClassicRomImage image = ClassicRomImage.Load(LocalAssets.RomPath);
        var failed = new List<int>();
        var found = ClassicDmcSamples.Find(image.Prg, failed);
        foreach (var (sample, sounds) in found.Values)
            output.WriteLine($"{sample}: sounds {string.Join(" ", sounds.Select(s => s.ToString("X2")))}");
        Assert.Empty(failed);
        Assert.Equal(new[] { (0xFE40, 129), (0xFEC0, 257) }, found.Values.Select(v => (v.Sample.CpuAddress, v.Sample.Length)).ToArray());
        Assert.Equal(new[] { (0x1FE40, 385) }, ClassicDmcSamples.PrgRanges(found.Values.Select(v => v.Sample)).ToArray());
    }

    // The pointer table 00:89FD: ids $01..$50 point into bank 00 after the table; the first stream ($8AAC) bounds it,
    // and entry $51 ($044F) is not a bank-00 pointer.
    [SkippableFact]
    public void PointerTableHasFiftySounds()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        ClassicRomImage image = ClassicRomImage.Load(LocalAssets.RomPath);
        int Pointer(int id) => image.Prg.ReadWord(ClassicRomAddress.Source(0, (ushort)(0x89FD + (id - 1) * 2)));
        var pointers = Enumerable.Range(1, ClassicDmcSamples.SoundCount).Select(Pointer).ToList();
        Assert.All(pointers, p => Assert.InRange(p, 0x8AAC, 0xBFFF));
        Assert.Equal(0x8AAC, pointers.Min());
        Assert.True(0x89FD + 2 * (ClassicDmcSamples.SoundCount + 1) <= 0x8AAC);
        Assert.Equal(0x044F, Pointer(ClassicDmcSamples.SoundCount + 1));
    }

    [Fact]
    public void RangesMergeAndRejectWrap()
    {
        var a = new ClassicDmcSamples.Sample(0xF9, 0x08);                       // $FE40, 129 bytes
        var b = new ClassicDmcSamples.Sample(0xFB, 0x10);                       // $FEC0, 257 bytes: overlaps a by one byte
        Assert.Equal(new[] { (0x1FE40, 385) }, ClassicDmcSamples.PrgRanges(new[] { b, a }).ToArray());
        Assert.Equal(new[] { (0x1C000, 17), (0x1FE40, 129) },
            ClassicDmcSamples.PrgRanges(new[] { a, new ClassicDmcSamples.Sample(0x00, 0x01) }).ToArray());
        Assert.Throws<NotSupportedException>(() => ClassicDmcSamples.PrgRanges(new[] { new ClassicDmcSamples.Sample(0xFF, 0x04) }));
    }
}
