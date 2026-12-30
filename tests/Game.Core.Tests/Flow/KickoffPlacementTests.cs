using Kunio.Game.Core.Flow;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class KickoffPlacementTests
{
    private static ClassicPrgRom Formations(ushort left, ushort right)
    {
        var prg = new byte[ClassicPrgRom.Size];
        int table = ClassicRomAddress.Source(0, 0xBDE8).PrgOffset;
        prg[table] = (byte)left;
        prg[table + 1] = (byte)(left >> 8);
        prg[table + 2] = (byte)right;
        prg[table + 3] = (byte)(right >> 8);
        return new ClassicPrgRom(prg);
    }

    [Fact]
    public void MissingTableBytesLeaveOnlyTheEarlierKickoffStores()
    {
        var prg = new byte[ClassicPrgRom.Size];
        prg[ClassicRomAddress.Source(0, 0xBDC9).PrgOffset] = 0x37;
        prg[ClassicRomAddress.Source(0, 0xBDFC).PrgOffset] = 0xD5;
        foreach (ushort address in new ushort[] { 0xBDC9, 0xBDD6, 0xBDFD })
        {
            int hole = ClassicRomAddress.Source(0, address).PrgOffset;
            var rom = ClassicPrgRom.FromRanges([
                (ClassicPrgRom.RangePrg, 0, prg[..hole]),
                (ClassicPrgRom.RangePrg, hole + 1, prg[(hole + 1)..])
            ]);
            var ram = new byte[ClassicMatch.StateSize];
            ram[0x61] = 0x12;
            ram[0x5D] = 2;
            ram[0x55B] = ClassicKickoffSetup.PenaltyRestart;
            var state = new ClassicStepState { Rules = MatchRules.ForNetplay(new MatchConfig(1, 1)) };
            using var scope = ClassicStepState.Enter(state);

            var missing = Assert.Throws<ClassicDataMissingException>(() => ClassicKickoffSetup.Run(ram, rom));
            Assert.Equal(hole, missing.Offset);
            Assert.Equal(0xFF, ram[0x4B0]);
            Assert.Equal(0xFF, ram[0x479]);
            Assert.Equal(address == 0xBDC9 ? 0x12 : 0x37, ram[0x61]);
            if (address == 0xBDFD) Assert.Equal(0xD5, ram[0x34D]);
        }
    }

    [Fact]
    public void FormationReadsSeeEarlierCoordinateWritesInTheSameRow()
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x5D] = 2;
        new byte[] { 3, 0xA0, 0x91, 0x7B }.CopyTo(ram, 0x313);
        new byte[] { 0x8B, 0xFF, 0x33, 0x44 }.CopyTo(ram, 0x34B);

        ClassicKickoffSetup.Run(ram, Formations(0x313, 0x34B));

        // X[0] low replaces the offset's high byte before the subtract with borrow.
        Assert.Equal(0xFD, ram[0x314]);
        Assert.Equal(0x04, ram[0x327]);
        // Y[0] sees X[1] before the next player moves. Y[1] then reads Y[0] and itself.
        Assert.Equal(0x91, ram[0x34D]);
        Assert.Equal(0x8B, ram[0x315]);
        Assert.Equal(0x01, ram[0x328]);
        Assert.Equal(0x91, ram[0x34E]);
        Assert.Equal(0x91, ram[0x361]);
    }

    [Fact]
    public void KeeperPairAndBallUseTheLastRowsAndResetThroughTheBallSlot()
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x5D] = 2;
        new byte[] { 0x81, 1, 0x35, 0x16, 2, 2, 0x66, 0x55 }.CopyTo(ram, 0x700 + 5 * 4);
        int[] cleared = { 0x301, 0x33A, 0x373, 0x386, 0x399, 0x3E8, 0x3F6, 0x404, 0x412, 0x420, 0x42E, 0x43C, 0x44A, 0x486 };
        foreach (int column in cleared) ram.AsSpan(column, 13).Fill(0xA5);
        ram[0x3E8 + 13] = ram[0x496 + 12] = ram[0x4BD + 11] = 0xA5;
        ram[0x4D6] = 7;

        ClassicKickoffSetup.Run(ram, Formations(0x700, 0x700));

        Assert.Equal(new byte[] { 0x7F, 0x81, 0xFE }, ram[0x31E..0x321]);
        Assert.Equal(new byte[] { 0, 3, 0xFF }, ram[0x331..0x334]);
        Assert.Equal(new byte[] { 0x35, 0x35, 0x66 }, ram[0x357..0x35A]);
        Assert.Equal(new byte[] { 0x16, 0x16, 0x55 }, ram[0x36A..0x36D]);
        Assert.Equal(new byte[] { 0, 0x80, 0 }, ram[0x4AD..0x4B0]);
        foreach (int column in cleared) Assert.Equal(new byte[13], ram[column..(column + 13)]);
        Assert.Equal(0xFF, ram[0x479 + 12]);
        Assert.Equal(0xFF, ram[0x4B0 + 12]);
        Assert.Equal(0xA5, ram[0x3E8 + 13]);
        Assert.Equal(0xA5, ram[0x496 + 12]);
        Assert.Equal(0xA5, ram[0x4BD + 11]);
        Assert.Equal(7, ram[0x4D6]);
    }
}
