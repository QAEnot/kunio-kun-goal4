using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class KickoffAssignmentTests
{
    // Distinct synthetic rows make an untouched slot visible even when the taker is zero.
    private static readonly ClassicPrgRom Rom = SeriesRom();
    private static ClassicPrgRom SeriesRom()
    {
        var prg = new byte[ClassicPrgRom.Size];
        new byte[] { 2, 3 }.CopyTo(prg, ClassicRomAddress.Source(0, 0xBDB9).PrgOffset);
        new byte[] { 4, 5, 8, 9 }.CopyTo(prg, ClassicRomAddress.Source(0, 0xBDC1).PrgOffset);
        return new ClassicPrgRom(prg);
    }

    [Theory]
    [InlineData(0xA0, 1, 7, 7, 10, 0xFF)] // Odd kick, missing second pad.
    [InlineData(0xA0, 2, 7, 7, 2, 3)]
    [InlineData(0x20, 2, 7, 7, 10, 7)]
    [InlineData(0x20, 3, 0x8B, 0x8B, 4, 11)] // An occupied third slot keeps the first assignment.
    [InlineData(0x20, 2, 0x16, 0x86, 6, 11)]
    [InlineData(0x20, 4, 0x8A, 0x80, 0, 5)] // Tied at ten, fourth slot already occupied.
    public void ClassicSeriesRoutesByCounterAndKeepsControlLowBits(
        byte mode, byte count, byte kick, byte next, byte first, byte second)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x57] = mode;
        ram[0x5D] = count;
        ram[0x5CC] = kick;
        ram[0x52C] = 0x80;
        for (int x = 0; x < 12; x++) ram[0x650 + x] = (byte)(x | ((x & 1) << 7));

        ClassicKickoffSetup.Run(ram, Rom);

        Assert.Equal(next, ram[0x5CC]);
        Assert.Equal(new byte[] { first, second, count >= 3 ? (byte)8 : (byte)0xFF,
            count >= 4 ? (byte)9 : (byte)0xFF }, ram[0x568..0x56C]);
        for (int x = 0; x < 12; x++) Assert.Equal(x + (x % 2 == 0 ? 128 : 0), ram[0x650 + x]);
        Assert.Equal(0x80, ram[0x1C]);
        Assert.Equal(8, ram[0x5BF]);
    }

    [Fact]
    public void DecidedSeriesReturnsBeforeChangingTheControllersOrTheClock()
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x57] = 0x20;
        ram[0x5D] = 2;
        ram[0x5CC] = 10;
        ram[0x52E] = 1;
        ram[0x650] = 0x81;
        ram[0x5BF] = 3;

        ClassicKickoffSetup.Run(ram, Rom);

        Assert.Equal(9, ram[0x59]);
        Assert.Equal(0, ram[0x57]);
        Assert.Equal(0, ram[0x5CC]);
        Assert.Equal(new byte[] { 4, 5, 0xFF, 0xFF }, ram[0x568..0x56C]);
        Assert.Equal(0x81, ram[0x650]);
        Assert.Equal(3, ram[0x5BF]);
    }

    [SkippableFact]
    public void RawCountsOutsideTheFourSlotsMatchTheOriginalSetup()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        // BB35 writes at least once. Extra writes reach gestures, then $0588 and eventually $05CC.
        foreach (byte count in new byte[] { 0, 5, 32, 33, 101 })
        {
            var ram = new byte[ClassicMatch.StateSize];
            ram[0x57] = count == 101 ? (byte)0x20 : (byte)0x40;
            ram[0x5D] = count;
            ram[0x5CC] = 7;
            ram.AsSpan(0x568, 33).Fill(0xA5);
            var expected = (byte[])ram.Clone();

            var result = runner.Call(0xC326, expected, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"$5D={count}: {runner.LastUnknownSources}");
            ClassicKickoffSetup.Run(ram, prg);
            ClassicActionMotionTests.AssertRam(expected, ram, $"07:C326, $5D={count}");
        }
    }
}
