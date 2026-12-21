namespace Kunio.Game.Audio.Tests;

public class NsfPlayerTests
{
    [Fact]
    public void RejectsBadInputBeforeOpeningNativeLibrary()
    {
        byte[] bytes = new byte[129];
        Assert.Throws<InvalidDataException>(() => new NsfPlayer(bytes, 1));
        "NESM\u001a\u0001\u0002"u8.CopyTo(bytes);
        Assert.Throws<ArgumentOutOfRangeException>(() => new NsfPlayer(bytes, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new NsfPlayer(bytes, 3));
    }
}
