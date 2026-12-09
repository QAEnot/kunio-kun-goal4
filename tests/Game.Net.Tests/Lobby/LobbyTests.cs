using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Lobbies;
using Kunio.Game.Net.Messages;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Game.Net.Tests.Lobbies;

/// <summary>E5.e: the lobby rules of NETPLAY.md §5.</summary>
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

    private static bool Do(Lobby lobby, int player, LobbyAction action, int number = 0, int target = 0) =>
        lobby.Apply(player, new LobbyRequest(action, number, target), out _);

    private static string Why(Lobby lobby, int player, LobbyAction action, int number = 0, int target = 0)
    {
        lobby.Apply(player, new LobbyRequest(action, number, target), out string reason);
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

    private static byte[] LineupPayload(int side, TeamLineup l) =>
        new[] { (byte)side, (byte)l.Formation }.Concat(l.Characters.ToArray()).Concat(l.Controllers.ToArray()).Append(l.Captain).ToArray();

    /// <summary>Players 1 and 2 on team 0 (numbers 1, 3), player 3 on team 1 (number 2); in Tactics with teams 4 and 7.</summary>
    private static Lobby InTactics(MatchConfig? config = null)
    {
        Lobby lobby = NewLobby(3, config);
        Assert.True(Do(lobby, 1, LobbyAction.TakeHumanNumber, 1));
        Assert.True(Do(lobby, 2, LobbyAction.TakeHumanNumber, 1));
        Assert.True(Do(lobby, 3, LobbyAction.TakeHumanNumber, 2));
        ReadyAll(lobby);
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 4));
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.Equal("", Edit(lobby, 3, MenuEditKind.TeamPick, 1, 7));
        Assert.True(Do(lobby, 2, LobbyAction.Ready));
        Assert.True(Do(lobby, 3, LobbyAction.Ready));
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
        return lobby;
    }

    [Fact]
    public void MismatchedHashCannotTakeANumber()
    {
        var lobby = new Lobby(Hash, "room");
        lobby.Join(1, "a");
        Assert.Equal("different game data", Why(lobby, 1, LobbyAction.TakeHumanNumber, 1));       // no PeerInfo yet
        lobby.SetPeerInfo(1, new byte[32]);
        Assert.False(lobby.Matches(1));
        Assert.Equal("different game data", Why(lobby, 1, LobbyAction.TakeHumanNumber, 1));
        lobby.SetPeerInfo(1, Hash);
        Assert.True(Do(lobby, 1, LobbyAction.TakeHumanNumber, 1));

        lobby.SetPeerInfo(1, new byte[32]);                                                       // a changed pack loses the number
        Assert.Equal(0, lobby.HumanNumberOf(1));
        Assert.Equal(0, lobby.Config.Humans(0));
    }

    [Fact]
    public void OneNumberPerPlayerAndNumbersAreDense()
    {
        Lobby lobby = NewLobby(4);
        Assert.True(Do(lobby, 1, LobbyAction.TakeHumanNumber, 5));                                  // team 0: lowest free is 1
        Assert.Equal(1, lobby.HumanNumberOf(1));
        Assert.True(Do(lobby, 2, LobbyAction.TakeHumanNumber, 1));
        Assert.True(Do(lobby, 3, LobbyAction.TakeHumanNumber, 3));
        Assert.Equal((3, 5), (lobby.HumanNumberOf(2), lobby.HumanNumberOf(3)));
        Assert.Equal(3, lobby.Config.Humans(0));

        // Switching team moves the player (one number each) and closes the gap.
        Assert.True(Do(lobby, 2, LobbyAction.TakeHumanNumber, 12));
        Assert.Equal(2, lobby.HumanNumberOf(2));
        Assert.Equal(3, lobby.HumanNumberOf(3));
        Assert.Equal((2, 1), (lobby.Config.Humans(0), lobby.Config.Humans(1)));
        Assert.Equal(new byte[] { 1, 3 }, lobby.Config.Lineup(0).Controllers.ToArray().Where(c => c != 0).OrderBy(c => c));
        Assert.Equal(new byte[] { 2 }, lobby.Config.Lineup(1).Controllers.ToArray().Where(c => c != 0));

        Assert.True(Do(lobby, 1, LobbyAction.LeaveHumanNumber));
        Assert.Equal(1, lobby.HumanNumberOf(3));
        Assert.Equal("no number held", Why(lobby, 1, LobbyAction.LeaveHumanNumber));
        Assert.Equal("no number held", Why(lobby, 4, LobbyAction.Ready));
    }

    [Fact]
    public void TeamOfSixIsFull()
    {
        Lobby lobby = NewLobby(7);
        for (int id = 1; id <= 6; id++) Assert.True(Do(lobby, id, LobbyAction.TakeHumanNumber, 1));
        Assert.Equal("team full", Why(lobby, 7, LobbyAction.TakeHumanNumber, 3));
        Assert.True(Do(lobby, 7, LobbyAction.TakeHumanNumber, 2));
        Assert.Equal(6, lobby.Config.Humans(0));
    }

    [Fact]
    public void ReadyMovesTheRoomToTeamSelect()
    {
        Lobby lobby = NewLobby(3);
        Assert.True(Do(lobby, 1, LobbyAction.TakeHumanNumber, 1));
        Assert.True(Do(lobby, 2, LobbyAction.TakeHumanNumber, 2));
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.True(lobby.State.Slots[0].Ready);
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        Assert.True(Do(lobby, 1, LobbyAction.NotReady));
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.True(Do(lobby, 2, LobbyAction.Ready));                                              // player 3 only watches
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.False(lobby.State.Slots[0].Ready);                                                  // cleared for the next phase
        Assert.Equal("numbers are taken in the room", Why(lobby, 3, LobbyAction.TakeHumanNumber, 1));
    }

    [Fact]
    public void TeamSelectGoesCaptainZeroThenCaptainOne()
    {
        Lobby lobby = NewLobby(3);
        Do(lobby, 1, LobbyAction.TakeHumanNumber, 1);
        Do(lobby, 2, LobbyAction.TakeHumanNumber, 1);
        Do(lobby, 3, LobbyAction.TakeHumanNumber, 2);
        ReadyAll(lobby);
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.True(lobby.State.Slots[0].Captain);                                                 // number 1: first human of team 0

        Assert.Equal("only that side's captain", Edit(lobby, 2, MenuEditKind.TeamPick, 0, 4));
        Assert.Equal("side 0 picks first", Edit(lobby, 3, MenuEditKind.TeamPick, 1, 7));
        Assert.Equal("pick a team first", Why(lobby, 1, LobbyAction.Ready));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 4));
        Assert.Equal("side 0 picks first", Edit(lobby, 3, MenuEditKind.TeamPick, 1, 7));           // side 0's captain not ready yet
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.Equal("team not available", Edit(lobby, 3, MenuEditKind.TeamPick, 1, 4));           // same team not allowed
        Assert.Equal("", Edit(lobby, 3, MenuEditKind.TeamPick, 1, 7));
        Assert.True(Do(lobby, 2, LobbyAction.Ready));
        Assert.True(Do(lobby, 3, LobbyAction.Ready));
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
        Assert.Equal((4, 7), (lobby.Config.Team(0), lobby.Config.Team(1)));
    }

    [Fact]
    public void TheHostDecidesForTheComputerSide()
    {
        Lobby lobby = NewLobby(2);
        Do(lobby, 2, LobbyAction.TakeHumanNumber, 1);                                              // player 1 (host) only watches
        ReadyAll(lobby);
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

        // Moving human 3 out of goal needs its consent (flag off).
        var other = new TeamLineup(Formation.F122, new byte[] { 1, 0, 2, 3, 4, 5 }, new byte[] { 0, 1, 3, 0, 0, 0 }, 1);
        Assert.Equal("moves another human without consent", Edit(lobby, 1, MenuEditKind.Lineup, LineupPayload(0, other)));
        Assert.Equal("only that side's captain", Edit(lobby, 2, MenuEditKind.Lineup, LineupPayload(0, self)));
        Assert.Equal("only that side's captain", Edit(lobby, 3, MenuEditKind.Lineup, LineupPayload(0, self)));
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
    public void CaptainIsHandedOverByTheHostOrTheCaptain()
    {
        Lobby lobby = NewLobby(3);
        Do(lobby, 1, LobbyAction.TakeHumanNumber, 1);
        Do(lobby, 2, LobbyAction.TakeHumanNumber, 1);
        Do(lobby, 3, LobbyAction.TakeHumanNumber, 1);
        Assert.Equal("only the host or the captain", Why(lobby, 2, LobbyAction.MakeCaptain, 5));
        Assert.True(Do(lobby, 1, LobbyAction.MakeCaptain, 3));                                     // host (and captain)
        Assert.Equal(3, lobby.Config.Lineup(0).Captain);
        Assert.True(Do(lobby, 2, LobbyAction.MakeCaptain, 5));                                     // now captain
        Assert.Equal(5, lobby.Config.Lineup(0).Captain);
        Assert.Equal("nobody holds that number", Why(lobby, 1, LobbyAction.MakeCaptain, 7));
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
        byte[] settings = new MatchConfig(halfSeconds: 300, rain: 2).ToBytes();
        Assert.False(lobby.Edit(1, new MenuEdit(MenuEditKind.Settings, (ushort)(lobby.Revision - 1), settings), out string stale));
        Assert.Equal("stale", stale);
        Assert.Equal("only the host", Edit(lobby, 2, MenuEditKind.Settings, settings));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Settings, settings));
        Assert.Equal((300, 2), (lobby.Config.HalfSeconds, lobby.Config.Rain));
        Assert.Equal(0, lobby.Config.Humans(0));                                                    // humans come from the numbers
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
        Assert.True(Do(lobby, 1, LobbyAction.TakeHumanNumber, 1));
        Assert.True(Do(lobby, 2, LobbyAction.TakeHumanNumber, 2));
        Assert.Equal((1, 1, ShotRule.Original), (lobby.Config.Humans(0), lobby.Config.Humans(1), lobby.Config.ShotRule));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Settings, new MatchConfig(halfSeconds: 300).ToBytes()));
        Assert.Equal((300, ShotRule.Hack), (lobby.Config.HalfSeconds, lobby.Config.ShotRule));
        Assert.Equal(ShotRule.Hack, NewLobby(1).Config.ShotRule);
    }

    // E20.k: a kit table whose shirts clash when their shirt nibbles are equal; a random pick is the next shirt (keeper 0x22); the
    // match's kits carry the field bytes in the shirt's red (screen side 0, then 1).
    private static readonly KitTable Table = new KitTable(
        (a, b) => KitPick.Shirt(a) == KitPick.Shirt(b),
        (opponent, seed) => new KitPick(KitPick.Of(KitPick.Shirt(opponent) + 1, 0), 0x22),
        (side0, side1) => new MatchKits(Shirt(side0.Field), Shirt(side0.Keeper), Shirt(side1.Field), Shirt(side1.Keeper)));

    private static Kit Shirt(byte value) => Kit.Original.With(KitRole.Shirt, KitColour.Rgb(value, 0, 0));

    [Fact]
    public void CaptainsSendKitPicksInTeamSelectAndTactics()
    {
        Lobby lobby = NewLobby(3);                                                      // captains: number 1 (player 1), number 2 (player 3)
        lobby.KitTable = Table;
        Assert.True(Do(lobby, 1, LobbyAction.TakeHumanNumber, 1));
        Assert.True(Do(lobby, 2, LobbyAction.TakeHumanNumber, 1));
        Assert.True(Do(lobby, 3, LobbyAction.TakeHumanNumber, 2));
        ReadyAll(lobby);
        Assert.Equal((KitPick.Default(0), KitPick.Default(1)), (lobby.Pick(0), lobby.Pick(1)));   // the sides' defaults
        Assert.Equal("pick a team first", Edit(lobby, 1, MenuEditKind.Kit, 0, 0x5B, 0x11));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 4));
        Assert.Equal("only that side's captain", Edit(lobby, 2, MenuEditKind.Kit, 0, 0x5B, 0x11));
        Assert.Equal("only that side's captain", Edit(lobby, 1, MenuEditKind.Kit, 1, 0x5B, 0x11));
        Assert.Equal("no such side", Edit(lobby, 1, MenuEditKind.Kit, 2, 0x5B, 0x11));
        Assert.StartsWith("payload", Edit(lobby, 1, MenuEditKind.Kit, 0, 0x5B));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Kit, 0, 0x5B, 0x11));
        Assert.Equal(new KitPick(0x5B, 0x11), lobby.Pick(0));
        Assert.Equal(new KitPick(0x5B, 0x11), lobby.State.Pick(0));                    // broadcast in LobbyState
        Assert.Equal(KitColour.Rgb(0x5B, 0, 0), lobby.Kits.For(0, false)[KitRole.Shirt]);  // the match's kits from the table
        Assert.True(Do(lobby, 1, LobbyAction.Ready));

        // Side 1 wears side 0's shirt: everybody ready, but the lobby holds in Team select until a captain changes.
        Assert.Equal("", Edit(lobby, 3, MenuEditKind.TeamPick, 1, 7));
        Assert.Equal("", Edit(lobby, 3, MenuEditKind.Kit, 1, 0x0B, 0x00));
        Assert.True(lobby.KitClash);
        Assert.True(lobby.State.KitClash);
        Assert.True(Do(lobby, 2, LobbyAction.Ready));
        Assert.True(Do(lobby, 3, LobbyAction.Ready));
        Assert.Equal(LobbyPhase.TeamSelect, lobby.Phase);
        Assert.Equal("", Edit(lobby, 3, MenuEditKind.Kit, 1, 0x0C, 0x00));             // another shirt: on to Tactics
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

    [Fact]
    public void AComputerSideTakesAKitThatDoesNotClash()
    {
        Lobby lobby = NewLobby(1, new MatchConfig(hostTeam: 1));                        // config team 1 (the computer's) on the left
        lobby.KitTable = Table;
        Assert.True(Do(lobby, 1, LobbyAction.TakeHumanNumber, 1));
        ReadyAll(lobby);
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
    public void WithoutAKitTablePicksGoOutAsChosen()
    {
        Lobby lobby = InTactics();
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Kit, 0, 0x3A, 0x00));
        Assert.Equal("", Edit(lobby, 3, MenuEditKind.Kit, 1, 0x3A, 0x00));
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
        Do(lobby, 3, LobbyAction.TakeHumanNumber, 2);
        Assert.Equal("only the host", Why(lobby, 2, LobbyAction.Kick, 0, 3));
        Assert.Equal("no such player", Why(lobby, 1, LobbyAction.Kick, 0, 1));
        Assert.True(Do(lobby, 1, LobbyAction.Kick, 0, 3));
        Assert.Equal(new[] { 3 }, kicked);
        Assert.False(lobby.HasPlayer(3));
        Assert.Equal(0, lobby.HolderOf(2));

        lobby.Leave(1);
        Assert.Equal(2, lobby.Host);
        Assert.Equal(2, lobby.State.HostPlayerId);
    }

    [Fact]
    public void LeavingBeforeTheMatchGoesBackToTheRoomDuringItReserves()
    {
        Lobby lobby = InTactics();
        lobby.Leave(2);
        Assert.Equal(LobbyPhase.Room, lobby.Phase);
        Assert.Equal(1, lobby.Config.Humans(0));

        lobby = InTactics();
        ReadyAll(lobby);
        Assert.True(Do(lobby, 1, LobbyAction.StartMatch));
        lobby.Leave(2);                                                                            // number 3 is kept for a reconnect
        Assert.Equal((LobbyPhase.Match, 2, 0), (lobby.Phase, lobby.Config.Humans(0), lobby.HolderOf(3)));
        lobby.FinishMatch(1);
        Assert.Equal((LobbyPhase.Result, 1, 1), (lobby.Phase, lobby.Series.Wins(1), lobby.Series.Games));
        Assert.Equal("only the host", Edit(lobby, 3, MenuEditKind.NextGame, 0));
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.NextGame, 0));
        Assert.Equal(LobbyPhase.Room, lobby.Phase);                                                // an empty number: back to the room
        Assert.Equal(1, lobby.Config.Humans(0));
        Assert.Equal(1, lobby.Series.Games);                                                       // the series goes on
    }

    [Fact]
    public void AutobanIsDrawnOnceBeforeTheFirstGame()
    {
        Lobby lobby = NewLobby(2, new MatchConfig(autoban: true, autobanCount: 3));
        Do(lobby, 1, LobbyAction.TakeHumanNumber, 1);
        Do(lobby, 2, LobbyAction.TakeHumanNumber, 2);
        Assert.Equal("autoban is drawn before the first game", Edit(lobby, 1, MenuEditKind.Autoban));
        ReadyAll(lobby);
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
        Assert.True(Do(lobby, 1, LobbyAction.TakeHumanNumber, 1));
        Assert.Equal(r + 1, lobby.Revision);
        Assert.False(Do(lobby, 2, LobbyAction.StartMatch));                                         // refused: no change
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.Settings, new MatchConfig(wind: 3).ToBytes()));
        Assert.Equal(r + 2, lobby.Revision);
        lobby.Join(3, "late");
        Assert.Equal(r + 3, lobby.Revision);
        Assert.Equal(lobby.Revision, lobby.State.Revision);
        Assert.Equal(3, lobby.State.Config.Wind);
    }

    [Fact]
    public void TwelvePlayersPlayASeries()
    {
        Lobby lobby = NewLobby(13);                                                                // 12 players and a spectator
        for (int id = 1; id <= 12; id++) Assert.True(Do(lobby, id, LobbyAction.TakeHumanNumber, id % 2 == 1 ? 1 : 2));
        Assert.Equal((6, 6), (lobby.Config.Humans(0), lobby.Config.Humans(1)));
        Assert.Equal("team full", Why(lobby, 13, LobbyAction.TakeHumanNumber, 1));
        Assert.True(Enumerable.Range(1, 12).All(n => lobby.HolderOf(n) == n));

        ReadyAll(lobby);
        Assert.Equal("", Edit(lobby, 1, MenuEditKind.TeamPick, 0, 0));
        Assert.True(Do(lobby, 1, LobbyAction.Ready));
        Assert.Equal("", Edit(lobby, 2, MenuEditKind.TeamPick, 1, 13));
        ReadyAll(lobby);
        Assert.Equal(LobbyPhase.Tactics, lobby.Phase);
        Assert.Equal(new byte[] { 1, 5, 7, 9, 11, 3 }, lobby.Config.Lineup(0).Controllers.ToArray());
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
        lobby.Leave(2);                                                                            // nobody left: the captain stays
        Assert.Equal(3, lobby.Config.Lineup(0).Captain);
        lobby.Leave(3);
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
        Assert.Equal("not in tactics or a break", Edit(lobby, 3, MenuEditKind.Lineup, LineupPayload(1, moved)));
        lobby.BreakOpen = true;
        Assert.Equal("", Edit(lobby, 3, MenuEditKind.Lineup, LineupPayload(1, moved)));
        Assert.Equal(Formation.F221, lobby.Config.Lineup(1).Formation);
        lobby.BreakOpen = false;
        lobby.FinishMatch(0);
        Assert.Throws<InvalidOperationException>(() => lobby.BreakOpen = true);
    }
}
