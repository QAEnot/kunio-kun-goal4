using Kunio.Game.Core.Flow;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Simulation;
using Kunio.Nes.Oracle;
using ServerRoom = Kunio.Game.Net.Tests.Server.ServerCoreTests;
using Kunio.Game.Net.Lobbies;
using Kunio.Game.Net.Messages;
using Kunio.Game.Presentation.Modern;
using Kunio.Client.Net;

namespace Kunio.Game.Net.Tests.Lobbies;

/// <summary>E5.e: the lobby rules of NETPLAY.md §5; E24: the Room is the captains' draft.</summary>
public sealed class LobbyTests
{
    private static readonly byte[] Hash = Enumerable.Range(0, 32).Select(i => (byte)(i * 7)).ToArray();

    private static Lobby NewLobby(int players, MatchConfig? config = null)
    {
        uint seed = 100;
        var lobby = new Lobby(Hash, "room", config, () => seed++);
        for (int id = 1; id <= players; id++)
        {
            lobby.Join(id, "p" + id);
            lobby.SetPeerInfo(id, Hash);
        }
        return lobby;
    }

    private static bool Do(Lobby lobby, int player, LobbyAction action, int a = 0, int b = 0) =>
        lobby.Apply(player, new LobbyRequest(action, a, b), out _);

    private static string Why(Lobby lobby, int player, LobbyAction action, int a = 0, int b = 0)
    {
        lobby.Apply(player, new LobbyRequest(action, a, b), out string reason);
        return reason;
    }

    private static string Edit(Lobby lobby, int player, MenuEditKind kind, params byte[] payload)
    {
        lobby.Edit(player, new MenuEdit(kind, lobby.Revision, payload), out string reason);
        return reason;
    }

    private static void ReadyAll(Lobby lobby)
    {
        for (int n = 1; n <= 12; n++)
            if (lobby.HolderOf(n) != 0) Assert.True(Do(lobby, lobby.HolderOf(n), LobbyAction.Ready), $"ready {n}");
    }

    /// <summary>E24: side's captain selects <paramref name="player"/> and places it at <paramref name="position"/>.</summary>
    private static string Pick(Lobby lobby, int side, int player, int position)
    {
        int captain = lobby.State.Draft.Captain(side);
        Assert.True(Do(lobby, captain, LobbyAction.Select, player), $"select {player}");
        return Why(lobby, captain, LobbyAction.Place, side, position);
    }

    /// <summary>E24: both captains draft-ready (the Room moves on to Team select).</summary>
    private static void DraftReady(Lobby lobby)
    {
        for (int side = 0; side < 2; side++)
            if (lobby.State.Draft.Captain(side) is int c && c != 0) Assert.True(Do(lobby, c, LobbyAction.Ready), $"captain {side} ready");
    }

    private static byte[] LineupPayload(int side, TeamLineup l) =>
        new[] { (byte)side, (byte)l.Formation }.Concat(l.Characters.ToArray()).Concat(l.Controllers.ToArray()).Append(l.Captain).ToArray();

    /// <summary>Captains: player 1 (team 0, number 1) and player 2 (team 1, number 2); player 3 drafted into team 0's goal (number 3);
    /// in Tactics with teams 4 and 7.</summary>
    private static Lobby InTactics(MatchConfig? config = null)
    {
        Lobby lobby = NewLobby(3, config);
        Assert.Equal("", Pick(lobby, 0, 3, 5));
        DraftReady(lobby);
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 4));
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.TeamPick, 1, 7));
        Assert.True(Do(lobby, 2, LobbyAction.Ready));
        Assert.True(Do(lobby, 3, LobbyAction.Ready));
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
        return lobby;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DecisiveWinAlwaysReturnsToFreshDraft(bool admin)
    {
        var lobby = InTactics(new MatchConfig(winTarget: 1));
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        lobby.FinishMatch(1);
        Assert.True(lobby.State.Config.SeriesComplete(lobby.State.Series));
        Assert.Equal("only the host", Edit(lobby, 2, MenuEditKind.NextGame, 0));
        if (admin) Assert.True(lobby.NextGame(false, out _));
        else Assert.Equal("", Edit(lobby, 1, MenuEditKind.NextGame, 0));
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        Assert.Equal(0, lobby.Series.Games);
        Assert.Equal(1, lobby.Config.WinTarget);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void RedraftPreservesTheSeriesAndLocksItsBans(int winner)
    {
        var lobby = InTactics();
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        lobby.Leave(3);
        lobby.FinishMatch(winner);
        Assert.True(lobby.NextGame(false, out _));
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        Assert.False(lobby.ChangeSettings(new MatchConfig(autoban: true, autobanCount: 2), out _));
        Assert.Equal(winner < 0, lobby.ChangeSettings(new MatchConfig(winTarget: 1), out _));
        Assert.Equal(1, lobby.Series.Games);
        Assert.True(lobby.ChangeSettings(new MatchConfig(mode: MatchMode.PenaltyTraining), out _));
        Assert.Equal(0, lobby.Series.Games);
    }

    [Theory]
    [InlineData(MatchMode.PenaltyTournament)]
    [InlineData(MatchMode.PenaltyTraining)]
    public void PenaltyModesIgnoreTheMinibattleTarget(MatchMode mode)
    {
        var lobby = InTactics(new MatchConfig(mode: mode, winTarget: 1));
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        lobby.FinishMatch(0);
        Assert.False(lobby.Config.SeriesComplete(lobby.Series));
        Assert.True(lobby.NextGame(false, out _));
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
    }

    [Fact]
    public void TargetIsValidatedOnTheWireAndOnlyHostMayChangeIt()
    {
        var lobby = NewLobby(2);
        Assert.Equal(5, lobby.Config.WinTarget);
        var data = new MatchConfig(winTarget: 99).ToBytes();
        Assert.Equal("only the host", Edit(lobby, 2, MenuEditKind.Settings, data));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Settings, data));
        Assert.Equal(99, lobby.Config.WinTarget);
        data[^5] = 0;
        Assert.Throws<FormatException>(() => MatchConfig.Read(data));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MatchConfig(winTarget: 100));
    }

    [Fact]
    public void ModTeamsArePickedByRegistryNumber()
    {
        // E7.m: 16 teams (14 classic, then two mod teams with the looks 5 and 9); the series keeps the look, the lobby the number.
        Lobby lobby = NewLobby(3);
        Assert.Throws<ArgumentException>(() => lobby.TeamLooks = new byte[] { 0, 1 });
        lobby.TeamLooks = Enumerable.Range(0, 14).Select(t => (byte)t).Concat(new byte[] { 5, 9 }).ToArray();
        Assert.Equal(16, lobby.State.TeamCount);
        Assert.Equal("", Pick(lobby, 0, 3, 5));
        DraftReady(lobby);
        Assert.Equal("no such side or team", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 16));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 15));
        Assert.Equal((9, 15), (lobby.Series.Pick(0), lobby.ModTeam(0)));
        Assert.Equal(new[] { 15, -1 }, lobby.State.ModTeams);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 9));                   // the classic team of the same look
        Assert.Equal((9, -1), (lobby.Series.Pick(0), lobby.ModTeam(0)));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 14));
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.TeamPick, 1, 7));
        Assert.True(Do(lobby, 2, LobbyAction.Ready));
        Assert.True(Do(lobby, 3, LobbyAction.Ready));
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
        Assert.Equal((5, 7), (lobby.Config.Team(0), lobby.Config.Team(1)));
        Assert.Equal((14, -1), (lobby.ModTeam(0), lobby.ModTeam(1)));
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        lobby.FinishMatch(0);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.NextGame, 0));
        // The last mod may still describe Config, but cannot acknowledge a new pick.
        Assert.Null(lobby.State.SelectedTeam(0));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 14));
        Assert.Equal((5, 14), lobby.State.SelectedTeam(0));
    }

    [Theory]
    [InlineData(0, 7, 4)]
    [InlineData(1, 7, 4)]
    [InlineData(0, 9, 3)]
    public void NextGameShowsOnlyCurrentPicksBeforeAndInsideTheLocker(int host, byte first, byte second)
    {
        var lobby = InTactics(new MatchConfig(hostTeam: host));
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        lobby.FinishMatch(0);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.NextGame, 0));
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.Null(lobby.State.SelectedTeam(0));
        Assert.Null(lobby.State.SelectedTeam(1));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, first));
        Assert.Equal(first, lobby.State.SelectedTeam(0)?.Look);
        Assert.Null(lobby.State.SelectedTeam(1));
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.TeamPick, 1, second));
        Assert.Equal(second, lobby.State.SelectedTeam(1)?.Look);
        Assert.True(Do(lobby, 2, LobbyAction.Ready));
        Assert.True(Do(lobby, 3, LobbyAction.Ready));
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
        Assert.Equal(first, lobby.State.SelectedTeam(0)?.Number);
        Assert.Equal(second, lobby.State.SelectedTeam(1)?.Number);
        Assert.Equal((first, second), ((byte)lobby.Config.Team(0), (byte)lobby.Config.Team(1)));
    }

    [Fact]
    public void MismatchedHashIsNotPlaced()
    {
        var lobby = new Lobby(Hash, "room");
        lobby.Join(1, "a");
        Assert.Equal(0, lobby.State.Draft.Captain(0));                                             // no PeerInfo yet: in the list
        lobby.SetPeerInfo(1, new byte[32]);
        Assert.False(lobby.Matches(1));
        Assert.Equal(0, lobby.HumanNumberOf(1));
        lobby.SetPeerInfo(1, Hash);
        Assert.Equal((1, 1), (lobby.State.Draft.Captain(0), lobby.HumanNumberOf(1)));            // the first player: captain of side 0

        lobby.Join(2, "b");
        lobby.SetPeerInfo(2, new byte[32]);
        Assert.Equal(0, lobby.State.Draft.Captain(1));                                             // a different hash is no captain
        Assert.Equal("different game data", Why(lobby, 1, LobbyAction.Select, 2));
        lobby.SetPeerInfo(1, new byte[32]);                                                       // a changed pack goes to the list
        Assert.Equal(0, lobby.HumanNumberOf(1));
        Assert.Equal(0, lobby.Config.Humans(0));
        Assert.Equal(new byte[] { 2, 1 }, lobby.State.Draft.List.ToArray());
    }

    [Fact]
    public void CaptainsPickInTurnsAndNumbersFollowThePositions()
    {
        Lobby lobby = NewLobby(4);
        LobbyDraft d = lobby.State.Draft;
        Assert.Equal((1, 2, 0), (d.Captain(0), d.Captain(1), d.Turn));                            // the first two, side 0 first
        Assert.Equal(new byte[] { 3, 4 }, d.List.ToArray());
        Assert.Equal((1, 2), (lobby.HumanNumberOf(1), lobby.HumanNumberOf(2)));

        Assert.True(Do(lobby, 2, LobbyAction.Select, 3));
        Assert.Equal(3, lobby.State.Draft.Selected(1));                                            // shown to everybody
        Assert.Equal("not your turn", Why(lobby, 2, LobbyAction.Place, 1, 1));
        Assert.Equal("only a captain", Why(lobby, 3, LobbyAction.Select, 4));
        Assert.Equal("not the own side", Why(lobby, 1, LobbyAction.Place, 1, 1));
        Assert.Equal("nobody selected", Why(lobby, 1, LobbyAction.Place, 0, 1));
        Assert.True(Do(lobby, 1, LobbyAction.Select, 3));
        Assert.Equal("position taken", Why(lobby, 1, LobbyAction.Place, 0, 0));
        Assert.True(Do(lobby, 1, LobbyAction.Place, 0, 5));                                         // into goal
        d = lobby.State.Draft;
        Assert.Equal((3, 0, 0, 1), (d.At(0, 5), d.Selected(0), d.Selected(1), d.Turn));           // both selections of 3 clear
        Assert.Equal(new byte[] { 1, 0, 0, 0, 0, 3 }, lobby.Config.Lineup(0).Controllers.ToArray());
        Assert.Equal((2, 1), (lobby.Config.Humans(0), lobby.Config.Humans(1)));

        Assert.True(Do(lobby, 1, LobbyAction.Select, 4));
        Assert.Equal("not your turn", Why(lobby, 1, LobbyAction.Place, 0, 1));
        Assert.Equal("", Pick(lobby, 1, 4, 2));
        Assert.Equal(new byte[] { 2, 0, 4, 0, 0, 0 }, lobby.Config.Lineup(1).Controllers.ToArray());
        Assert.Empty(lobby.State.Draft.List);

        // A move inside the own team needs no turn: a swap; the numbers follow the positions (the captain too).
        Assert.True(Do(lobby, 1, LobbyAction.Select, 3));
        Assert.True(Do(lobby, 1, LobbyAction.Place, 0, 0));
        Assert.Equal((3, 1), (lobby.State.Draft.At(0, 0), lobby.State.Draft.At(0, 5)));
        Assert.Equal((1, 3), (lobby.HumanNumberOf(3), lobby.HumanNumberOf(1)));
        Assert.Equal(3, lobby.Config.Lineup(0).Captain);
        Assert.Equal("not in the list or the own team", Why(lobby, 1, LobbyAction.Select, 4));
    }

    [Fact]
    public void DraftPilotObservesBothCaptainsBetweenUiFrames()
    {
        var lobby = NewLobby(4);
        var pilot = new DraftPilot();
        void Observe() => pilot.Observe(lobby.State.Draft, 1, 3, 4);
        void Request(int actor, LobbyAction action, int a = 0, int b = 0)
        {
            Assert.True(Do(lobby, actor, action, a, b));
            Observe();
            Observe(); // a Players message can also raise LobbyChanged for the same draft
        }

        Observe();
        Assert.Equal(DraftStep.Offer, pilot.Step);
        Request(1, LobbyAction.GiveCaptaincy, 3);
        Request(3, LobbyAction.GiveCaptaincy, 1);
        Assert.Equal(DraftStep.PickThree, pilot.Step);
        var before = lobby.State;
        pilot.Sent(before.Revision, 10, drag: true);
        Request(1, LobbyAction.Select, 3);
        var selected = lobby.State;
        Assert.False(pilot.CanAct(selected.Draft, selected, 11));

        // The second captain picks before the host's next input frame. A UI poll
        // sees Turn == 0 on both sides of this batch and never sees Turn == 1.
        Request(1, LobbyAction.Place, 0, 1);
        Request(2, LobbyAction.Select, 4);
        Request(2, LobbyAction.Place, 1, 1);
        var both = lobby.State;
        Assert.Equal(0, before.Draft.Turn);
        Assert.Equal(0, both.Draft.Turn);
        Assert.Equal(DraftStep.Swap, pilot.Step);
        Assert.False(pilot.CanAct(selected.Draft, both, 12));
        Assert.True(pilot.CanAct(both.Draft, both, 12));

        Request(1, LobbyAction.Select, 3);
        Request(1, LobbyAction.Place, 0, 0);
        Request(1, LobbyAction.Return, 3);
        Request(1, LobbyAction.Select, 3);
        Request(1, LobbyAction.Place, 0, 0);
        Request(1, LobbyAction.ResetAsk);
        Request(2, LobbyAction.ResetAnswer, 1);
        Assert.Equal(DraftStep.Redraft, pilot.Step);
        Request(1, LobbyAction.Select, 3);
        Request(1, LobbyAction.Place, 0, 1);
        Request(2, LobbyAction.Select, 4);
        Request(2, LobbyAction.Place, 1, 1);
        Assert.Equal(DraftStep.Done, pilot.Step);
        Assert.Equal("handover,pick,turns,swap,return,owed,reset,redraft", pilot.Trace);
        DraftReady(lobby);
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
    }

    [Fact]
    public void DraftPilotCanRetryARefusedDragWithoutANewRevision()
    {
        var lobby = NewLobby(4);
        var pilot = new DraftPilot();
        pilot.Observe(lobby.State.Draft, 1, 3, 4);
        Assert.True(Do(lobby, 1, LobbyAction.GiveCaptaincy, 3));
        pilot.Observe(lobby.State.Draft, 1, 3, 4);
        Assert.True(Do(lobby, 3, LobbyAction.GiveCaptaincy, 1));
        var room = lobby.State;
        pilot.Observe(room.Draft, 1, 3, 4);
        pilot.Sent(room.Revision, 17, drag: true);
        Assert.Equal("nobody selected", Why(lobby, 1, LobbyAction.Place, 0, 1));
        Assert.Equal(room.Revision, lobby.Revision);
        Assert.False(pilot.CanAct(room.Draft, room, 56));
        Assert.True(pilot.CanAct(room.Draft, room, 57));
        Assert.Equal(DraftStep.PickThree, pilot.Step);
        Assert.Equal("handover", pilot.Trace);
        Assert.Equal("", Pick(lobby, 0, 3, 1));
        pilot.Observe(lobby.State.Draft, 1, 3, 4);
        Assert.Equal(DraftStep.WaitFour, pilot.Step);
    }

    [Fact]
    public void AReturnOwesOnePick()
    {
        Lobby lobby = NewLobby(5);
        Assert.Equal("", Pick(lobby, 0, 3, 1));
        Assert.Equal("the captain stays", Why(lobby, 1, LobbyAction.Return, 1));
        Assert.Equal("not in the own team", Why(lobby, 1, LobbyAction.Return, 2));
        Assert.True(Do(lobby, 1, LobbyAction.Return, 3));                                          // developer 2026-12-09
        LobbyDraft d = lobby.State.Draft;
        Assert.Equal((1, 1), (d.Owed(0), d.Turn));
        Assert.Equal(new byte[] { 4, 5, 3 }, d.List.ToArray());
        Assert.Equal("", Pick(lobby, 0, 4, 1));                                                     // the owed pick, out of turn
        Assert.Equal((0, 1), (lobby.State.Draft.Owed(0), lobby.State.Draft.Turn));
        Assert.Equal("not your turn", Pick(lobby, 0, 5, 2));
        Assert.Equal("", Pick(lobby, 1, 5, 1));
        Assert.Equal("", Pick(lobby, 0, 3, 2));
        Assert.Empty(lobby.State.Draft.List);
    }

    [Fact]
    public void ReadyNeedsThePicksDoneAndAChangeClearsIt()
    {
        Lobby lobby = NewLobby(3);
        Assert.Equal("players left to pick", Why(lobby, 1, LobbyAction.Ready));
        Assert.Equal("only a captain", Why(lobby, 3, LobbyAction.Ready));
        Assert.Equal("", Pick(lobby, 0, 3, 1));
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.True(lobby.State.Draft.Ready(0));
        Assert.True(lobby.State.Slots[0].Ready);                                                    // the captain's slot shows it
        Assert.True(Do(lobby, 1, LobbyAction.Select, 3));
        Assert.True(Do(lobby, 1, LobbyAction.Place, 0, 4));                                         // a change of the team
        Assert.False(lobby.State.Draft.Ready(0));
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        Assert.True(Do(lobby, 2, LobbyAction.Ready));
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.False(lobby.State.Slots[0].Ready);                                                  // cleared for the next phase
        Assert.Equal("the draft is in the room", Why(lobby, 1, LobbyAction.Select, 3));
    }

    [Fact]
    public void TheCaptaincyIsHandedOver()
    {
        Lobby lobby = NewLobby(4);
        Assert.Equal("already the captain", Why(lobby, 1, LobbyAction.GiveCaptaincy, 1));
        Assert.True(Do(lobby, 1, LobbyAction.GiveCaptaincy, 3));                                    // a list player: they swap
        LobbyDraft d = lobby.State.Draft;
        Assert.Equal((3, 3), (d.Captain(0), d.At(0, 0)));
        Assert.Equal(new byte[] { 4, 1 }, d.List.ToArray());
        Assert.Equal(1, lobby.HumanNumberOf(3));
        Assert.Equal("only the captain", Why(lobby, 4, LobbyAction.GiveCaptaincy, 1));
        Assert.Equal("", Pick(lobby, 0, 1, 3));
        Assert.True(Do(lobby, 3, LobbyAction.GiveCaptaincy, 1));                                    // inside the team: nobody moves
        Assert.Equal((1, 1), (lobby.State.Draft.Captain(0), lobby.State.Draft.At(0, 3)));
        Assert.Equal(lobby.HumanNumberOf(1), lobby.Config.Lineup(0).Captain);
        Assert.Equal("only the host or the captain", Why(lobby, 3, LobbyAction.GiveCaptaincy, 2));

        // In Tactics: the captain or the host, inside the team.
        Lobby t = InTactics();
        Assert.Equal("only the host or the captain", Why(t, 3, LobbyAction.GiveCaptaincy, 1));
        Assert.Equal("only the host or the captain", Why(t, 2, LobbyAction.GiveCaptaincy, 3));
        Assert.True(Do(t, 1, LobbyAction.GiveCaptaincy, 3));
        Assert.Equal(3, t.Config.Lineup(0).Captain);
    }

    [Fact]
    public void LocalMusicIsChosenWithItsCaptainAndSurvivesAStateRoundTrip()
    {
        Lobby lobby = InTactics();
        const string key = "1234567890ABCDEF12345678-007";
        byte[] Payload(string id) => new byte[] { 0, 4 }.Concat(System.Text.Encoding.ASCII.GetBytes(id)).ToArray();
        Assert.NotEmpty(Edit(lobby, 3, MenuEditKind.Music, Payload(key)));
        Assert.NotEmpty(Edit(lobby, 1, MenuEditKind.Music, Payload(key.Replace("007", "000"))));
        Assert.Empty(Edit(lobby, 1, MenuEditKind.Music, Payload(key)));
        Assert.Equal(4, lobby.TakeMusic(_ => 0));
        Assert.Equal(0, lobby.TakeMusic(_ => 0));
        var state = (LobbyState)MessageCodec.Read(MessageCodec.ToBytes(lobby.State));
        Assert.Equal(key, state.MatchTrack);
        Assert.Equal(key, state.Tracks[0]);
        Assert.Empty(Edit(lobby, 2, MenuEditKind.Music, 1, 4));
        Assert.Equal(4, lobby.TakeMusic(_ => 1));
        Assert.Empty(lobby.State.MatchTrack);
    }

    [SkippableTheory]
    [InlineData(false, false, false)]
    [InlineData(true, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, false, false)]
    public void LocalTrackSelectionSurvivesKickoffAndRollback(bool custom, bool onHost, bool onGuest)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        string? mods = Environment.GetEnvironmentVariable("KUNIO_TEST_MUSIC_MODS");
        var installed = mods == null ? null : new MusicLibrary(mods);
        string key = installed == null ? "1234567890ABCDEF12345678-007" : installed.Tracks.Keys.First();
        var room = new ServerRoom.Room(latencyMs: 40, factory: (config, seed) => ClassicNetMatch.Create(rom, config, seed));
        NetClient Join(string name)
        {
            var transport = room.Network.CreateEndpoint();
            var client = new NetClient(transport, RoomKey.FromText(ServerRoom.Key), ServerRoom.Version,
                name, ServerRoom.PackHash, "classic", () => room.Network.Now, s => ClassicNetMatch.Create(rom, s.Config, s.Seed));
            room.Network.Connect(transport, room.ServerEnd);
            return client;
        }
        using var host = Join("host");
        using var guest = Join("guest");
        var first = new LobbyPilot(host, 1, 8);
        var second = new LobbyPilot(guest, 2, 3);
        var a = new Dictionary<int, ulong>();
        var b = new Dictionary<int, ulong>();
        host.MatchStarted += m => m.Session.StepConfirmed += (s, h) => a[s] = h;
        guest.MatchStarted += m => m.Session.StepConfirmed += (s, h) => b[s] = h;
        bool sent = false;
        room.Pump(10000, () =>
        {
            host.Tick((byte)((room.Network.Now / 137) % 2));
            guest.Tick((byte)((room.Network.Now / 193) % 2));
            if (custom && guest.Lobby is { Phase: LobbyPhase.Tactics } lobby && lobby.Tracks[1] != key)
            {
                if (!sent) guest.Edit(MenuEditKind.Music, [1, 4, .. System.Text.Encoding.ASCII.GetBytes(key)]);
                sent = true;
                return;
            }
            if (custom && host.Lobby is { Phase: LobbyPhase.Tactics } pending && pending.Tracks[1] != key) return;
            first.Step();
            second.Step();
        });
        void Check(NetClient peer, bool hasFile)
        {
            Assert.True(peer.Stage == NetClientStage.Match, peer.CloseText);
            Assert.Equal(custom ? key : "", peer.Lobby!.MatchTrack);
            Assert.Equal(0, peer.Match!.ResyncRequests);
            if (mods == null) return;
            var library = new MusicLibrary(hasFile ? mods : Path.Combine(mods, Guid.NewGuid().ToString("N")));
            Assert.Equal(custom && hasFile, library.Tracks.TryGetValue(peer.Lobby.MatchTrack, out var track));
            if (track != null) Assert.NotEmpty(library.Read(track));
        }
        Check(host, onHost);
        Check(guest, onGuest);
        Assert.True(host.Match!.Session.Rollbacks + guest.Match!.Session.Rollbacks > 0);
        int[] common = a.Keys.Intersect(b.Keys).ToArray();
        Assert.True(common.Length > 80);
        foreach (int step in common) Assert.Equal(a[step], b[step]);
    }

    [Fact]
    public void OnlyThePickersFieldTunesAreAccepted()
    {
        var lobby = InTactics();
        var tunes = Kunio.Game.Content.Packs.T358Music.List.Skip(1).ToHashSet();
        for (int id = 0; id <= 255; id++)
        {
            string error = Edit(lobby, 1, MenuEditKind.Music, 0, (byte)id);
            Assert.Equal(tunes.Contains((byte)id), error.Length == 0);
            Assert.Equal(tunes.Contains((byte)id) ? id : 0, lobby.TakeMusic(_ => 0));
        }
    }

    [Fact]
    public void TheCaptainsTunesGiveTheMatchsMusic()
    {
        // E25.s (developer 2026-12-15): both chose: one of the two at random; one chose: that one; none: the field's default (0).
        Lobby lobby = InTactics();
        Assert.Equal(0, lobby.TakeMusic(_ => 0));                                              // none
        Assert.Equal("only that side's captain", Edit(lobby, 3, MenuEditKind.Music, 0, 0x51));
        Assert.Equal("a tune 1-127", Edit(lobby, 1, MenuEditKind.Music, 0, 0x80));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.Music, 1, 0x52));
        Assert.Equal(new byte[] { 0, 0x52 }, lobby.State.Music);
        Assert.Equal(0x52, lobby.TakeMusic(_ => 0));                                           // one: his
        Assert.Equal(0, lobby.TakeMusic(_ => 0));                                              // nothing new: the tune stays
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Music, 0, 0x04));
        Assert.Equal(0x52, lobby.TakeMusic(_ => 1));                                           // both: the pick's
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Music, 0, 0x06));
        Assert.Equal(0x06, lobby.TakeMusic(n => { Assert.Equal(2, n); return 0; }));
    }

    [Fact]
    public void AResetNeedsBothCaptains()
    {
        Lobby lobby = NewLobby(4);
        Assert.Equal("", Pick(lobby, 0, 3, 2));
        Assert.Equal("", Pick(lobby, 1, 4, 1));
        Assert.True(Do(lobby, 1, LobbyAction.ResetAsk));
        Assert.Equal(0, lobby.State.Draft.ResetAskedBy);
        Assert.Equal("no reset to answer", Why(lobby, 1, LobbyAction.ResetAnswer, 1));
        Assert.Equal("a reset is asked", Why(lobby, 2, LobbyAction.ResetAsk));
        Assert.True(Do(lobby, 2, LobbyAction.ResetAnswer, 0));                                      // no
        Assert.Equal(-1, lobby.State.Draft.ResetAskedBy);
        Assert.True(Do(lobby, 1, LobbyAction.ResetAsk));
        Assert.True(Do(lobby, 2, LobbyAction.Return, 4));                                           // a change cancels the request
        Assert.Equal(-1, lobby.State.Draft.ResetAskedBy);
        Assert.Equal("", Pick(lobby, 1, 4, 1));                                                     // the owed pick
        Assert.True(Do(lobby, 1, LobbyAction.Select, 1));
        Assert.True(Do(lobby, 1, LobbyAction.Place, 0, 4));                                         // the captain moved
        Assert.True(Do(lobby, 2, LobbyAction.ResetAsk));
        Assert.True(Do(lobby, 1, LobbyAction.ResetAnswer, 1));
        LobbyDraft d = lobby.State.Draft;
        Assert.Equal(new byte[] { 3, 4 }, d.List.ToArray());
        Assert.Equal((1, 2, 0, -1), (d.At(0, 0), d.At(1, 0), d.Turn, d.ResetAskedBy));
        Assert.Equal((1, 1), (lobby.Config.Humans(0), lobby.Config.Humans(1)));
    }

    [Fact]
    public void ACaptainWhoLeavesTheRoomIsSucceeded()
    {
        Lobby lobby = NewLobby(4);
        Assert.Equal("", Pick(lobby, 0, 3, 1));
        Assert.Equal("", Pick(lobby, 1, 4, 1));
        lobby.Leave(1);                                                                             // the next of the own team
        Assert.Equal((3, 1), (lobby.State.Draft.Captain(0), lobby.HumanNumberOf(3)));
        Assert.Equal(2, lobby.Host);
        lobby.Leave(3);                                                                             // nobody left on side 0
        Assert.Equal(0, lobby.State.Draft.Captain(0));
        lobby.Join(5, "late");
        lobby.SetPeerInfo(5, Hash);
        Assert.Equal((5, 5), (lobby.State.Draft.Captain(0), lobby.State.Draft.At(0, 0)));          // a side without a captain takes one
    }

    [Fact]
    public void ASelectedPlayerWhoBecomesTheOtherCaptainIsNoLongerSelected()
    {
        Lobby lobby = NewLobby(3);
        Assert.True(Do(lobby, 1, LobbyAction.Select, 3));
        lobby.Leave(2);                                                                             // side 1 takes 3 from the list
        Assert.Equal((3, 0), (lobby.State.Draft.Captain(1), lobby.State.Draft.Selected(0)));
    }

    [Fact]
    public void TeamSelectGoesCaptainZeroThenCaptainOne()
    {
        Lobby lobby = NewLobby(3);
        Assert.Equal("", Pick(lobby, 0, 3, 5));
        DraftReady(lobby);
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.True(lobby.State.Slots[0].Captain);                                                 // number 1: captain of team 0

        Assert.Equal("only that side's captain", Edit(lobby, 3, MenuEditKind.TeamPick, 0, 4));
        Assert.Equal("side 0 picks first", Edit(lobby, 2, MenuEditKind.TeamPick, 1, 7));
        Assert.Equal("pick a team first", Why(lobby, 1, LobbyAction.Ready));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 4));
        Assert.Equal("side 0 picks first", Edit(lobby, 2, MenuEditKind.TeamPick, 1, 7));           // side 0's captain not ready yet
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.Equal("team not available", Edit(lobby, 2, MenuEditKind.TeamPick, 1, 4));           // same team not allowed
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.TeamPick, 1, 7));
        Assert.True(Do(lobby, 3, LobbyAction.Ready));
        Assert.True(Do(lobby, 2, LobbyAction.Ready));
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
        Assert.Equal((4, 7), (lobby.Config.Team(0), lobby.Config.Team(1)));
    }

    [Fact]
    public void TheHostDecidesForTheComputerSide()
    {
        var lobby = new Lobby(Hash, "room");
        lobby.Join(1, "host");
        lobby.SetPeerInfo(1, new byte[32]);                                                       // player 1 (host) only watches
        lobby.Join(2, "p2");
        lobby.SetPeerInfo(2, Hash);
        Assert.Equal((2, 0), (lobby.State.Draft.Captain(0), lobby.State.Draft.Captain(1)));
        DraftReady(lobby);
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.TeamPick, 0, 9));
        Assert.True(Do(lobby, 2, LobbyAction.Ready));
        Assert.Equal("only that side's captain", Edit(lobby, 2, MenuEditKind.TeamPick, 1, 3));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 1, 3));
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);                                          // the advance waits for a ready
        Assert.True(Do(lobby, 2, LobbyAction.NotReady));
        Assert.True(Do(lobby, 2, LobbyAction.Ready));
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
    }

    [Fact]
    public void LineupEditsFollowTheConsentFlag()
    {
        Lobby lobby = InTactics();
        TeamLineup l = lobby.Config.Lineup(0);                                                     // 1 at position 0, 3 in goal
        Assert.Equal(new byte[] { 1, 0, 0, 0, 0, 3 }, l.Controllers.ToArray());

        // The captain (1) moves itself and swaps two characters: fine.
        var self = new TeamLineup(Formation.F122, new byte[] { 1, 0, 2, 3, 4, 5 }, new byte[] { 0, 1, 0, 0, 0, 3 }, 1);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Lineup, LineupPayload(0, self)));
        Assert.Equal(Formation.F122, lobby.Config.Lineup(0).Formation);
        Assert.Equal(1, lobby.State.Draft.At(0, 1));                                               // the draft follows the line-up

        // Moving human 3 out of goal needs its consent (flag off).
        var other = new TeamLineup(Formation.F122, new byte[] { 1, 0, 2, 3, 4, 5 }, new byte[] { 0, 1, 3, 0, 0, 0 }, 1);
        Assert.Equal("moves another human without consent", Edit(lobby, 1, MenuEditKind.Lineup, LineupPayload(0, other)));
        Assert.Equal("only that side's captain", Edit(lobby, 3, MenuEditKind.Lineup, LineupPayload(0, self)));
        Assert.Equal("only that side's captain", Edit(lobby, 2, MenuEditKind.Lineup, LineupPayload(0, self)));
        var broken = new TeamLineup(Formation.F212, new byte[] { 0, 0, 2, 3, 4, 5 }, new byte[] { 0, 1, 0, 0, 0, 3 }, 1);
        Assert.StartsWith("invalid", Edit(lobby, 1, MenuEditKind.Lineup, LineupPayload(0, broken)));

        // With the flag on the captain may move others; it may also hand the captaincy to 3.
        Lobby free = InTactics(new MatchConfig(captainMayMoveHumans: true));
        var handOver = new TeamLineup(Formation.F212, new byte[] { 0, 1, 2, 3, 4, 5 }, new byte[] { 0, 1, 3, 0, 0, 0 }, 3);
        Assert.Equal("", Edit(free, 1, MenuEditKind.Lineup, LineupPayload(0, handOver)));
        Assert.True(free.State.Slots[2].Captain);
        Assert.False(free.State.Slots[0].Captain);
    }

    [Fact]
    public void StartNeedsTheHostAndEverybodyReady()
    {
        Lobby lobby = InTactics();
        Assert.Equal("not everybody is ready", Why(lobby, 1, LobbyAction.StartMatch));
        ReadyAll(lobby);
        Assert.Equal("only the host", Why(lobby, 2, LobbyAction.StartMatch));
        Assert.True(lobby.CanStart(out _));
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        Assert.Equal(LobbyPhase.Match, lobby.Phase);
        Assert.Equal("not in tactics", Why(lobby, 1, LobbyAction.StartMatch));
    }

    [Fact]
    public void StaleAndUnauthorisedEditsAreRejected()
    {
        Lobby lobby = NewLobby(2);
        byte[] settings = new MatchConfig(halfSeconds: 300, rain: 2, goalReplays: false, replaySeconds: GoalReplay.LastShot, replaySlowdown: 2).ToBytes();
        Assert.False(lobby.Edit(1, new MenuEdit(MenuEditKind.Settings, (ushort)(lobby.Revision - 1), settings), out string stale));
        Assert.Equal("stale", stale);
        Assert.Equal("only the host", Edit(lobby, 2, MenuEditKind.Settings, settings));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Settings, settings));
        Assert.False(lobby.Config.GoalReplays);
        Assert.Equal((GoalReplay.LastShot, 2), (lobby.Config.ReplaySeconds, lobby.Config.ReplaySlowdown));
        Assert.Equal((300, 2), (lobby.Config.HalfSeconds, lobby.Config.Rain));
        Assert.Equal((1, 1), (lobby.Config.Humans(0), lobby.Config.Humans(1)));                     // humans come from the draft
        Assert.StartsWith("invalid", Edit(lobby, 1, MenuEditKind.Settings, new byte[3]));
        Assert.Equal("not in team select", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 1));
        Assert.Equal("kits are chosen in team select and tactics", Edit(lobby, 1, MenuEditKind.Kit, 0, 0x5B, 0x11));
    }

    /// <summary>E23: the room's super shot rule (the host's setting or the server's option) survives the lobby's own edits; the host's
    /// settings edit carries its rule.</summary>
    [Fact]
    public void TheShotRuleIsTheRoomsUntilTheHostChangesIt()
    {
        Lobby lobby = NewLobby(2, new MatchConfig(humans0: 0, humans1: 0, shotRule: ShotRule.Original));
        Assert.Equal(ShotRule.Original, lobby.Config.ShotRule);
        Assert.Equal((1, 1, ShotRule.Original), (lobby.Config.Humans(0), lobby.Config.Humans(1), lobby.Config.ShotRule));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Settings, new MatchConfig(halfSeconds: 300).ToBytes()));
        Assert.Equal((300, ShotRule.Hack), (lobby.Config.HalfSeconds, lobby.Config.ShotRule));
        Assert.Equal(ShotRule.Hack, NewLobby(1).Config.ShotRule);
    }

    /// <summary>E32.f: the room's skill rule (the host's setting or the server's option) survives the lobby's own edits, apart from the
    /// shot rule; the host's settings edit carries its rule.</summary>
    [Fact]
    public void TheSkillRuleIsTheRoomsUntilTheHostChangesIt()
    {
        Lobby lobby = NewLobby(2, new MatchConfig(humans0: 0, humans1: 0, skillRule: SkillRule.Original));
        Assert.Equal((1, 1, SkillRule.Original, ShotRule.Hack), (lobby.Config.Humans(0), lobby.Config.Humans(1), lobby.Config.SkillRule, lobby.Config.ShotRule));
        Assert.Equal(SkillRule.Original, lobby.State.Config.SkillRule);                     // what the guests are sent
        Assert.Equal("", Edit(lobby, lobby.Host, MenuEditKind.Settings,
            new MatchConfig(halfSeconds: 300, shotRule: ShotRule.Original, skillRule: SkillRule.Hack).ToBytes()));
        Assert.Equal((300, ShotRule.Original, SkillRule.Hack), (lobby.Config.HalfSeconds, lobby.Config.ShotRule, lobby.Config.SkillRule));
        Assert.Equal(SkillRule.Hack, NewLobby(1).Config.SkillRule);
    }

    // E20.k: a kit table whose shirts clash when their shirt nibbles are equal; a random pick is the next shirt (keeper 0x22); the
    // match's kits carry the field bytes in the shirt's red (screen side 0, then 1).
    private static readonly KitTable Table = new KitTable(
        (a, b) => KitPick.Shirt(a) == KitPick.Shirt(b),
        (opponent, seed) => new KitPick(KitPick.Of(KitPick.Shirt(opponent.Field) + 1, 0), 0x22),
        (side0, side1) => new MatchKits(Shirt(side0.Field), Shirt(side0.Keeper), Shirt(side1.Field), Shirt(side1.Keeper)));

    private static Kit Shirt(byte value) => Kit.Original.With(KitRole.Shirt, KitColour.Rgb(value, 0, 0));

    [Fact]
    public void CaptainsSendKitPicksInTeamSelectAndTactics()
    {
        Lobby lobby = NewLobby(3);                                                      // captains: number 1 (player 1), number 2 (player 2)
        lobby.KitTable = Table;
        Assert.Equal("", Pick(lobby, 0, 3, 5));
        DraftReady(lobby);
        Assert.Equal((KitPick.Default(0), KitPick.Default(1)), (lobby.Pick(0), lobby.Pick(1)));   // the sides' defaults
        Assert.Equal("pick a team first", Edit(lobby, 1, MenuEditKind.Kit, 0, 0x5B, 0x11));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 4));
        Assert.Equal("only that side's captain", Edit(lobby, 3, MenuEditKind.Kit, 0, 0x5B, 0x11));
        Assert.Equal("only that side's captain", Edit(lobby, 1, MenuEditKind.Kit, 1, 0x5B, 0x11));
        Assert.Equal("no such side", Edit(lobby, 1, MenuEditKind.Kit, 2, 0x5B, 0x11));
        Assert.StartsWith("payload", Edit(lobby, 1, MenuEditKind.Kit, 0, 0x5B));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Kit, 0, 0x5B, 0x11));
        Assert.Equal(new KitPick(0x5B, 0x11), lobby.Pick(0));
        Assert.Equal(new KitPick(0x5B, 0x11), lobby.State.Pick(0));                    // broadcast in LobbyState
        Assert.Equal(KitColour.Rgb(0x5B, 0, 0), lobby.Kits.For(0, false)[KitRole.Shirt]);  // the match's kits from the table
        Assert.True(Do(lobby, 1, LobbyAction.Ready));

        // Side 1 wears side 0's shirt: everybody ready, but the lobby holds in Team select until a captain changes.
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.TeamPick, 1, 7));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.Kit, 1, 0x0B, 0x00));
        Assert.True(lobby.KitClash);
        Assert.True(lobby.State.KitClash);
        Assert.True(Do(lobby, 3, LobbyAction.Ready));
        Assert.True(Do(lobby, 2, LobbyAction.Ready));
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.Kit, 1, 0x0C, 0x00));             // another shirt: on to Tactics
        Assert.False(lobby.KitClash);
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
        Assert.Equal((new KitPick(0x5B, 0x11), new KitPick(0x0C, 0x00)), (lobby.Pick(0), lobby.Pick(1)));   // kept into Tactics

        // Tactics: a clash refuses the start.
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Kit, 0, 0x0C, 0x11));
        ReadyAll(lobby);
        Assert.Equal("kits clash", Why(lobby, 1, LobbyAction.StartMatch));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Kit, 0, 0x0D, 0x11));
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        Assert.Equal("kits are chosen in team select and tactics", Edit(lobby, 1, MenuEditKind.Kit, 0, 0x00, 0x00));
        lobby.FinishMatch(0);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.NextGame, 0));
        Assert.Equal((KitPick.Default(0), KitPick.Default(1)), (lobby.Pick(0), lobby.Pick(1)));   // a new game: defaults again
    }

    [Theory]
    [InlineData(0xF1, 0x04)] // field / field
    [InlineData(0xF2, 0x04)] // keeper / field
    [InlineData(0x03, 0xF1)] // field / keeper
    [InlineData(0x03, 0xF2)] // keeper / keeper
    public void SameTeamStillRequiresDistinctOpposingShirts(byte field, byte keeper)
    {
        Lobby lobby = NewLobby(2, new MatchConfig(allowSameTeam: true));
        lobby.KitTable = Table;
        DraftReady(lobby);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 4));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Kit, 0, 1, 2));
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.TeamPick, 1, 4));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.Kit, 1, field, keeper));
        Assert.True(Do(lobby, 2, LobbyAction.Ready));
        Assert.True(lobby.State.KitClash);
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.Kit, 1, 3, 3));
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
        Assert.Equal((4, 4), (lobby.Config.Team(0), lobby.Config.Team(1)));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.Kit, 1, field, keeper));
        ReadyAll(lobby);
        Assert.Equal("kits clash", Why(lobby, 1, LobbyAction.StartMatch));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.Kit, 1, 3, 4));
        ReadyAll(lobby);
        Assert.True(lobby.CanStart(out _));
    }

    [Fact]
    public void AComputerSideTakesAKitThatDoesNotClash()
    {
        Lobby lobby = NewLobby(1, new MatchConfig(hostTeam: 1));                        // config team 1 (the computer's) on the left
        lobby.KitTable = Table;
        DraftReady(lobby);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 4));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Kit, 0, 0x5B, 0x11));
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 1, 7));                 // the host picks the computer's team
        Assert.Equal(new KitPick(0x0C, 0x22), lobby.Pick(1));                           // random against shirt B
        Assert.Equal(KitColour.Rgb(0x0C, 0, 0), lobby.Kits.For(0, false)[KitRole.Shirt]);  // config team 1 on screen side 0
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Kit, 0, 0x0C, 0x11));             // the captain takes the computer's shirt
        Assert.False(lobby.KitClash);
        Assert.Equal(new KitPick(0x0D, 0x22), lobby.Pick(1));                           // the computer moves aside
        ReadyAll(lobby);
        Assert.True(lobby.CanStart(out _));
    }

    [Fact]
    public void IndexFallbackAvoidsBothShirtsWhenServerHasNoPalette()
    {
        var other = new KitPick(0x10, 0x21);
        var table = KitTable.ByIndex;
        Assert.True(table.Clashes(other, new KitPick(3, 0x30)));
        Assert.True(table.Clashes(other, new KitPick(1, 0x34)));
        for (uint seed = 0; seed <= ushort.MaxValue; seed++)
            Assert.False(table.Clashes(other, table.RandomAgainst(other, seed)));
    }

    [Fact]
    public void WithoutAKitTablePicksGoOutAsChosen()
    {
        Lobby lobby = InTactics();
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Kit, 0, 0x3A, 0x00));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.Kit, 1, 0x3A, 0x00));
        Assert.False(lobby.KitClash);
        Assert.Equal(MatchKits.Original.ToBytes(), lobby.Kits.ToBytes());
        ReadyAll(lobby);
        Assert.True(lobby.CanStart(out _));
    }

    [Fact]
    public void KickAndHostHandover()
    {
        Lobby lobby = NewLobby(3);
        var kicked = new List<int>();
        lobby.Kicked += kicked.Add;
        Assert.Equal("only the host", Why(lobby, 2, LobbyAction.Kick, 3));
        Assert.Equal("no such player", Why(lobby, 1, LobbyAction.Kick, 1));
        Assert.True(Do(lobby, 1, LobbyAction.Kick, 2));
        Assert.Equal(new[] { 2 }, kicked);
        Assert.False(lobby.HasPlayer(2));
        Assert.Equal(3, lobby.HolderOf(2));                                                         // side 1 takes the list's player

        lobby.Leave(1);
        Assert.Equal(3, lobby.Host);
        Assert.Equal(3, lobby.State.HostPlayerId);
    }

    [Fact]
    public void LeavingBeforeTheMatchGoesBackToTheRoomDuringItReserves()
    {
        Lobby lobby = InTactics();
        lobby.Leave(3);
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        Assert.Equal(1, lobby.Config.Humans(0));

        lobby = InTactics();
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        lobby.Leave(3);                                                                            // number 3 is kept for a reconnect
        Assert.Equal((LobbyPhase.Match, 2, 0), (lobby.Phase, lobby.Config.Humans(0), lobby.HolderOf(3)));
        lobby.FinishMatch(1);
        Assert.Equal((LobbyPhase.Result, 1, 1), (lobby.Phase, lobby.Series.Wins(1), lobby.Series.Games));
        Assert.Equal("only the host", Edit(lobby, 2, MenuEditKind.NextGame, 0));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.NextGame, 0));
        Assert.Equal(LobbyPhase.Room, lobby.Phase);                                                // an empty number: back to the room
        Assert.Equal(1, lobby.Config.Humans(0));
        Assert.Equal(1, lobby.Series.Games);                                                       // the series goes on
    }

    [Fact]
    public void AnEmptiedResultGoesBackToTheDraftWithANewSeries()
    {
        // E25.v (developer's report 2026-12-15): everybody left after the match; the next day the room still showed the result.
        Lobby lobby = InTactics();
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        lobby.FinishMatch(0);
        lobby.Leave(1);
        lobby.Leave(2);
        Assert.Equal(LobbyPhase.Result, lobby.Phase);                                              // one is still there
        lobby.Leave(3);
        Assert.Equal((LobbyPhase.Room, 0, 0, 0), (lobby.Phase, lobby.Series.Games, lobby.Config.Humans(0), lobby.Config.Humans(1)));
        Assert.Equal((0, 0), (lobby.State.Draft.Captain(0), lobby.State.Draft.Captain(1)));

        lobby.Join(7, "p7");                                                                       // the next day: captains again
        lobby.SetPeerInfo(7, Hash);
        lobby.Join(8, "p8");
        lobby.SetPeerInfo(8, Hash);
        Assert.Equal((7, 8), (lobby.State.Draft.Captain(0), lobby.State.Draft.Captain(1)));
        Assert.Equal(7, lobby.Host);
    }

    [Fact]
    public void AutobanIsDrawnOnceBeforeTheFirstGame()
    {
        Lobby lobby = NewLobby(2, new MatchConfig(autoban: true, autobanCount: 3));
        Assert.Equal("autoban is drawn before the first game", Edit(lobby, 1, MenuEditKind.Autoban));
        DraftReady(lobby);
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.Autoban));                                     // captain of side 1
        Assert.Equal(3, Enumerable.Range(0, MatchConfig.TeamCount).Count(lobby.Series.IsBanned));
        int banned = Enumerable.Range(0, MatchConfig.TeamCount).First(lobby.Series.IsBanned);
        Assert.Equal("team not available", Edit(lobby, 1, MenuEditKind.TeamPick, 0, (byte)banned));
    }

    [Fact]
    public void RevisionIncrements()
    {
        Lobby lobby = NewLobby(2);
        ushort r = lobby.Revision;
        Assert.Equal(r, lobby.State.Revision);
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.Equal(r + 1, lobby.Revision);
        Assert.False(Do(lobby, 2, LobbyAction.StartMatch));                                         // refused: no change
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Settings, new MatchConfig(wind: 3).ToBytes()));
        Assert.Equal(r + 2, lobby.Revision);
        lobby.Join(3, "late");
        Assert.Equal(r + 3, lobby.Revision);
        Assert.Equal(lobby.Revision, lobby.State.Revision);
        Assert.Equal(3, lobby.State.Config.Wind);
    }

    [Theory]
    [InlineData(2, "001100")]
    [InlineData(1, "010101")]
    [InlineData(3, "000111")]
    [InlineData(0, "000000")]
    public void MinibattleRotatesHomeCaptainAndKeepsTwelveNumbers(int interval, string turns)
    {
        var lobby = NewLobby(13);
        for (int id = 3; id <= 12; id++) Assert.Equal("", Pick(lobby, (id - 1) % 2, id, (id - 1) / 2));
        Assert.Equal(2, lobby.State.HostInterval);
        if (interval != 2)
            Assert.Equal("", Edit(lobby, 1, MenuEditKind.Settings, MenuEdit.SettingsPayload(lobby.Config, interval)));
        DraftReady(lobby);
        for (int i = 0; i < turns.Length; i++)
        {
            int home = turns[i] - '0';
            var state = (LobbyState)MessageCodec.Read(MessageCodec.ToBytes(lobby.State));
            Assert.Equal(interval, state.HostInterval);
            Assert.Equal(1, state.HostPlayerId);
            Assert.Equal(home, state.Config.HostTeam);
            Assert.Equal(i, state.Series.Games);
            Assert.Equal(LobbyPhase.TeamSelect, state.Phase);
            Assert.Equal(new byte[] { 1, 3, 5, 7, 9, 11 }, state.Config.Lineup(0).Controllers.ToArray());
            Assert.Equal(new byte[] { 2, 4, 6, 8, 10, 12 }, state.Config.Lineup(1).Controllers.ToArray());
            for (int n = 1; n <= 12; n++) Assert.Equal(n, lobby.HolderOf(n));

            var settings = new MatchConfig(hostTeam: home, rain: i % 5, botSpeed: home == 0 ? BotSpeed.Hard : BotSpeed.R5);
            var data = MenuEdit.SettingsPayload(settings, interval);
            for (int player = 1; player <= 13; player++)
            {
                bool allowed = interval > 0 && player == home + 1;
                Assert.Equal(allowed, state.CanEditConditions(player));
                if (!allowed) Assert.NotEmpty(Edit(lobby, player, MenuEditKind.Settings, data));
            }
            if (interval > 0)
            {
                Assert.NotEmpty(Edit(lobby, home + 1, MenuEditKind.Settings, MenuEdit.SettingsPayload(settings, 0)));
                Assert.NotEmpty(Edit(lobby, home + 1, MenuEditKind.Settings, new MatchConfig(hostTeam: home ^ 1).ToBytes()));
                Assert.NotEmpty(Edit(lobby, home + 1, MenuEditKind.Settings, new MatchConfig(hostTeam: home, winTarget: 1).ToBytes()));
                Assert.Equal("", Edit(lobby, home + 1, MenuEditKind.Settings, data));
                Assert.Equal(i % 5, lobby.Config.Rain);
                Assert.Equal(settings.BotSpeed, lobby.Config.BotSpeed);
            }
            Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 0));
            Assert.True(Do(lobby, 1, LobbyAction.Ready));
            Assert.Equal("", Edit(lobby, 2, MenuEditKind.TeamPick, 1, 13));
            Assert.NotEmpty(Edit(lobby, home + 1, MenuEditKind.Settings, data));
            ReadyAll(lobby);
            Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
            ReadyAll(lobby);
            Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
            Assert.Equal(home, lobby.Config.HostTeam);
            Assert.Equal(0, lobby.Config.Team(0));
            Assert.Equal(13, lobby.Config.Team(1));
            lobby.FinishMatch(i % 3 - 1);
            Assert.Equal(home, lobby.State.Config.HostTeam);
            Assert.Equal("", Edit(lobby, 1, MenuEditKind.NextGame, (byte)(i == turns.Length - 1 ? 1 : 0)));
        }
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        Assert.Equal(0, lobby.Series.Games);
        Assert.Equal(0, lobby.Config.HostTeam);
        Assert.Equal(interval, lobby.State.HostInterval);
    }

    [Fact]
    public void TheHomeTurnFollowsTheActualCaptainAfterAHandover()
    {
        var lobby = NewLobby(3);
        Assert.Equal("", Pick(lobby, 0, 3, 5));
        DraftReady(lobby);
        Assert.True(lobby.State.CanEditConditions(1));
        Assert.True(Do(lobby, 1, LobbyAction.GiveCaptaincy, 3));
        Assert.Equal(1, lobby.State.HostPlayerId);
        Assert.False(lobby.State.CanEditConditions(1));
        Assert.True(lobby.State.CanEditConditions(3));
        var conditions = MenuEdit.SettingsPayload(new MatchConfig(wind: 4), 2);
        Assert.NotEmpty(Edit(lobby, 1, MenuEditKind.Settings, conditions));
        Assert.Equal("", Edit(lobby, 3, MenuEditKind.Settings, conditions));
        Assert.Equal(4, lobby.State.Config.Wind);
        Assert.Equal(3, lobby.State.Config.Lineup(0).Captain);
        Assert.Equal("", Edit(lobby, 3, MenuEditKind.TeamPick, 0, 4));
        Assert.False(lobby.State.CanEditConditions(3));
    }

    [Fact]
    public void OwnerActsForComputerAndWinningTheSeriesStartsAgainOnTeamOne()
    {
        var lobby = NewLobby(1, new MatchConfig(winTarget: 1));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Settings, MenuEdit.SettingsPayload(lobby.Config, 1)));
        DraftReady(lobby);
        for (int game = 0; game <= 1; game++)
        {
            Assert.Equal(game, lobby.Config.HostTeam);
            Assert.True(lobby.State.CanEditConditions(1));
            Assert.Equal("", Edit(lobby, 1, MenuEditKind.Settings, MenuEdit.SettingsPayload(lobby.Config, 1)));
            Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 4));
            Assert.True(Do(lobby, 1, LobbyAction.Ready));
            Assert.False(lobby.State.NeedsComputerConfirmation(1));
            Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 1, 7));
            Assert.True(lobby.State.NeedsComputerConfirmation(1));
            Assert.False(lobby.State.NeedsComputerConfirmation(2));
            Assert.True(Do(lobby, 1, LobbyAction.Ready));
            Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
            Assert.False(lobby.State.NeedsComputerConfirmation(1));
            ReadyAll(lobby);
            Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
            lobby.FinishMatch(game == 0 ? -1 : 1);
            Assert.True(lobby.NextGame(false, out _));
        }
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        Assert.Equal(0, lobby.Series.Games);
        Assert.Equal(0, lobby.Config.HostTeam);
        Assert.Equal(1, lobby.HostInterval);
    }

    [Theory]
    [InlineData(LobbyPhase.Result)]
    [InlineData(LobbyPhase.Room)]
    [InlineData(LobbyPhase.TeamSelect)]
    [InlineData(LobbyPhase.Tactics)]
    [InlineData(LobbyPhase.Match)]
    public void EarlyFinishPreservesTwoCompletedGamesAndRequiresBothCaptains(LobbyPhase phase)
    {
        var lobby = InTactics();
        void Start()
        {
            ReadyAll(lobby);
            Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        }
        void PickTeams(byte first, byte second)
        {
            Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, first));
            Assert.True(Do(lobby, 1, LobbyAction.Ready));
            Assert.Equal("", Edit(lobby, 2, MenuEditKind.TeamPick, 1, second));
            Assert.True(Do(lobby, 2, LobbyAction.Ready));
            Assert.True(Do(lobby, 3, LobbyAction.Ready));
        }
        LobbyState Broadcast() => (LobbyState)MessageCodec.Read(MessageCodec.ToBytes(lobby.State));
        string Vote(int id, ReturnAction action) => Edit(lobby, id, MenuEditKind.ReturnToTeams, (byte)action);
        Start();
        lobby.FinishMatch(0);
        Assert.True(lobby.NextGame(false, out _));
        PickTeams(3, 5);
        Start();
        lobby.FinishMatch(1);
        if (phase != LobbyPhase.Result) Assert.True(lobby.NextGame(false, out _));
        if (phase == LobbyPhase.Room) lobby.Leave(3); // Reopen the draft between games.
        if (phase is LobbyPhase.Match or LobbyPhase.Tactics) PickTeams(1, 2);
        if (phase == LobbyPhase.Match) Start();
        Assert.Equal(phase, lobby.Phase);
        Assert.NotEmpty(Vote(3, ReturnAction.EndSeries));
        Assert.Equal("", Vote(2, ReturnAction.EndSeries));
        Assert.Equal(ReturnAction.EndSeries, Broadcast().RequestedAction);
        if (phase == LobbyPhase.Result)
        {
            Assert.NotEmpty(Edit(lobby, 1, MenuEditKind.NextGame, 0));
            Assert.NotEmpty(Edit(lobby, 1, MenuEditKind.NextGame, 1));
        }
        Assert.NotEmpty(Vote(2, ReturnAction.Accept));
        Assert.NotEmpty(Vote(3, ReturnAction.Accept));
        Assert.Equal("", Vote(1, ReturnAction.Decline));
        Assert.Equal(phase, lobby.Phase);
        Assert.False(Broadcast().EndedEarly);
        Assert.Equal("", Vote(1, ReturnAction.EndSeries));
        Assert.Equal("", Vote(2, ReturnAction.Accept));
        var final = Broadcast();
        Assert.Equal(LobbyPhase.Result, final.Phase);
        Assert.True(final.EndedEarly && final.SeriesOver);
        Assert.Equal(0, final.ReturnAskedBy);
        Assert.False(final.CanEndSeries(1));
        Assert.Equal((2, 1, 1), (final.Series.Games, final.Series.Wins(0), final.Series.Wins(1)));
        Assert.True(final.Series.IsUsed(0, 4) && final.Series.IsUsed(1, 5));
        Assert.False(final.Series.IsUsed(0, 1) || final.Series.IsUsed(1, 2));
        Assert.NotEmpty(Vote(1, ReturnAction.EndSeries));
        Assert.True(lobby.NextGame(false, out _));
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        Assert.False(Broadcast().EndedEarly);
        Assert.False(Broadcast().CanEndSeries(1));
        Assert.Equal(0, lobby.Series.Games);
    }

    [Fact]
    public void SoloCaptainCanEndBeforeFirstKickoffWithoutAResult()
    {
        var lobby = NewLobby(1);
        DraftReady(lobby);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.ReturnToTeams, (byte)ReturnAction.EndSeries));
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        Assert.False(lobby.State.SeriesOver);
        Assert.Equal(0, lobby.Series.Games);
        DraftReady(lobby);
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
    }

    [Fact]
    public void FullTimeInvalidatesThePendingEndVote()
    {
        var lobby = InTactics();
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.ReturnToTeams, (byte)ReturnAction.EndSeries));
        lobby.FinishMatch(-1);
        Assert.Equal(0, lobby.State.ReturnAskedBy);
        Assert.NotEmpty(Edit(lobby, 2, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Accept));
        Assert.Equal(1, lobby.Series.Games);
        Assert.False(lobby.State.EndedEarly);
    }

    [Fact]
    public void ReturnPreservesTheCurrentTurnAndAllSeriesData()
    {
        var lobby = NewLobby(3, new MatchConfig(autoban: true, autobanCount: 2));
        Assert.Equal("", Pick(lobby, 0, 3, 5));
        DraftReady(lobby);
        for (int i = 0; i < 4; i++)
        {
            var before = lobby.Series.ToBytes();
            int[] teams = Enumerable.Range(0, MatchConfig.TeamCount).Where(t => !lobby.Series.IsBanned(t)).Take(2).ToArray();
            Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, (byte)teams[0]));
            Assert.True(Do(lobby, 1, LobbyAction.Ready));
            Assert.Equal("", Edit(lobby, 2, MenuEditKind.TeamPick, 1, (byte)teams[1]));
            ReadyAll(lobby);
            ReadyAll(lobby);
            Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
            if (i is 1 or 2)
            {
                lobby.FinishMatch(i - 1);
                Assert.True(lobby.NextGame(false, out _));
                continue;
            }
            Assert.NotEmpty(Edit(lobby, 3, MenuEditKind.ReturnToTeams, 0));
            Assert.Equal("", Edit(lobby, 2, MenuEditKind.ReturnToTeams, 0));
            Assert.NotEmpty(Edit(lobby, 3, MenuEditKind.ReturnToTeams, 1));
            Assert.Equal("", Edit(lobby, 1, MenuEditKind.ReturnToTeams, 1));
            Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
            Assert.Equal(before, lobby.Series.ToBytes());
            Assert.Equal(i == 3 ? 1 : 0, lobby.Config.HostTeam);
            Assert.True(lobby.State.CanEditConditions(i == 3 ? 2 : 1));
            Assert.Equal(3, lobby.HolderOf(3));
        }
    }

    [Fact]
    public void ReturnAgainstComputerDoesNotWaitForAnEmptySide()
    {
        var lobby = NewLobby(1);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Settings, MenuEdit.SettingsPayload(lobby.Config, 0)));
        DraftReady(lobby);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 3));
        ReadyAll(lobby);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 1, 5));
        ReadyAll(lobby);
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Request));
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.Equal(0, lobby.Series.Games);
        Assert.Equal(0, lobby.HostInterval);
        Assert.True(lobby.State.CanEditConditions(1));
    }

    [Theory]
    [InlineData(MatchMode.PenaltyTournament)]
    [InlineData(MatchMode.PenaltyTraining)]
    public void PenaltyModesDoNotOfferReturn(MatchMode mode)
    {
        var lobby = InTactics(new MatchConfig(mode: mode));
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        Assert.False(lobby.State.CanRequestReturn(1));
        Assert.False(lobby.State.CanEndSeries(1));
        Assert.NotEmpty(Edit(lobby, 1, MenuEditKind.ReturnToTeams, (byte)ReturnAction.EndSeries));
        Assert.NotEmpty(Edit(lobby, 1, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Request));
        Assert.Equal(LobbyPhase.Match, lobby.Phase);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExpiringVotePreservesOnlyAcceptedInvitations(bool accept)
    {
        var lobby = InTactics();
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        lobby.Join(4, "fan", spectator: true);
        lobby.SetPeerInfo(4, Hash);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.SeatInvite, 0, 4, 2));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Rematch));
        if (accept) Assert.Equal("", Edit(lobby, 4, MenuEditKind.SeatInvite, 1));
        Assert.Equal(2, lobby.State.ReturnAskedBy);
        Assert.NotNull(lobby.State.Invitation);

        lobby.ExpireReturn(Lobby.ReturnTimeoutMs);
        Assert.Equal(0, lobby.State.ReturnAskedBy);
        if (accept) Assert.True(lobby.State.Invitation is { Accepted: true });
        else Assert.Null(lobby.State.Invitation);
        Assert.NotEmpty(Edit(lobby, 1, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Accept));
        Assert.Equal(LobbyPhase.Match, lobby.Phase);
    }

    [Fact]
    public void NoInvitesToReservedSeatsOrIncompatibleWatchersAndOldConsentExpires()
    {
        var lobby = InTactics(new MatchConfig(hostTeam: 1));
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        lobby.Leave(3);
        lobby.Join(4, "fan", spectator: true);
        lobby.SetPeerInfo(4, new byte[32]);
        const MenuEditKind invite = MenuEditKind.SeatInvite;
        Assert.NotEmpty(Edit(lobby, 1, invite, 0, 4, 2));
        lobby.SetPeerInfo(4, Hash);
        Assert.NotEmpty(Edit(lobby, 1, invite, 0, 4, 5));
        Assert.Equal(3, lobby.Config.Lineup(0).Controllers[5]);
        Assert.Equal("", Edit(lobby, 1, invite, 0, 4, 2));
        lobby.ExpireReturn(Lobby.ReturnTimeoutMs);
        Assert.Null(lobby.State.Invitation);
        Assert.NotEmpty(Edit(lobby, 4, invite, 1));
        Assert.Equal("", Edit(lobby, 1, invite, 0, 4, 2));
        Assert.Equal("", Edit(lobby, 4, invite, 1));
        lobby.Leave(1);
        Assert.Null(lobby.State.Invitation);
        Assert.True(lobby.IsSpectator(4));
    }

    [Fact]
    public void CaptainsOwnTheirLevelsAndRoomSettingsCannotOverwriteTheOtherTeam()
    {
        var lobby = InTactics();
        const MenuEditKind bots = MenuEditKind.BotLevels;
        Assert.NotEmpty(Edit(lobby, 3, bots, 0, 0, 1, 2, 3, 4, 5));
        Assert.NotEmpty(Edit(lobby, 1, bots, 1, 0, 1, 2, 3, 4, 5));
        Assert.NotEmpty(Edit(lobby, 2, bots, 1, 0, 1, 2, 3, 4, 6));
        Assert.NotEmpty(Edit(lobby, 2, bots, 1, 0, 1, 2, 3, 4));
        Assert.Equal("", Edit(lobby, 1, bots, 0, 0, 1, 2, 3, 4, 5));
        Assert.Equal("", Edit(lobby, 2, bots, 1, 0, 5, 4, 3, 2, 1));
        ReadyAll(lobby);
        Assert.NotEmpty(Edit(lobby, 2, bots, 1, 0, 0, 0, 0, 0, 0));
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        Assert.NotEmpty(Edit(lobby, 1, bots, 0, 0, 0, 0, 0, 0, 0));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.ReturnToTeams, 0));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.ReturnToTeams, 1));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Settings, new MatchConfig(botSpeed: BotSpeed.Hard).ToBytes()));
        Assert.Equal(BotSpeed.Hard, lobby.Config.BotAt(1, 0));
        Assert.Equal(BotSpeed.Prime, lobby.Config.BotAt(0, 4));
        Assert.Equal(BotSpeed.R5, lobby.Config.BotAt(1, 1));
        Assert.Equal(BotSpeed.Normal, lobby.Config.BotAt(1, 5));
    }

    [Fact]
    public void ADisconnectedLastNumberBecomesAiWithoutReturningToTheDraft()
    {
        var lobby = InTactics();
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        lobby.Leave(3);
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Request));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Accept));
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.Equal(1, lobby.HolderOf(1));
        Assert.Equal(2, lobby.HolderOf(2));
        Assert.Equal(1, lobby.Config.Humans(0));
        Assert.Equal(TeamLineup.Ai, lobby.Config.Lineup(0).Controllers[5]);
        Assert.True(lobby.State.Reselecting);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 3));
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.TeamPick, 1, 5));
        Assert.True(Do(lobby, 2, LobbyAction.Ready));
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
    }

    [Fact]
    public void FirstGameRetryLocksTheDrawEvenWhenTheDraftReopens()
    {
        var lobby = InTactics();
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Request));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Accept));
        var original = lobby.Series.ToBytes();
        lobby.Leave(3);
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        var changed = new MatchConfig(autoban: true, autobanCount: 3);
        Assert.NotEmpty(Edit(lobby, 1, MenuEditKind.Settings, changed.ToBytes()));
        Assert.False(lobby.ChangeSettings(changed, out _));
        Assert.NotEmpty(Edit(lobby, 1, MenuEditKind.Settings, new MatchConfig(allowSameTeam: true).ToBytes()));
        Assert.NotEmpty(Edit(lobby, 1, MenuEditKind.Settings, MenuEdit.SettingsPayload(lobby.Config, 1)));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Settings, new MatchConfig(rain: 2).ToBytes()));
        var snapshot = (LobbyState)MessageCodec.Read(MessageCodec.ToBytes(lobby.State));
        Assert.True(snapshot.Reselecting);
        Assert.Equal(0, snapshot.Config.AutobanCount);
        var recovered = NewLobby(0);
        recovered.Restore(snapshot);
        foreach (int id in new[] { 1, 2 })
        {
            recovered.Join(id, "p" + id);
            recovered.SetPeerInfo(id, Hash);
        }
        Assert.False(recovered.ChangeSettings(changed, out _));
        DraftReady(recovered);
        Assert.Equal(LobbyPhase.TeamSelect, recovered.Phase);
        Assert.Equal(original, recovered.Series.ToBytes());
        Assert.Equal(2, recovered.Config.Rain);
    }

    [Fact]
    public void InternalVacancyNeedsRosterReviewButDoesNotDrawNewBans()
    {
        var lobby = NewLobby(5, new MatchConfig(autoban: true, autobanCount: 3));
        Assert.Equal("", Pick(lobby, 0, 3, 1));
        Assert.Equal("", Pick(lobby, 1, 4, 1));
        Assert.Equal("", Pick(lobby, 0, 5, 2));
        DraftReady(lobby);
        byte[] before = lobby.Series.ToBytes();
        int[] clubs = Enumerable.Range(0, MatchConfig.TeamCount).Where(t => !lobby.Series.IsBanned(t)).Take(2).ToArray();
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, (byte)clubs[0]));
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.TeamPick, 1, (byte)clubs[1]));
        ReadyAll(lobby);
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        lobby.Leave(3);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Request));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.ReturnToTeams, (byte)ReturnAction.Accept));
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        Assert.Equal(5, lobby.HolderOf(3));
        Assert.Equal(4, lobby.HolderOf(4));
        Assert.False(lobby.ChangeSettings(new MatchConfig(), out _));
        Assert.Equal(3, lobby.Config.AutobanCount);
        DraftReady(lobby);
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.True(lobby.State.Reselecting);
        Assert.Equal(before, lobby.Series.ToBytes());
    }

    [Fact]
    public void ReturnCannotTreatADroppedCaptainAsAComputer()
    {
        var lobby = InTactics();
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.ReturnToTeams, 0));
        lobby.Leave(2);
        Assert.Equal(0, lobby.State.ReturnAskedBy);
        Assert.NotEmpty(Edit(lobby, 1, MenuEditKind.ReturnToTeams, 0));
        Assert.Equal(LobbyPhase.Match, lobby.Phase);
    }

    [Fact]
    public void RotationRejectsInvalidSettingsAndDoesNotAdvanceOnAbandon()
    {
        var lobby = NewLobby(2);
        var bad = MenuEdit.SettingsPayload(lobby.Config, Series.MaxHostInterval);
        bad[^1]++;
        Assert.NotEmpty(Edit(lobby, 1, MenuEditKind.Settings, bad));
        Assert.Equal(2, lobby.HostInterval);
        Assert.Throws<ArgumentOutOfRangeException>(() => MenuEdit.SettingsPayload(lobby.Config, 100));
        var state = MessageCodec.ToBytes(lobby.State);
        state[1 + 2 + 24 + 1 + 32 + MatchConfig.Size + Series.Size + lobby.Kits.ByteCount + 4] = 100;
        Assert.Throws<FormatException>(() => MessageCodec.Read(state));
        var playing = InTactics();
        ReadyAll(playing);
        Assert.True(Do(playing, 1, LobbyAction.StartMatch));
        playing.AbandonMatch();
        Assert.Equal(0, playing.Config.HostTeam);
        Assert.Equal(0, playing.Series.Games);
    }

    [Fact]
    public void TwelvePlayersPlayASeries()
    {
        Lobby lobby = NewLobby(13);                                                                // 12 players and a spectator
        for (int id = 3; id <= 12; id++) Assert.Equal("", Pick(lobby, (id - 1) % 2, id, (id - 1) / 2));   // in turns
        Assert.Equal((6, 6), (lobby.Config.Humans(0), lobby.Config.Humans(1)));
        Assert.Equal("position taken", Pick(lobby, 0, 13, 3));                                     // 13 watches
        Assert.True(Enumerable.Range(1, 12).All(n => lobby.HolderOf(n) == n));

        DraftReady(lobby);
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 0));
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.TeamPick, 1, 13));
        ReadyAll(lobby);
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
        Assert.Equal(new byte[] { 1, 3, 5, 7, 9, 11 }, lobby.Config.Lineup(0).Controllers.ToArray());
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        lobby.FinishMatch(0);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.NextGame, 0));
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.True(lobby.Series.IsUsed(0, 0) && lobby.Series.IsUsed(1, 13));

        // The state survives the wire.
        var read = (LobbyState)MessageCodec.Read(MessageCodec.ToBytes(lobby.State));
        Assert.Equal(lobby.Revision, read.Revision);
        Assert.Equal(Enumerable.Range(1, 12), read.Slots.Select(s => (int)s.PlayerId));
        Assert.Equal(new[] { 1, 2 }, Enumerable.Range(0, 12).Where(i => read.Slots[i].Captain).Select(i => i + 1));
        Assert.Equal(1, read.Series.Wins(0));
        Assert.Equal(lobby.Config.ToBytes(), read.Config.ToBytes());
        Assert.Equal(LobbyPhase.TeamSelect, read.Phase);
        Assert.Equal(new byte[] { 13 }, read.Draft.List.ToArray());                                // E24: the draft survives too
        Assert.Equal((1, 2, 11, 12), (read.Draft.Captain(0), read.Draft.Captain(1), read.Draft.At(0, 5), read.Draft.At(1, 5)));

        Assert.Equal("not at the result", Edit(lobby, 1, MenuEditKind.NextGame, 1));
    }

    [Fact]
    public void ACaptainWhoDropsInTheMatchIsSucceededByTheLowestNumber()
    {
        Lobby lobby = InTactics();
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        Assert.Equal(1, lobby.Config.Lineup(0).Captain);
        lobby.Leave(1);                                                                            // developer 2026-12-09
        Assert.Equal(3, lobby.Config.Lineup(0).Captain);
        Assert.Equal(LobbySlot.CaptainFlag, lobby.State.Slots[2].Flags & LobbySlot.CaptainFlag);
        lobby.Leave(3);                                                                            // nobody left: the captain stays
        Assert.Equal(3, lobby.Config.Lineup(0).Captain);
        lobby.Leave(2);
        Assert.Equal(2, lobby.Config.Lineup(1).Captain);
    }

    [Fact]
    public void LineupsAreEditedInAHeldBreakOnly()
    {
        Lobby lobby = InTactics();
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        TeamLineup l = lobby.Config.Lineup(1);
        var moved = new TeamLineup(Formation.F221, new byte[] { 5, 1, 2, 3, 4, 0 }, l.Controllers, l.Captain);
        Assert.Equal("not in tactics or a break", Edit(lobby, 2, MenuEditKind.Lineup, LineupPayload(1, moved)));
        lobby.BreakOpen = true;
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.Lineup, LineupPayload(1, moved)));
        Assert.Equal(Formation.F221, lobby.Config.Lineup(1).Formation);
        lobby.BreakOpen = false;
        lobby.FinishMatch(0);
        Assert.Throws<InvalidOperationException>(() => lobby.BreakOpen = true);
    }

    /// <summary>E5.s: the host's match settings in the Room: the settings fields change, the people and the draft's line-ups stay; only
    /// the host, only in the Room.</summary>
    [Fact]
    public void TheHostEditsTheMatchSettingsInTheRoom()
    {
        Lobby lobby = NewLobby(3);
        Assert.Equal("", Pick(lobby, 0, 3, 5));
        MatchConfig before = lobby.Config;
        var want = new MatchConfig(humans0: 0, humans1: 0, mode: MatchMode.PenaltyTournament, halfSeconds: 300, botSpeed: BotSpeed.Hard,
            humidity: 60, viewRule: Kunio.Game.Core.ClassicViewRule.Classic, shotRule: ShotRule.Hack);
        Assert.Equal("only the host", Edit(lobby, 2, MenuEditKind.Settings, want.ToBytes()));
        Assert.Equal("", Edit(lobby, lobby.Host, MenuEditKind.Settings, want.ToBytes()));
        MatchConfig now = lobby.Config;
        Assert.Equal((MatchMode.PenaltyTournament, 300, BotSpeed.Hard, 60, Kunio.Game.Core.ClassicViewRule.Classic, ShotRule.Hack),
            (now.Mode, now.HalfSeconds, now.BotSpeed, now.Humidity, now.ViewRule, now.ShotRule));
        Assert.Equal((before.Humans(0), before.Humans(1)), (now.Humans(0), now.Humans(1)));
        Assert.Equal(before.Lineup(0).Controllers.ToArray(), now.Lineup(0).Controllers.ToArray());
        Assert.Equal(want.ToBytes().Length, lobby.State.Config.ToBytes().Length);

        DraftReady(lobby);
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.Equal("settings are edited in the room", Edit(lobby, lobby.Host, MenuEditKind.Settings, want.ToBytes()));
    }
}
