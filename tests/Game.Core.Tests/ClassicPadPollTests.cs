namespace Kunio.Game.Core.Tests;

/// <summary>07:EDCD/07:CEA0 rules (the hardware read itself is verified by the recorded steps in <see cref="MesenMatchStepTests"/>).</summary>
public class ClassicPadPollTests
{
    [Fact]
    public void PollStoresHoldAndNewPresses()
    {
        byte[] ram = new byte[0x800];
        ram[0x04] = 0x81; ram[0x05] = 0xFF; ram[0x06] = 0x00; ram[0x07] = 0x10;
        ClassicPadPoll.Poll(ram, new byte[] { 0x83, 0x0F, 0x20, 0x10 });
        Assert.Equal(new byte[] { 0x83, 0x0F, 0x20, 0x10 }, ram[0x04..0x08]);
        Assert.Equal(new byte[] { 0x02, 0x00, 0x20, 0x00 }, ram[0x08..0x0C]);
        Assert.Equal(new byte[] { 0x20, 0x10 }, ram[0x0C..0x0E]);
    }

    [Fact]
    public void PollReadsOverlappingInputInWriteOrder()
    {
        var ram = new byte[ClassicMatch.StateSize];
        new byte[] { 1, 2, 4, 8 }.CopyTo(ram, 0x09);

        // The pad 3 raw write at $0C replaces the pad 4 source before its read.
        ClassicPadPoll.Poll(ram, ram.AsSpan(0x09, 4));

        Assert.Equal(new byte[] { 1, 2, 4, 4, 1, 2, 4, 4, 4, 4 }, ram[0x04..0x0E]);
    }

    [Fact]
    public void DebugFreezeWaitsForTheNextPad3SelectPress()
    {
        byte[] ram = new byte[0x800];
        ram[0x0A] = 0x20; ram[0x06] = 0x20; ram[0x51] = 3;
        var host = new SequenceHost(new byte[] { 0, 0, 0x20, 0 }, new byte[] { 0, 0, 0, 0 }, new byte[] { 0x01, 0, 0x20, 0 });
        ClassicPadPoll.DebugFreeze(ram, host);
        Assert.Equal(3, host.Polls);           // Select still held, released, pressed again
        Assert.Equal(0, ram[0x51]);
        Assert.Equal(0x01, ram[0x08]);

        ram[0x0A] = 0; ram[0x51] = 3;
        ClassicPadPoll.DebugFreeze(ram, host);
        Assert.Equal(3, host.Polls);
        Assert.Equal(3, ram[0x51]);
    }

    private sealed class SequenceHost(params byte[][] polls) : IClassicStepHost
    {
        public int Polls { get; private set; }
        public void Leaf(ushort routine, int x, bool ported) { }
        public void Execute(ushort routine, Span<byte> ram, int x, byte a) => throw new InvalidOperationException();
        public void ReadPads(Span<byte> pads) => polls[Polls++].CopyTo(pads);
    }
}
