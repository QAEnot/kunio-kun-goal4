using Kunio.Game.Core.Flow;

namespace Kunio.Game.Core.Tests;

public sealed class ClassicMatchHashTests
{
    private static ClassicMatch Match() => new(new ClassicPrgRom(new byte[ClassicPrgRom.Size]),
        Enumerable.Repeat((byte)0x63, ClassicMatch.StateSize).ToArray());

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ClassicHashPreservesTheLegacyPrefix(int length)
    {
        var match = Match();
        byte[] snapshot = match.SaveState();
        for (int i = 0; i < length; i++) snapshot[ClassicMatch.StateSize + i] = 1;
        match.LoadState(snapshot);
        Assert.Equal(ClassicMatch.Hash(snapshot.AsSpan(0, ClassicMatch.StateSize + length)), match.Hash());
        Assert.Equal(snapshot, match.SaveState());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void LiveHashDoesNotAllocateOrChangeSavedSnapshots(bool extended, bool move)
    {
        var match = Match();
        match.ViewRule = ClassicViewRule.Wide;
        if (extended)
        {
            match.Humans = new HumanControl();
            match.Humans.SetObject(12, 11);
            match.Humans.Record(12)[0] = 0x80;
        }
        byte[] snapshot = match.SaveState();
        if (move)
        {
            int offset = snapshot.Length;
            Array.Resize(ref snapshot, offset + CustomSkillState.Size);
            snapshot[offset] = 1;
            match.LoadState(snapshot);
        }
        int length = extended || move ? snapshot.Length : ClassicMatch.StateSize + 1;
        ulong expected = ClassicMatch.Hash(snapshot.AsSpan(0, length));
        Assert.Equal(expected, match.Hash());

        long start = GC.GetAllocatedBytesForCurrentThread();
        ulong result = 0;
        for (int i = 0; i < 101; i++) result ^= match.Hash();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - start;

        Assert.Equal(expected, result);
        Assert.Equal(0, allocated);
        Assert.Equal(snapshot, match.SaveState());
    }
}
