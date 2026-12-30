using System.Linq;
using Godot;
using Kunio.Game.Content.Statistics;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shows <see cref="ResultsScreen"/> (E14.g) for the match just played (<see cref="Last"/>); then team select or fresh setup.</summary>
public partial class ResultsView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/Results.tscn";

    /// <summary>The finished match: its config, goals of config teams 0 and 1, and the winner (config team, -1 a draw).</summary>
    public static (MatchConfig Config, int[] Goals, int Winner)? Last { get; internal set; }
    internal static bool EndedEarly { get; set; }
    public static (string Series, string Match)? Recording { get; internal set; }

    protected override string MusicKey
    {
        get
        {
            if (!EndedEarly && Last is { Winner: >= 0 } result)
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
        int target = config.Mode == MatchMode.Minibattle ? config.WinTarget : 0;
        bool final = series != null && (EndedEarly || config.SeriesComplete(series));
        if (EndedEarly) winner = wins[0] == wins[1] ? -1 : wins[0] > wins[1] ? 0 : 1;
        ReviewEntry[]? entries = final && Recording is { } last ? StatisticsView.Archive(last.Series) : null;
        var leaders = final ? new MinibattleLeaders(entries?.Select(e => e.Report) ?? []) : null;
        var screen = new ResultsScreen(text, [TeamChoice.Name(text, config, 0), TeamChoice.Name(text, config, 1)],
            goals, wins, winner, target, series?.Games ?? 0, leaders, EndedEarly);
        screen.Next += () =>
        {
            if (!ReadPads) return;
            if (final) KunioSession.ResetGame();
            GetTree().ChangeSceneToFile(final ? MainMenuView.ScenePath : TeamSelectView.ScenePath);
        };
        if (!final && config.Mode == MatchMode.Minibattle && series != null)
            screen.FinishSeries += () => { if (ReadPads) SettingsOverlay.Instance?.ConfirmEndSeries(); };
        if (final && Video.HighlightSession.Local.Available is { } clips)
            screen.Highlights += () => HighlightView.Open(this, clips);
        if (Recording is { } recording) screen.Statistics += () => StatisticsView.Open(this, entries, recording);
        return screen;
    }
}
