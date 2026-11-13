namespace Kunio.Game.Core.Tests;

/// <summary>Replay format and state hash (no ROM needed).</summary>
public class ClassicReplayTests
{
    [Fact]
    public void SerializationRoundTripsAndRejectsDamage()
    {
        byte[] start = new byte[ClassicMatch.StateSize];
        for (int i = 0; i < start.Length; i++) start[i] = (byte)(i * 7);
        byte[] sha = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();
        var replay = new ClassicReplay(sha, start, 3);
        for (int i = 0; i < 10; i++) replay.Pads.Add(new byte[] { (byte)i, 1, 2, (byte)(0xF0 | i) });
        replay.Checkpoints[3] = 0x0123456789ABCDEFUL;
        replay.Checkpoints[10] = 42;

        byte[] data = replay.Serialize();
        ClassicReplay loaded = ClassicReplay.Deserialize(data);
        Assert.Equal(sha, loaded.RomSha256);
        Assert.Equal(start, loaded.Start);
        Assert.Equal(3, loaded.CheckpointInterval);
        Assert.Equal(replay.Pads, loaded.Pads);
        Assert.Equal(replay.Checkpoints, loaded.Checkpoints);
        Assert.Equal(data, loaded.Serialize());

        Assert.Throws<FormatException>(() => ClassicReplay.Deserialize(data.AsSpan(0, data.Length - 1)));
        byte[] magic = (byte[])data.Clone(); magic[0] = (byte)'X';
        Assert.Throws<FormatException>(() => ClassicReplay.Deserialize(magic));
        byte[] version = (byte[])data.Clone(); version[4] = 2;
        Assert.Throws<FormatException>(() => ClassicReplay.Deserialize(version));
    }

    [Fact]
    public void HashIsFnv1a64()
    {
        Assert.Equal(0xCBF29CE484222325UL, ClassicMatch.Hash(ReadOnlySpan<byte>.Empty));
        Assert.Equal(0xAF63DC4C8601EC8CUL, ClassicMatch.Hash("a"u8));
    }
}
