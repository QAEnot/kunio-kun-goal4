using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Content.Statistics;

namespace Kunio.Client.Ui.Screens;

/// <summary>A modal child of the boot, results or room view. No new scene or connection.</summary>
public partial class StatisticsView : UiScreenView
{
    private ReviewEntry[] _entries = [];
    private string? _selected;
    protected override byte Tune => 0;

    internal static ReviewEntry[] Archive(string? series)
    {
        string root = Debug.FlowPilot.ReportDirectory ?? ProjectSettings.GlobalizePath("user://referee");
        return ReviewEntry.Archive(series == null ? root : System.IO.Path.Combine(root, series), series);
    }

    public static void Open(UiScreenView parent, ReviewEntry[]? room = null, (string Series, string Match)? recording = null)
    {
        if (!parent.ReadPads) return;
        var view = new StatisticsView
        {
            _entries = room ?? Archive(recording?.Series),
            _selected = recording?.Match ?? (room is { Length: > 0 } ? room[0].Report.MatchId : null)
        };
        parent.ReadPads = false;
        parent.AddChild(view);
    }

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        var screen = new StatisticsScreen(ClientText.For(settings), _entries, _selected);
        screen.OpenHtml += (entry, series) =>
        {
            try
            {
                string root = Debug.FlowPilot.ReportDirectory ?? ProjectSettings.GlobalizePath("user://referee");
                string path = series ? MatchHtml.SaveSeries(root, entry.Report.SeriesId, _entries) : entry.SaveHtml(root);
                var result = OS.ShellOpen(path);
                if (result == Error.Ok) return true;
                GD.PrintErr($"Cannot open {path}: {result}");
            }
            catch (System.Exception e) { GD.PrintErr($"Cannot open match report: {e.Message}"); }
            return false;
        };
        screen.Closed += () =>
        {
            ReadPads = false;
            ((UiScreenView)GetParent()).ReadPads = true;
            QueueFree();
        };
        return screen;
    }
}
