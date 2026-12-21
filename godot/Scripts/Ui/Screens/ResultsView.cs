using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shows <see cref="ResultsScreen"/> (E14.g) for the match just played (<see cref="Last"/>); then the team select of the series.</summary>
public partial class ResultsView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/Results.tscn";

    /// <summary>The finished match: its config, goals of config teams 0 and 1, and the winner (config team, -1 a draw).</summary>
    public static (MatchConfig Config, int[] Goals, int Winner)? Last { get; internal set; }
    public static (string Series, string Match)? Recording { get; internal set; }

    protected override string MusicKey
    {
        get
        {
            if (Last is { Winner: >= 0 } result)
            {
                string key = Audio.Soundtrack.Assigned(result.Winner == result.Config.HostTeam ? "win" : "loss");
                if (key.Length > 0) return key;
            }
            return base.MusicKey;
        }
    }

    protected override byte Tune => Kunio.Client.Audio.MenuMusic.Results;                    // E14.o

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        Strings text = ClientText.For(settings);
        (MatchConfig config, int[] goals, int winner) = Last ?? (new MatchConfig(), new[] { 0, 0 }, -1);
        Series? series = TeamSelectView.Series;
        int[] wins = series == null ? new[] { 0, 0 } : new[] { series.Wins(0), series.Wins(1) };
        var screen = new ResultsScreen(text, new[] { TeamChoice.Name(text, config, 0), TeamChoice.Name(text, config, 1) }, goals, wins, winner);
        screen.Next += () => { if (ReadPads) GetTree().ChangeSceneToFile(TeamSelectView.ScenePath); };
        if (Recording is { } recording) screen.Statistics += () => StatisticsView.Open(this, recording: recording);
        return screen;
    }
}
