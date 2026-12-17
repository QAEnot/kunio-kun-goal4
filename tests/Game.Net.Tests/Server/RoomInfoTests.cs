using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Simulation;
using Harness = Kunio.Game.Net.Tests.Server.ServerCoreTests;
using Peer = Kunio.Game.Net.Tests.Update.UpdateTransferTests.Peer;
using Room = Kunio.Game.Net.Tests.Server.ServerCoreTests.Room;
using Transfer = Kunio.Game.Net.Tests.Update.UpdateTransferTests;

namespace Kunio.Game.Net.Tests.Server;

/// <summary>E30.j (docs/UPDATES.md §5): the info spectator's RoomInfo: the typed record (unknown fields kept and ignored, a known field
/// with a wrong length malformed), built by the server from the lobby and the match, sent to floor-only peers on change at most once a
/// second; the floor-only peers count in the spectator limit of LobbyRequest 11.</summary>
public sealed class RoomInfoTests
{
    private static Peer FloorPeer(Room room, string name = "new") => Transfer.Join(room, new Peer(room, name, simulation: 2));

    private static RoomInfoRecord Last(Peer p) => RoomInfoRecord.Read(p.Got<RoomInfo>().Last());

    private static RoomInfoRecord RoundTrip(RoomInfoRecord r) =>
        RoomInfoRecord.Read((RoomInfo)MessageCodec.Read(MessageCodec.ToBytes(r.ToMessage())));

    private static RoomInfo Raw(ushort version, params (byte Id, byte[] Bytes)[] fields) =>
        new(version, new MessageTail(fields.Select(f => new KeyValuePair<byte, byte[]>(f.Id, f.Bytes))));

    [Fact]
    public void RoomInfoRecordRoundTripsEveryField()
    {
        var r = new RoomInfoRecord
        {
            RoomName = "комната", Phase = LobbyPhase.Match, GameVersion = "0.2.0", TeamNames = new[] { "JAPAN 1", "BRAZIL" },
            Score = new[] { 3, 12 }, ClockSeconds = 299, Half = 3, Spectators = 17, Waiting = WaitingReason.Break, Teams = new[] { 0, 255 },
            Players = new[] { new RoomInfoPlayer(0, RoomInfoPlayer.CaptainFlag | RoomInfoPlayer.HostFlag, "кунио"), new RoomInfoPlayer(254, 0, "") },
        };
        RoomInfoRecord back = RoundTrip(r);
        Assert.Equal(RoomInfo.CurrentRecordVersion, back.RecordVersion);
        Assert.Equal("комната", back.RoomName);
        Assert.Equal(LobbyPhase.Match, back.Phase);
        Assert.Equal("0.2.0", back.GameVersion);
        Assert.Equal(r.TeamNames, back.TeamNames);
        Assert.Equal(r.Score, back.Score);
        Assert.Equal(299, back.ClockSeconds);
        Assert.Equal(3, back.Half);
        Assert.Equal(17, back.Spectators);
        Assert.Equal(WaitingReason.Break, back.Waiting);
        Assert.Equal(r.Teams, back.Teams);
        Assert.Equal(r.Players, back.Players);
        Assert.Equal(0, back.Unknown.Count);

        RoomInfoRecord empty = RoundTrip(new RoomInfoRecord());                      // nothing sent: every field null
        Assert.Null(empty.RoomName);
        Assert.Null(empty.Score);
        Assert.Null(empty.Players);
        Assert.Equal(3, MessageCodec.ToBytes(new RoomInfoRecord().ToMessage()).Length);   // type + U16 record version
    }

    [Fact]
    public void RoomInfoClientIgnoresAnUnknownField()
    {
        // A later server: record version 9, a field 12 between known ones' ids and one at 200; this build reads what it knows.
        RoomInfo later = Raw(9, (2, new byte[] { (byte)LobbyPhase.Tactics }), (9, new byte[] { 4 }), (12, new byte[] { 1, 2, 3 }),
            (200, new byte[300]));
        var decoded = (RoomInfo)MessageCodec.Read(MessageCodec.ToBytes(later));
        RoomInfoRecord r = RoomInfoRecord.Read(decoded);
        Assert.Equal(9, r.RecordVersion);
        Assert.Equal(LobbyPhase.Tactics, r.Phase);
        Assert.Equal(4, r.Spectators);
        Assert.Equal(new byte[] { 12, 200 }, r.Unknown.Ids.ToArray());
        Assert.Null(r.RoomName);
        Assert.Equal(MessageCodec.ToBytes(later), MessageCodec.ToBytes(r.ToMessage()));   // kept: the record round-trips
    }

    [Fact]
    public void RoomInfoKnownFieldWithAWrongLengthIsMalformed()
    {
        var bad = new[]
        {
            Raw(1, (2, new byte[] { 3, 0 })),                                           // phase: 1 byte
            Raw(1, (5, new byte[] { 1 })),                                              // score: 2 bytes
            Raw(1, (6, new byte[] { 1, 2, 3 })),                                        // clock: 2 bytes
            Raw(1, (1, new byte[] { 5, (byte)'a' })),                                   // room name: S cut short
            Raw(1, (1, new byte[] { 1, (byte)'a', 0 })),                                // room name: trailing byte
            Raw(1, (4, new byte[] { 1, (byte)'a' })),                                   // team names: one S, not two
            Raw(1, (8, new byte[] { 2, 0, 0, 0 })),                                     // players: count 2, one person
            Raw(1, (8, new byte[] { 0, 9 })),                                           // players: trailing byte
            Raw(1, (11, new byte[] { 1 })),                                             // teams: 2 bytes
        };
        foreach (RoomInfo m in bad)
        {
            var decoded = (RoomInfo)MessageCodec.Read(MessageCodec.ToBytes(m));        // the frozen message itself is valid
            Assert.Throws<FormatException>(() => RoomInfoRecord.Read(decoded));
        }
    }

    [Fact]
    public void RoomInfoBuiltFromALobby()
    {
        var room = new Room();
        Harness.Client a = room.Join("a"), b = room.Join("b"), c = room.Join("c", HelloRole.Watch);
        Peer p = FloorPeer(room);
        RoomInfoRecord r = Last(p);
        Assert.Equal("test", r.RoomName);
        Assert.Equal(LobbyPhase.Room, r.Phase);
        Assert.Equal(Harness.Version, r.GameVersion);
        Assert.Equal(2, r.Spectators);                                                  // c and the floor-only peer
        Assert.Equal(WaitingReason.None, r.Waiting);
        Assert.Null(r.TeamNames);                                                       // the teams come with the locker room
        Assert.Null(r.Score);
        Assert.Null(r.ClockSeconds);
        Assert.Equal(new[] { "a", "b", "c" }, r.Players!.Select(x => x.Name));
        Assert.True(r.Players![0].Host);
        Assert.Equal(RoomInfoPlayer.SpectatorSide, r.Players![2].Side);
        Assert.All(r.Players!.Take(2), x => Assert.NotEqual(RoomInfoPlayer.SpectatorSide, x.Side));
        Assert.DoesNotContain(r.Players!, x => x.Name == "new");                       // an info spectator is only counted

        room.Request(a, LobbyAction.Ready);                                             // the captains, then team select
        room.Request(b, LobbyAction.Ready);
        Transfer.Pump(room, RoomInfoFeed.IntervalMs + 10, p);
        r = Last(p);
        Assert.Equal(LobbyPhase.TeamSelect, r.Phase);
        Assert.Equal(WaitingReason.TeamSelect, r.Waiting);
        Assert.True(r.Players!.Single(x => x.Name == "a").Captain);
        Assert.True(r.Players!.Single(x => x.Name == "b").Captain);
        Assert.Empty(c.Got<RoomInfo>());                                     // players and spectators get none
    }

    [Fact]
    public void RoomInfoBuiltFromAMatch()
    {
        var room = new Room();
        (Harness.Client a, Harness.Client b) = room.Started();
        room.Fake.Clock = new MatchClock(2, 150, 2, 1);
        Peer p = FloorPeer(room);
        RoomInfoRecord r = Last(p);
        Assert.Equal(LobbyPhase.Match, r.Phase);
        Assert.Equal(WaitingReason.Start, r.Waiting);                                   // step 0 not yet played
        Assert.Equal(new[] { 3, 5 }, r.Teams);
        Assert.Equal(new[] { RoomInfoFeed.ClassicTeamNames[3], RoomInfoFeed.ClassicTeamNames[5] }, r.TeamNames);
        Assert.Equal(new[] { 2, 1 }, r.Score);
        Assert.Equal(150, r.ClockSeconds);
        Assert.Equal(2, r.Half);
        RoomInfoPlayer pa = r.Players!.Single(x => x.Name == "a"), pb = r.Players!.Single(x => x.Name == "b");
        Assert.Equal(0, pa.Side);
        Assert.Equal(1, pb.Side);
        Assert.True(pa.Host && pa.Captain && (pa.Flags & RoomInfoPlayer.PlaysFlag) != 0);
        Assert.True(pb.Captain && (pb.Flags & RoomInfoPlayer.PlaysFlag) != 0);

        Harness.Play(room, 1500, null, (a, 1), (b, 2));                                 // the match runs; the clock moves on
        room.Fake.Clock = new MatchClock(2, 149, 3, 1);
        Harness.Play(room, 1100, null, (a, 1), (b, 2));
        Transfer.Pump(room, 1, p);
        r = Last(p);
        Assert.Equal(WaitingReason.None, r.Waiting);
        Assert.Equal(new[] { 3, 1 }, r.Score);
        Assert.Equal(149, r.ClockSeconds);

        room.Fake.Clock = null;                                                         // a match without a clock: the fields are left out
        Harness.Play(room, 1100, null, (a, 1), (b, 2));
        Transfer.Pump(room, 1, p);
        r = Last(p);
        Assert.Null(r.Score);
        Assert.Null(r.ClockSeconds);
        Assert.Null(r.Half);
        Assert.NotNull(r.TeamNames);
    }

    [Fact]
    public void RoomInfoTeamNamesFromTheHost()
    {
        var room = new Room(setup: o => o.TeamName = n => n == 5 ? "Бразилия мода" : null);
        room.Started();
        Peer p = FloorPeer(room);
        Assert.Equal(new[] { RoomInfoFeed.ClassicTeamNames[3], "Бразилия мода" }, Last(p).TeamNames);
    }

    [Fact]
    public void RoomInfoIsSentOnChangeAtMostOnceASecond()
    {
        var room = new Room();
        Harness.Client a = room.Join("a");
        Peer p = FloorPeer(room);
        Assert.Single(p.Got<RoomInfo>());                                               // at once on joining

        Transfer.Pump(room, 3000, p);                                                   // nothing changes: nothing more
        Assert.Single(p.Got<RoomInfo>());

        var times = new List<long>();
        int seen = 1;
        void Step()
        {
            Transfer.Pump(room, 1, p);                                                  // the peer polls every millisecond
            if (p.Got<RoomInfo>().Count() > seen) { seen++; times.Add(room.Network.Now); }
        }

        for (int i = 0; i < 5; i++)                                                     // a change every 300 ms for 1.5 s
        {
            a.Send(new LobbyRequest(i % 2 == 0 ? LobbyAction.ToSpectators : LobbyAction.ToList, 0, 0));
            for (int t = 0; t < 300; t++) Step();
        }
        for (int t = 0; t < 2000; t++) Step();

        Assert.InRange(times.Count, 1, 3);
        for (int i = 1; i < times.Count; i++) Assert.True(times[i] - times[i - 1] >= RoomInfoFeed.IntervalMs, $"{times[i] - times[i - 1]} ms");
        Assert.Equal(2, Last(p).Spectators);                                            // the last change arrived: a watches
        Assert.True(room.Core.Lobby.IsSpectator(a.PlayerId));
        Assert.Equal(room.Core.RoomInfoSent, p.Got<RoomInfo>().Count());
    }

    [Fact]
    public void RoomInfoOnlyFrozenMessagesReachAFloorOnlyPeerInAMatch()
    {
        var room = new Room();
        (Harness.Client a, Harness.Client b) = room.Started();
        room.Fake.Clock = new MatchClock(1, 300, 0, 0);
        Peer p = FloorPeer(room);
        for (int s = 0; s < 3; s++)
        {
            room.Fake.Clock = new MatchClock(1, 299 - s, 0, s);
            Harness.Play(room, 1000, null, (a, 1), (b, 2));
            Transfer.Pump(room, 1, p);
        }
        room.Core.Notice(NoticeKind.Info, 0, "hi");
        Transfer.Pump(room, 20, p);
        Assert.True(p.Got<RoomInfo>().Count() >= 3);
        Assert.Contains(p.Received, m => m is ServerNotice);
        Assert.All(p.Received, m => Assert.Contains(m.Type, Transfer.Floor));
        Assert.DoesNotContain(p.Received, m => m is Confirmed or Start or Kunio.Game.Net.Messages.State or LobbyState or Players);
    }

    [Fact]
    public void RoomInfoFloorOnlyPeersCountInTheSpectatorLimitOfLobbyRequest11()
    {
        var room = new Room(setup: o => o.MaxSpectators = 1);
        Harness.Client a = room.Join("a");
        FloorPeer(room);
        room.Request(a, LobbyAction.ToSpectators);
        Assert.False(room.Core.Lobby.IsSpectator(a.PlayerId));
        Assert.Contains(room.Log, l => l.Contains("the spectators are full"));
    }
}
