using System.Collections.Generic;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Net;

/// <summary>
/// E20.l: the lobby's Team select phase on the game's team select screen (<see cref="TeamSelectScreen.UseNet"/>, NETPLAY.md §5). Pad 0
/// steers the own side when this client is its captain (and, on the host, a side without humans): the team, then the field player's
/// and the keeper's kit with the offline keys; every choice goes to the server as a wish (team pick, kit, ready) that is sent again
/// until the LobbyState has it (an edit on a revision the server has moved past is refused as stale). Each LobbyState comes back onto
/// the screen: the server's series, the other side's team, kit and stage, the computer side's kit. A side steered here keeps its own
/// state once touched; before that it shows what the lobby has. A human who is not a captain is made ready (nothing to choose here).
/// Created and removed by <see cref="LobbyScreen"/>.
/// </summary>
public partial class NetTeamSelectView : UiScreenView
{
    private const int Retry = 400;                                              // ms before an unanswered wish is sent again

    private TeamSelectScreen _screen = null!;
    private NetClient _client = null!;
    private int _seen = -1, _sentOn = -1;
    private long _sentAt;
    private readonly int[] _wantPick = { -1, -1 };
    private readonly bool[] _touched = new bool[2];
    private KitPick? _wantKit;
    private bool? _wantReady;

    public TeamSelectScreen TeamSelect => _screen;

    // Keep local picks queued until the server has acknowledged the captain's settings.
    // Once a pick lands, a late settings retry is no longer legal.
    internal bool WaitingForSettings { get; set; }

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        _client = NetSession.Acting!;                                          // E31.f
        LobbyState lobby = _client.Lobby!;
        MatchConfig config = lobby.Config;
        _screen = new TeamSelectScreen(ClientText.For(settings), config, lobby.Series, Kits(config), Rows(settings), Ids(lobby), lobby.Reselecting);
        int own = _client.HumanNumber;
        bool captain = own != 0 && lobby.Slots[own - 1].Captain;
        if (!captain && !(_client.IsHost && NetWaiting.ComputerSide(lobby))) ReadPads = false;
        _screen.UseNet(captain ? NetSession.SideOf(own) : -1, _client.IsHost);
        _screen.NetPicked += (side, team) => { _touched[side] = true; _wantPick[side] = team; };
        _screen.NetUnpicked += side => { _touched[side] = true; _wantPick[side] = -1; };
        _screen.NetKit += (side, kit) => { _touched[side] = true; _wantKit = kit; };
        _screen.NetReady += (side, ready) => { _touched[side] = true; _wantReady = ready; };
        _screen.KitChosen += (side, team, pick) =>
        {
            NetSession.AddLog($"team select: side {side} team {team} kit {pick}");
            if (NetSession.SmokeSeconds > 0) return;                            // the smoke does not write the settings
            settings.Kits[team] = pick.ToString();
            MatchKitChoice.Remember(team, pick);
        };
        Sync();
        return _screen;
    }

    /// <summary>E7.x: the room's teams with their registry numbers (the classic teams in T358's order, then the mod teams; the same
    /// registry on every client of the room, NETPLAY.md §5), hidden teams included; null without a pack: the classic list.</summary>
    public static List<TeamSelectScreen.TeamRow>? Rows(ClientSettings settings)
    {
        if (KunioSession.Content is not { } content) return null;
        var text = ClientText.For(settings);
        var rows = new List<TeamSelectScreen.TeamRow>();
        foreach (int t in TeamSelectScreen.Order) rows.Add(new TeamSelectScreen.TeamRow(t, Number: t));
        var entries = content.Teams.Entries;
        for (int n = MatchConfig.TeamCount; n < entries.Count; n++)
            rows.Add(new TeamSelectScreen.TeamRow(entries[n].ClassicIndex, entries[n].StableId, entries[n].Name(text), n,
                KunioSession.ArtTeam(entries[n])));
        return rows;
    }

    // The stable ids of the sides' mod teams, for the screen's first cursor.
    private static string?[] Ids(LobbyState lobby)
    {
        var ids = new string?[2];
        var entries = KunioSession.Content?.Teams.Entries;
        for (int side = 0; side < 2; side++)
            if (entries != null && lobby.ModTeams[side] >= 0 && lobby.ModTeams[side] < entries.Count) ids[side] = entries[lobby.ModTeams[side]].StableId;
        return ids;
    }

    // A human side starts from the team's saved kit, else the side's default (left side $00, right side $3A); the computer side's
    // kit is the server's.
    private static TeamSelectScreen.TeamKits? Kits(MatchConfig config)
    {
        if (KunioSession.SpriteImage is not { } image) return null;
        return new TeamSelectScreen.TeamKits(
            (side, team) => MatchKitChoice.Saved(team) ?? KitPick.Default(side == config.HostTeam ? 0 : 1),
            (side, team, other) => other,
            (a, b) => KitPick.Clashes(image, a, b));
    }

    public override void _Process(double delta)
    {
        Sync();
        if (!WaitingForSettings) Send();
        base._Process(delta);
    }

    /// <summary>The newest LobbyState onto the screen (each frame; the lobby calls it before a screenshot).</summary>
    public void Sync()
    {
        if (_client.Lobby is not { Phase: LobbyPhase.TeamSelect } lobby || lobby.Revision == _seen || _screen == null) return;
        _seen = lobby.Revision;
        _screen.Rebase(lobby.Series);
        for (int side = 0; side < 2; side++)
        {
            int pick = lobby.Series.Pick(side);
            bool human = lobby.Config.Humans(side) > 0;
            TeamSelectScreen.KitStage stage = !human || CaptainReady(lobby, side) ? TeamSelectScreen.KitStage.Done : TeamSelectScreen.KitStage.Field;
            if (_screen.Steers(side) && _touched[side])
            {
                // Our own choice stands; a computer side's kit is the server's.
                if (!human) _screen.ShowSide(side, _screen.Series.Pick(side), lobby.Pick(side), _screen.StageOf(side));
                continue;
            }
            if (_screen.Steers(side) && stage == TeamSelectScreen.KitStage.Field && _screen.StageOf(side) == TeamSelectScreen.KitStage.Keeper)
                stage = TeamSelectScreen.KitStage.Keeper;
            _screen.ShowSide(side, pick, lobby.Pick(side), stage, lobby.ModTeams[side]);
        }
    }

    private static bool CaptainReady(LobbyState lobby, int side)
    {
        int captain = lobby.Config.Lineup(side).Captain;
        return captain != 0 && lobby.Slots[captain - 1].Ready;
    }

    // Side 0 is done when it picked and its captain is ready (a side without humans: when it picked), as the server has it.
    private static bool SideDone(LobbyState lobby, int side) =>
        lobby.Series.Pick(side) >= 0 && (lobby.Config.Humans(side) == 0 || CaptainReady(lobby, side));

    // One wish at a time, in order: team picks, the kit, ready; again after Retry ms or a new LobbyState.
    private void Send()
    {
        if (_client.Lobby is not { Phase: LobbyPhase.TeamSelect } lobby || _client.Stage != NetClientStage.Lobby) return;
        if (lobby.Revision == _sentOn && NetSession.Now - _sentAt < Retry) return;
        int own = _client.HumanNumber;
        for (int side = 0; side < 2; side++)
        {
            int want = _wantPick[side];
            if (want < 0) continue;
            if (lobby.SelectedTeam(side)?.Number == want) { _wantPick[side] = -1; continue; }
            if (side == 1 && !SideDone(lobby, 0)) continue;
            Sent(lobby);
            _client.Edit(MenuEditKind.TeamPick, (byte)side, (byte)want);
            return;
        }
        int ownSide = _screen.OwnSide;
        if (_wantKit is { } kit && ownSide >= 0 && lobby.Series.Pick(ownSide) >= 0 && _wantPick[ownSide] < 0)
        {
            if (lobby.Pick(ownSide) == kit) _wantKit = null;
            else
            {
                Sent(lobby);
                _client.Edit(MenuEditKind.Kit, MatchKitChoice.NetPayload(ownSide, kit));
                return;
            }
        }
        if (own == 0) return;
        LobbySlot slot = lobby.Slots[own - 1];
        if (_wantReady is { } ready && _wantKit == null && (ownSide < 0 || _wantPick[ownSide] < 0))
        {
            if (slot.Ready == ready) _wantReady = null;
            else
            {
                Sent(lobby);
                _client.Request(ready ? LobbyAction.Ready : LobbyAction.NotReady);
                return;
            }
        }
        // The server advances on a ready request. A computer picking last sends no such request.
        bool confirmComputer = slot.Captain && slot.Ready && _sentOn != lobby.Revision &&
            lobby.NeedsComputerConfirmation(_client.PlayerId);
        if (confirmComputer || !slot.Captain && !slot.Ready)
        {
            Sent(lobby);
            _client.Request(LobbyAction.Ready);
        }
    }

    private void Sent(LobbyState lobby)
    {
        _sentOn = lobby.Revision;
        _sentAt = NetSession.Now;
    }
}
