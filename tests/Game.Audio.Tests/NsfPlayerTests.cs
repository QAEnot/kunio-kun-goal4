namespace Kunio.Game.Audio.Tests;

public class NsfPlayerTests
{
    // Optional trusted local fixture (E39.a). The network carries only its key.
    [Fact]
    public void LocalTrackCanStopForAnEffectAndRestart()
    {
        if (Environment.GetEnvironmentVariable("KUNIO_TEST_NSF") is not { Length: > 0 } file) return;
        var data = File.ReadAllBytes(file);
        var samples = new float[NsfPlayer.Rate / 60];
        for (int pass = 0; pass < 2; pass++)
        {
            using var player = new NsfPlayer(data, 1);
            bool audible = false;
            for (int frame = 0; frame < 180; frame++)
            {
                Array.Clear(samples);
                player.Mix(samples, 0.8f);
                audible |= samples.Any(x => Math.Abs(x) > 0.001f);
            }
            Assert.True(audible);
        }
    }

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
