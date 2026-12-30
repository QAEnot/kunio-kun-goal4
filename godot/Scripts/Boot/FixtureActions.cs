using Godot;
using Kunio.Client.Loop;
using Kunio.Client.Net;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;
using ReturnKind = Kunio.Client.Ui.Screens.SettingsMenuScreen.ReturnKind;

namespace Kunio.Client.Boot;

/// <summary>Available match and series commands for one view of the current scene or room.</summary>
internal readonly record struct FixtureActions(ReturnKind Mode, ReturnAction Incoming, bool InFixture, bool CanFinish, int Games)
{
    public static bool InRoom => NetSession.Client != null || NetSession.Host != null;

    public void Show(SettingsMenuScreen menu) => menu.ShowReturn(Mode, Incoming, InFixture, CanFinish, Games);

    public static FixtureActions Capture(SceneTree tree)
    {
        if (InRoom)
        {
            if (NetSession.Client is not { Lobby: { } lobby } client) return default;
            int player = client.PlayerId;
            bool canFinish = lobby.CanEndSeries(player);
            var mode = canFinish || lobby.CanRequestReturn(player) ? NetworkMode(lobby, player) : ReturnKind.None;
            return new(mode, lobby.RequestedAction, lobby.Phase == LobbyPhase.Match, canFinish, lobby.Series.Games);
        }

        if (KunioSession.Career != null || KunioSession.Coach != null || ResultsView.EndedEarly ||
            TeamSelectView.Series is not { } series || MainMenuView.Chosen is not { Mode: MatchMode.Minibattle } local ||
            local.SeriesComplete(series)) return default;
        var scene = tree.CurrentScene;
        bool playing = scene is MatchRunner { CanReturn: true } || KunioSession.HeldMatch != null;
        bool available = playing || scene is TeamSelectView or ResultsView or LockerRoomView or MatchSettingsView or WeatherView
            or TacticsView or ForecastView or InformationView or MusicView or KitView ||
            scene is MainMenuView && series.Games > 0;
        return new(available ? ReturnKind.Local : ReturnKind.None, ReturnAction.Request, playing, true, series.Games);
    }

    private static ReturnKind NetworkMode(LobbyState lobby, int player)
    {
        if (lobby.ReturnAskedBy != 0) return lobby.ReturnAskedBy == player ? ReturnKind.None : ReturnKind.Answer;
        var config = lobby.Config;
        return config.Humans(0) == 0 || config.Humans(1) == 0 ? ReturnKind.Local : ReturnKind.Ask;
    }

    public static void Apply(SceneTree tree, ReturnKind mode, ReturnAction action, bool yes)
    {
        // The confirmation may outlive the proposal or a change of scene.
        if (mode == ReturnKind.None || mode != Capture(tree).Mode) return;
        if (NetSession.Client is { } client)
        {
            if (mode == ReturnKind.Answer && client.Lobby?.RequestedAction != action) return;
            if (mode == ReturnKind.Answer)
                client.Edit(MenuEditKind.ReturnToTeams, (byte)(yes ? ReturnAction.Accept : ReturnAction.Decline));
            else if (yes) client.Edit(MenuEditKind.ReturnToTeams, (byte)action);
            return;
        }
        if (!yes) return;
        if (tree.CurrentScene is MatchRunner runner) runner.StopForReturn();
        if (action == ReturnAction.EndSeries)
        {
            bool results = KunioSession.EndMinibattle();
            tree.CallDeferred(SceneTree.MethodName.ChangeSceneToFile, results ? ResultsView.ScenePath : MainMenuView.ScenePath);
            return;
        }
        if (action == ReturnAction.Rematch)
        {
            KunioSession.RestartMatch();
            tree.CallDeferred(SceneTree.MethodName.ChangeSceneToFile, WeatherView.MatchScene);
            return;
        }
        KunioSession.ReturnToTeams();
        tree.CallDeferred(SceneTree.MethodName.ChangeSceneToFile, TeamSelectView.ScenePath);
    }
}
