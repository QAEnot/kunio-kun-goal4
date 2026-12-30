using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Tests.Messages;

/// <summary>E30.b (protocol 8, docs/UPDATES.md §2): the frozen handshake floor and its extension tails.</summary>
public sealed class FrozenFloorTests
{
    private static byte[] Bytes(Message m) => MessageCodec.ToBytes(m);

    [Fact]
    public void AnEmptyTailWritesNothingSoTheProtocol7FormStillReads()
    {
        // Protocol 7 Hello: 01, U16 7, "0.1.1", "Kunio": the same bytes are a protocol 8 Hello without tail fields.
        byte[] old = { 0x01, 7, 0, 5, (byte)'0', (byte)'.', (byte)'1', (byte)'.', (byte)'1', 5, (byte)'K', (byte)'u', (byte)'n', (byte)'i', (byte)'o' };
        var hello = (Hello)MessageCodec.Read(old);
        Assert.Equal((7, "0.1.1", "Kunio"), (hello.Protocol, hello.GameVersion, hello.PlayerName));
        Assert.Null(hello.SimulationVersion);
        Assert.Null(hello.Role);
        Assert.Null(hello.Platform);
        Assert.Equal(0, hello.Tail.Count);
        Assert.Equal(old, Bytes(hello));
        Assert.Equal(Bytes(new Leave(CloseReason.Quit)), new byte[] { 0x40, 0 });
    }

    [Fact]
    public void HelloKnownFieldsAreTypedAndUnknownOnesKeptInOrder()
    {
        var tail = new MessageTail(new[] { new KeyValuePair<byte, byte[]>(200, new byte[] { 9 }), new KeyValuePair<byte, byte[]>(7, Array.Empty<byte>()) });
        byte[] bytes = Bytes(new Hello(8, "0.2.0", "Кунио", 3, HelloRole.Watch, "windows-x64", tail));
        var hello = (Hello)MessageCodec.Read(bytes);
        Assert.Equal((ushort?)3, hello.SimulationVersion);
        Assert.Equal(HelloRole.Watch, hello.Role);
        Assert.Equal("windows-x64", hello.Platform);
        Assert.Equal(new byte[] { 7, 200 }, hello.Tail.Ids.ToArray());
        Assert.Equal(new byte[] { 9 }, hello.Tail.Get(200));
        // The prefix is the protocol 7 layout, the tail follows: field 1 (U16 3), field 2 (B 1), field 3, 7, 200 ascending.
        int prefix = 1 + 2 + 1 + 5 + 1 + Wire8("Кунио");
        Assert.Equal(new byte[] { 1, 2, 0, 3, 0, 2, 1, 0, 1 }, bytes.AsSpan(prefix, 9).ToArray());
        Assert.Throws<ArgumentException>(() => new Hello(8, "v", "n", tail: new MessageTail(new[] { new KeyValuePair<byte, byte[]>(1, new byte[2]) })));
    }

    private static int Wire8(string s) => System.Text.Encoding.UTF8.GetByteCount(s);

    public static IEnumerable<object[]> BadTails() => new[]
    {
        new object[] { new byte[] { 0, 0, 0 }, "id 0" },
        new object[] { new byte[] { 5, 0, 0, 5, 0, 0 }, "id twice" },
        new object[] { new byte[] { 6, 0, 0, 5, 0, 0 }, "ids descend" },
        new object[] { new byte[] { 5, 3, 0, 1, 2 }, "length past the end" },
        new object[] { new byte[] { 5, 1 }, "truncated length" },
        new object[] { new byte[] { 1, 1, 0, 3 }, "Hello field 1 is 2 bytes" },
        new object[] { new byte[] { 2, 1, 0, 2 }, "Hello role 2" },
        new object[] { new byte[] { 2, 2, 0, 0, 0 }, "Hello role 2 bytes" },
        new object[] { new byte[] { 3, 1, 0, 0xFF }, "Hello platform bad UTF-8" },
    };

    [Theory]
    [MemberData(nameof(BadTails))]
    public void AMalformedTailIsRejected(byte[] tail, string why)
    {
        byte[] hello = Bytes(new Hello(8, "0.2.0", "a"));
        Assert.Throws<FormatException>(() => MessageCodec.Read(hello.Concat(tail).ToArray()));
        _ = why;
    }

    [Fact]
    public void EveryFrozenMessageAcceptsAnUnknownField()
    {
        Message[] frozen =
        {
            new Hello(8, "0.2.0", "a"), new Challenge(new byte[16], 1), new Auth(new byte[16], new byte[32]),
            new Welcome(64, new byte[32], new byte[16]), new Reject(CloseReason.VersionMismatch, "0.2.0"), new Leave(CloseReason.Quit),
            new ServerNotice(NoticeKind.Info, 0, "hi"), new UpdateOffer("0.2.0", 8, 1, Array.Empty<PackageOffer>(), false),
            new UpdateChoice(0), new PackageRequest(0, 0, 0), new PackageChunk(0, 0, 0, ReadOnlySpan<byte>.Empty), new RoomInfo(1),
        };
        byte[] field = { 250, 2, 0, 0xAB, 0xCD };
        foreach (Message m in frozen)
        {
            var read = (FrozenMessage)MessageCodec.Read(Bytes(m).Concat(field).ToArray());
            Assert.Equal(new byte[] { 0xAB, 0xCD }, read.Tail.Get(250));
        }

        // A message outside the floor still has an exact length.
        Assert.Throws<FormatException>(() => MessageCodec.Read(Bytes(new LobbyRequest(LobbyAction.Ready)).Concat(field).ToArray()));
    }

    [Fact]
    public void UpdateOfferCarriesPackagesAndChunkLimits()
    {
        var offer = new UpdateOffer("0.2.0", 8, 2, new[]
        {
            new PackageOffer("client", "0.2.0", "windows-x64", 74_000_000, Enumerable.Range(0, 32).Select(i => (byte)i).ToArray()),
            new PackageOffer("editor", "0.2.0", "windows-x64", 40_000, new byte[32]),
        }, true);
        var read = (UpdateOffer)MessageCodec.Read(Bytes(offer));
        Assert.Equal(("0.2.0", (ushort)8, (ushort)2, true), (read.GameVersion, read.Protocol, read.SimulationVersion, read.CanWatchFully));
        Assert.Equal(new[] { "client", "editor" }, read.Packages.Select(p => p.Name));
        Assert.Equal(74_000_000UL, read.Packages[0].Size);
        Assert.Equal(offer.Packages[0].ManifestSha256.ToArray(), read.Packages[0].ManifestSha256.ToArray());
        Assert.Throws<ArgumentOutOfRangeException>(() => new UpdateOffer("v", 8, 1, Enumerable.Repeat(offer.Packages[1], 9).ToArray(), false));
        Assert.Throws<ArgumentException>(() => new PackageChunk(0, 0, 0, new byte[PackageChunk.MaxData + 1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PackageRequest(8, 0, 0));
        Assert.True(((PackageChunk)MessageCodec.Read(Bytes(new PackageChunk(1, 300, 4096, ReadOnlySpan<byte>.Empty)))).End);
        Assert.True(((UpdateChoice)MessageCodec.Read(Bytes(new UpdateChoice(0)))).Declined);
        byte[] watch = Bytes(offer);
        watch[watch.Length - 1] = 2;                                         // can watch is 0 or 1
        Assert.Throws<FormatException>(() => MessageCodec.Read(watch));
        Assert.True(Bytes(new UpdateOffer(new string('я', 16), 8, 1, Enumerable.Repeat(new PackageOffer(new string('я', 16),
            new string('9', 32), new string('я', 16), ulong.MaxValue, new byte[32]), 8).ToArray(), true)).Length < MessageCodec.MaxSize);
    }

    [Fact]
    public void PlayersCarrySpectatorsAndIdsUpTo64()
    {
        var players = new Players(new[] { new PlayerEntry(3, "a", PlayerEntry.MatchesFlag), new PlayerEntry(64, "b", PlayerEntry.SpectatorFlag) });
        var read = (Players)MessageCodec.Read(Bytes(players));
        Assert.False(read.Entries[0].Spectator);
        Assert.True(read.Entries[1].Spectator);
        Assert.Equal(64, read.Entries[1].PlayerId);
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlayerEntry(65, "c", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PlayerEntry(1, "c", 32));
        Assert.Equal(LobbyAction.ToList, ((LobbyRequest)MessageCodec.Read(Bytes(new LobbyRequest(LobbyAction.ToList)))).Action);
        Assert.Equal(32, Welcome.MaxPlayers);
        Assert.Equal(24, Hello.CurrentProtocol);  // E48.a adds restart state. The frozen floor stays 8.
    }
}
