using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Transport;
using static Kunio.Game.Net.Tests.Server.ServerCoreTests;

namespace Kunio.Game.Net.Tests.Client;

public sealed class RoomInviteTests
{
    [Theory]
    [InlineData(false, "192.168.10.1", "7777")]
    [InlineData(true, "Game.Example.org", "4046")]
    [InlineData(false, "2001:db8::F", "65535")]
    public void OnlyEndpointAndCaseSensitiveKeyTravel(bool relay, string address, string port)
    {
        var config = new NetConfig { Name = "Private", PlayerName = "LocalPlayer", Watch = true, Mednafen = relay,
            Address = address, Port = port, Key = "МаТч | A+b/@=" };
        string code = RoomInvite.From(config)!.Encode();
        Assert.DoesNotContain(config.Name, code);
        Assert.DoesNotContain(config.PlayerName, code);
        Assert.True(RoomInvite.TryParse(code, out var parsed));
        Assert.Equal(config.Key, parsed!.Key);
        Assert.Equal(address, parsed.Address);
        Assert.Equal(port, parsed.Port);
        Assert.Equal(relay, parsed.Mednafen);
        Assert.Equal(code, parsed.Encode());
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("LOCALHOST.")]
    [InlineData("0.0.0.0")]
    [InlineData("::")]
    [InlineData("example.org:5555")]
    [InlineData("example.org\nother")]
    [InlineData("")]
    public void NoLocalPlaceholderOrAmbiguousEndpoint(string host) =>
        Assert.Null(RoomInvite.From(new NetConfig { Address = host, Port = "1234", Key = "a" }));

    [Fact]
    public void InvalidClipboardIsRejectedAsAWhole()
    {
        const string prefix = "KUNIO|1|D|host|7777|";
        Assert.True(RoomInvite.TryParse(prefix + "YQ==", out _));
        foreach (string? value in new[] { null, "", prefix, prefix + "YQ==\n", prefix + "/w==", prefix + "YQ==|x",
            prefix + "YQ==\nignored", prefix + "Cg==", prefix + "??", prefix + new string('A', 64),
            "KUNIO|1|T|host|7777|YQ==", "KUNIO|2|D|host|7777|YQ==", "KUNIO|1|D|host|65536|YQ==",
            "KUNIO|1|D|host|0|YQ==", "KUNIO|1|D|host| 2|YQ==", new string('x', RoomInvite.Limit + 1) })
        {
            Assert.False(RoomInvite.TryParse(value, out var invite));
            Assert.Null(invite);
        }
    }

    [Fact]
    public void SeparateProfilesReachTheSameRoomWithOnlyTheInvitation()
    {
        var host = new NetConfigs();
        var guest = new NetConfigs();
        host.Save(new NetConfig { Address = "host.example", Port = "7777", Key = Key, PlayerName = "Home" });
        guest.Save(new NetConfig { Address = "other.example", Port = "4046", Key = "unrelated", PlayerName = "Away", Mednafen = true });
        var before = guest.Values;
        Assert.True(RoomInvite.TryParse(RoomInvite.From(host.Values)!.Encode(), out var preview));
        Assert.True(before.SameAs(guest.Values));
        var room = new Room(latencyMs: 10);
        NetClient Join(string name, string key)
        {
            MemoryTransport transport = room.Network.CreateEndpoint();
            var client = new NetClient(transport, RoomKey.FromText(key), Server.ServerCoreTests.Version, name, PackHash,
                "classic", () => room.Network.Now, _ => new FakeMatch());
            room.Network.Connect(transport, room.ServerEnd);
            return client;
        }
        using var a = Join(host.Values.PlayerName, host.Values.Key);
        using var b = Join(guest.Values.PlayerName, preview!.Key);
        var pilots = new[] { new LobbyPilot(a, 1, 3), new LobbyPilot(b, 2, 5) };
        room.Pump(6000, () =>
        {
            a.Tick(0);
            b.Tick(0);
            foreach (var pilot in pilots) pilot.Step();
        });
        Assert.Equal(NetClientStage.Match, a.Stage);
        Assert.Equal(NetClientStage.Match, b.Stage);
        Assert.Equal(2, b.HumanNumber);
        Assert.True(room.Core.NextStep > 40);
        Assert.True(before.SameAs(guest.Values));
    }
}
