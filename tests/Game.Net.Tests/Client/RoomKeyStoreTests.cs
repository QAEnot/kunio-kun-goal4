using Kunio.Client.Net;

namespace Kunio.Game.Net.Tests.Client;

public sealed class RoomKeyStoreTests
{
    [Fact]
    public void ProtectsOnlyWithCurrentUserStorage()
    {
        string sample = "комната-" + Guid.NewGuid().ToString("N");
        string? encrypted = RoomKeyStore.Protect(sample);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Null(encrypted);
            return;
        }
        Assert.NotNull(encrypted);
        Assert.DoesNotContain(sample, encrypted);
        Assert.Equal(sample, RoomKeyStore.Unprotect(encrypted));
        byte[] damaged = Convert.FromBase64String(encrypted);
        damaged[^1] ^= 1;
        Assert.Null(RoomKeyStore.Unprotect(Convert.ToBase64String(damaged)));
        Assert.Null(RoomKeyStore.Unprotect("not base64"));
    }
}
