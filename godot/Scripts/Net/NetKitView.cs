using System;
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
/// E20.m: the locker room's Форма in the lobby's Tactics phase: <see cref="KitScreen"/> (E20.j) for the captain's side with the lobby's
/// pick; each change is wished for the lobby (MenuEdit 3, <see cref="NetWishes"/>) and saved for the team; the red line follows the
/// opponent's pick in the newest LobbyState. Back raises <see cref="Close"/>. Needs T358's image (the locker room offers it only then).
/// </summary>
public partial class NetKitView : UiScreenView
{
    private KitScreen _screen = null!;

    public NetWishes Wishes { get; set; } = null!;

    public event Action? Close;

    protected override byte Tune => 0;

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        NetClient client = NetSession.Acting!;                                 // E31.f
        LobbyState lobby = client.Lobby!;
        MatchConfig config = lobby.Config;
        int side = NetSession.SideOf(client.HumanNumber), team = config.Team(side);
        Func<byte, bool>? clashes = KunioSession.SpriteImage is { } image
            ? field => client.Lobby is { } now && KitPick.Clashes(image, field, now.Pick(side ^ 1).Field)
            : null;
        TeamLineup lineup = config.Lineup(side);
        TeamChoice.SetNet(config, lobby.ModTeams);                                // E7.x: a mod team's own art
        _screen = new KitScreen(ClientText.For(settings), 0, Wishes.Kit ?? lobby.Pick(side), clashes, TeamChoice.ImageTeam(config, side), lineup.Characters[0],
            lineup.Characters[TeamLineup.Goalkeeper]);
        _screen.Changed += kit =>
        {
            Wishes.Kit = kit;
            NetSession.AddLog($"kit: side {side} (team {team}) wears {kit}");
            if (NetSession.SmokeSeconds <= 0) MatchKitChoice.Remember(team, kit);
        };
        _screen.Closed += () => Close?.Invoke();
        return _screen;
    }

    protected override void Recolour(byte[] extra)
    {
        if (_screen == null || KunioSession.SpriteImage is not { } image) return;
        for (int item = 0; item < KitScreen.BackItem; item++)
        {
            (int part, int index) = KitScreen.ColourOf(_screen.Pick, item);
            (byte r, byte g, byte b) = KitPick.Colour(image, part, index);
            int at = (KitScreen.Swatch(item) - 64) * 3;
            extra[at] = r;
            extra[at + 1] = g;
            extra[at + 2] = b;
        }
    }
}
