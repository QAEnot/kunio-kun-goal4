using System;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;

namespace Kunio.Client.Net;

/// <summary>
/// E20.m: the locker room's Тактика in the lobby's Tactics phase: <see cref="TacticsScreen"/> (E14.h.2) for the captain's side with the
/// lobby's line-up; the result is wished for the lobby (MenuEdit 5, <see cref="NetWishes"/>) and <see cref="Close"/> is raised. The
/// game plan ("План на игру", <c>$05D3</c>) is not part of the network match yet.
/// </summary>
public partial class NetTacticsView : UiScreenView
{
    public NetWishes Wishes { get; set; } = null!;

    public event Action? Close;

    protected override byte Tune => 0;

    // E7.x: a mod team's own faces.
    private static int SetArt(LobbyState lobby, int side)
    {
        TeamChoice.SetNet(lobby.Config, lobby.ModTeams);
        return TeamChoice.ArtTeam(lobby.Config, side);
    }

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        NetClient client = Wishes.Client;
        LobbyState lobby = client.Lobby!;
        int side = NetSession.SideOf(client.HumanNumber), team = lobby.Config.Team(side);
        var screen = new TacticsScreen(ClientText.For(settings), team, Wishes.Lineup ?? lobby.Config.Lineup(side),
            c => KunioSession.Prg is { } prg ? PlayerCards.Read(prg, team, c) : default, 0)
        { FaceTeam = SetArt(lobby, side), MatchTeam = lobby.Career == null ? side : null };
        screen.Done += (lineup, plan) =>
        {
            Wishes.Lineup = lineup;
            NetSession.AddLog($"tactics: side {side} formation {lineup.Formation}, characters {string.Join(",", lineup.Characters.ToArray())}");
            Close?.Invoke();
        };
        return screen;
    }
}
