using System;
using Kunio.Game.Core.Flow;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class ClassicPadWindowTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void TransferTouchesOnlyOneColumnAndLeavesTheCounterOutsideRam(int slot)
    {
        byte[] ram = Image();
        var expected = (byte[])ram.Clone();
        var window = new ClassicPadWindow(ram);
        byte[] input = { 0xA1, 0x20, 1, 3, 5, 7, 9, 11, 13, 15 };
        int[] columns = { 4, 8, 0x56C, 0x570, 0x574, 0x578, 0x57C, 0x580, 0x584 };
        for (int i = 0; i < columns.Length; ++i) expected[columns[i] + slot] = input[i];

        window.Load(slot, input);
        Assert.Equal(expected, ram);
        byte[] output = new byte[HumanControl.RecordSize];
        output[9] = 0x0C;
        ClassicPadWindow.CopyGestures(ram, slot, output);
        Assert.Equal(new byte[] { 0, 0, 1, 3, 5, 7, 9, 11, 13, 0x0C }, output);

        ram[0x570 + slot] = 0x82;
        window.Store(slot, output);
        Assert.Equal(new byte[] { 0xA1, 0x20, 1, 0x82, 5, 7, 9, 11, 13, 0x0C }, output);
    }

    [Fact]
    public void ShootoutFlagsFollowAssignmentsAndKeepAllOtherBits()
    {
        byte[] ram = Image();
        var expected = (byte[])ram.Clone();
        var window = new ClassicPadWindow(ram);
        byte[] assignments = { 0xFF, 3, 10, 0xFE };
        assignments.CopyTo(expected, 0x568);
        assignments.AsSpan().CopyTo(window.Assignments);
        for (int x = 0; x < 12; x++)
            expected[0x650 + x] = (byte)((expected[0x650 + x] & 127) | (x is 3 or 10 ? 0 : 128));
        window.ApplyAssignments();
        Assert.Equal(expected, ram);

        window.SaveKeepers();
        expected[0x68C] = 0;
        expected[0x68D] = 128;
        Assert.Equal(expected, ram);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void BadSlotCannotWriteIntoAnotherColumn(int slot)
    {
        byte[] ram = Image();
        var expected = (byte[])ram.Clone();
        var input = new byte[HumanControl.RecordSize];
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicPadWindow(ram).Load(slot, input));
        Assert.Throws<ArgumentOutOfRangeException>(() => ClassicPadWindow.CopyGestures(ram, slot, input));
        Assert.Equal(expected, ram);
    }

    [Fact]
    public void ReadOnlySlotsFollowRamAndIgnoreAdjacentColumns()
    {
        byte[] ram = Image();
        ReadOnlySpan<byte> view = ram;
        for (int i = 0; i < 4; i++)
        {
            ram[8 + i] = (byte)(128 >> i);
            ram[0x568 + i] = (byte)(11 - i);
            Assert.Equal((byte)(128 >> i), ClassicPadWindow.Pressed(view, i));
            Assert.Equal((byte)(11 - i), ClassicPadWindow.Assigned(view, i));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(11)]
    public void KeepersExceptTheTakerRestoreTheirEntireSavedByte(int taker)
    {
        var ram = Image();
        ram[0x4D6] = (byte)taker;
        ram[0x65A] = 0xD2;
        ram[0x65B] = 0x11;
        ram[0x68C] = 0x09;
        ram[0x68D] = 0xA0;
        var expected = (byte[])ram.Clone();
        if (taker != 10) expected[0x65A] = 0x5B;
        if (taker != 11) expected[0x65B] = 0xB1;
        HumanSetPiece.KeepersStay(ram);
        Assert.Equal(expected, ram);
        Assert.Equal(taker == 10, ClassicPadWindow.IsCpu(ram, 10));
        Assert.Equal(taker != 11, ClassicPadWindow.IsCpu(ram, 11));
    }

    [Theory]
    [InlineData(0, 0x80)]
    [InlineData(3, 0x10)]
    public void OnlyTheScorersNewPressSkipsAReplay(int scorer, byte edge)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x4D6] = 7;
        ram[0x568 + scorer] = 7;
        var replay = new GoalReplay();
        replay.Recorded();
        replay.Goal(ram, null);
        replay.EndStep(true);
        Assert.Equal(scorer + 1, replay.Owner);
        ram[4 + scorer] = edge;
        ram[8 + (scorer ^ 1)] = edge;
        Assert.True(replay.Continue(ram, null));
        ram[8 + scorer] = edge;
        Assert.False(replay.Continue(ram, null));
    }

    private static byte[] Image()
    {
        var ram = new byte[ClassicMatch.StateSize];
        new Random(1986).NextBytes(ram);
        return ram;
    }
}
