using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class ScoreScreenInputStateTests
{
    private static readonly ClassicPrgRom EmptyRom = new(new byte[ClassicPrgRom.Size]);

    [Theory]
    [InlineData(0x80, 0xFF)]
    [InlineData(0x7F, 0x7F)]
    public void CpuOrQueuedActionStopsBeforeGestureUpdate(byte control, byte action)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x56B] = 0x80;
        ram[0x650 + 0x80] = control;
        ram[0x479 + 0x80] = action;
        ram[0x07] = 0xC0;
        var expected = (byte[])ram.Clone();
        expected[0x43] = 3;

        ClassicScoreScreenInput.Route(ram, 3, EmptyRom);

        Assert.Equal(expected, ram);
    }

    [Fact]
    public void FallbackWritesTheRawActionAfterTheGestureClearsItsAliasedTimer()
    {
        var prg = new byte[ClassicPrgRom.Size];
        prg[ClassicRomAddress.Source(7, 0xFBAA).PrgOffset] = 1;
        prg[ClassicRomAddress.Source(4, 0xB9E5 + 9).PrgOffset] = 0x31;
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x568] = 0xFF;
        ram[0x479 + 0xFF] = 0x80; // Also P1's pending A/B timer at $0578.
        ram[0x04] = 9;
        ram[0x08] = ram[0x580] = 1;
        ram[0x56C] = ram[0x570] = 0x80;

        ClassicScoreScreenInput.Route(ram, 0, new ClassicPrgRom(prg));

        Assert.Equal(new byte[] { 0, 9, 1, 0, 0, 1 }, ram[0x1C..0x22]);
        Assert.Equal(7, ram[0x578]);
        Assert.Equal(0x31, ram[0x4B0 + 0xFF]);
    }

    [Fact]
    public void StateClassReadsTheFreshEdgeWhenTheColumnsOverlap()
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x568] = 0xEA; // $0486 + $EA is P1's $0570 action edge.
        ram[0x479 + 0xEA] = 0xFF;
        ram[0x04] = 0xC1;
        ram[0x4B0 + 0xEA] = 0xFF;

        ClassicScoreScreenInput.Route(ram, 0, EmptyRom);

        Assert.Equal(new byte[] { 1, 0xC1, 0, 0xE0, 0xE0, 0 }, ram[0x1C..0x22]);
        Assert.Equal(0xFF, ram[0x479 + 0xEA]); // Class 1 uses the press, which is zero.
        Assert.Equal(0, ram[0x4B0 + 0xEA]);
    }

    [SkippableFact]
    public void AllOffsetsBeyondTheBallMatchTheOriginalScoreRouter()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xB8E1);
        for (byte pad = 0; pad < 4; pad++)
        for (int owner = 13; owner <= 0xFF; owner++)
        {
            var ram = new byte[ClassicMatch.StateSize];
            random.NextBytes(ram);
            ram[0x568 + pad] = (byte)owner;
            ram[0x650 + owner] &= 0x7F;
            ram[0x479 + owner] |= 0x80;
            var expected = (byte[])ram.Clone();

            string context = $"04:B8AB pad {pad}, owner ${owner:X2}";
            var result = runner.Call(0xB8AB, expected, new CpuRegisters(0, pad, 0), 0, 8, 9);
            Assert.False(result.UnknownRead, $"{context}: {runner.LastUnknownSources}");
            ClassicScoreScreenInput.Route(ram, pad, rom);

            ClassicActionMotionTests.AssertRam(expected, ram, context);
        }
    }
}
