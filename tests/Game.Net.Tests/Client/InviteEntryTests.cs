using System.Diagnostics;
using Kunio.Client.Net;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Transport;
using static Kunio.Game.Net.Tests.Server.ServerCoreTests;

namespace Kunio.Game.Net.Tests.Client;

public sealed class InviteEntryTests
{
    [Fact]
    public async Task FileAndWindowsForwardingAcceptOnlyValidatedData()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".kunio");
        string data = RoomInvite.Temporary("example.org", "7777", new string('A', 32))!.Encode();
        try
        {
            File.WriteAllText(path, data);
            Assert.Equal(data, InviteActivation.ReadFile(path));
            File.WriteAllText(path, data + "\nextra");
            Assert.Null(InviteActivation.ReadFile(path));
            File.WriteAllText(path, new string('A', 513));
            Assert.Null(InviteActivation.ReadFile(path));
        }
        finally { File.Delete(path); }
        if (!OperatingSystem.IsWindows()) return;
        string pipe = "Kunio.Test." + Guid.NewGuid();
        var result = new TaskCompletionSource<string>();
        using var stop = new CancellationTokenSource(5000);
        Task listener = InviteActivation.Listen(result.TrySetResult, stop.Token, pipe);
        Assert.True(InviteActivation.Forward(data, pipe));
        Assert.Equal(data, await result.Task.WaitAsync(stop.Token));
        stop.Cancel();
        await listener;
    }

    [Fact]
    public void TextAndLinksPreserveTicketAndLegacyFormats()
    {
        var config = new NetConfig { Address = "example.org", Port = "1234", Key = "Порт | Test" };
        foreach (var room in new[] { RoomInvite.From(config)!, RoomInvite.Temporary(config.Address, config.Port, new string('A', 32))! })
        {
            foreach (string value in new[] { room.Encode(), room.Link() })
            {
                Assert.True(RoomInvite.TryOpen(value, out var result));
                Assert.Equal(room.Ticket, result!.Ticket);
                Assert.Equal(room.Encode(), result.Encode());
                foreach (string suffix in new[] { "\n", "#", "?key=other", " --join bad" })
                    Assert.False(RoomInvite.TryOpen(value + suffix, out _));
            }
        }
        Assert.Null(RoomInvite.Temporary("localhost", "1", new string('x', 32)));
        Assert.Null(RoomInvite.Temporary("example.org", "1", new string('!', 32)));
        Assert.Equal("ABCDE-23456", InviteCode.Normalize("abcde23456"));
        Assert.Null(InviteCode.Normalize("ABCDE-23450"));
        Assert.Null(InviteCode.Normalize("A-BCDE23456"));
    }

    [Fact]
    public void ExpiryRevocationAndUsageLimitsSurviveConcurrentLookups()
    {
        long now = 0;
        var book = new InviteBook(() => now);
        var owner = new object();
        var key = book.Issue(owner, 1, 2, false)!;
        RoomKey pass = book.Lookup(key[..8])!;
        Assert.True(book.Redeem(pass, false, out _));
        int accepted = 0;
        Parallel.For(0, 16, i =>
        {
            if (book.Redeem(pass, true, out _)) Interlocked.Increment(ref accepted);
        });
        Assert.Equal(2, accepted);
        Assert.Null(book.Lookup(key[..8]));
        string limited = book.Issue(owner, 1, 0, true)!;
        string other = book.Issue(new object(), 1, 0, true)!;
        book.Remove(owner);
        Assert.Null(book.Lookup(limited[..8]));
        var active = book.Lookup(other[..8])!;
        Assert.True(book.Redeem(active, true, out bool watch));
        Assert.True(watch);
        now = 60000;
        Assert.False(book.Redeem(active, true, out _));
        Assert.Null(book.Lookup(other[..8]));
    }

    [Fact]
    public void RealDirectClientGetsOneSpectatorEntryWithoutRoomKey()
    {
        var clock = Stopwatch.StartNew();
        long Now() => clock.ElapsedMilliseconds;
        var permanent = RoomKey.FromText(Key);
        using var udp = LiteNetTransport.Listen(0, () => permanent);
        using var server = new ServerCore(udp, new ServerOptions(permanent, Server.ServerCoreTests.Version, PackHash, Now, (_, _) => new FakeMatch()));
        NetClient Connect(RoomKey key, string name) =>
            new(LiteNetTransport.Connect("127.0.0.1", udp.LocalPort, key), key, Server.ServerCoreTests.Version, name, PackHash, "classic", Now, _ => new FakeMatch());
        using var owner = Connect(permanent, "home");
        void Until(Func<bool> done, params NetClient[] guests)
        {
            long until = Now() + 12000;
            do
            {
                server.Tick();
                owner.Tick(0);
                foreach (var guest in guests) guest.Tick(0);
                if (done()) return;
                Thread.Sleep(2);
            } while (Now() < until);
            Assert.Fail("Timed out waiting for the local server");
        }

        Until(() => owner.Lobby != null);
        InviteMessage? answer = null;
        owner.Other += message => { if (message is InviteMessage reply) answer = reply; };
        owner.Send(new InviteMessage(InviteAction.Issue, 15, 1, true));
        Until(() => answer != null);
        Assert.Equal(InviteAction.Granted, answer!.Action);
        var key = RoomKey.ForInvitation(answer.Credential);
        using var guest = Connect(key, "away");
        Until(() => guest.Lobby != null && guest.IsSpectator, guest);
        Assert.Null(udp.Invitations!.Lookup(answer.Credential[..8]));
        guest.Request(LobbyAction.ToList);
        using var replay = Connect(key, "again");
        Until(() => replay.Stage == NetClientStage.Closed, guest, replay);
        Assert.True(guest.IsSpectator);
        Assert.Null(replay.Lobby);
        answer = null;
        owner.Send(new InviteMessage(InviteAction.Issue, 15, 0));
        Until(() => answer != null, guest);
        string id = answer!.Credential[..8];
        Assert.NotNull(udp.Invitations.Lookup(id));
        owner.Send(new InviteMessage(InviteAction.RevokeMine));
        Until(() => answer.Action == InviteAction.Revoked, guest);
        Assert.Null(udp.Invitations.Lookup(id));
    }
}
