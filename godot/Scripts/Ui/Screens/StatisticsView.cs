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

    public static void Open(UiScreenView parent, ReviewEntry[]? room = null, (string Series, string Match)? recording = null)
    {
        if (!parent.ReadPads) return;
        var view = new StatisticsView
        {
            _entries = room ?? ReviewEntry.Archive(Debug.FlowPilot.ReportDirectory ?? ProjectSettings.GlobalizePath("user://referee"), recording?.Series),
            _selected = recording?.Match ?? (room is { Length: > 0 } ? room[0].Report.MatchId : null)
        };
        parent.ReadPads = false;
        parent.AddChild(view);
    }

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        var screen = new StatisticsScreen(ClientText.For(settings), _entries, _selected);
        screen.Closed += () =>
        {
            ReadPads = false;
            ((UiScreenView)GetParent()).ReadPads = true;
            QueueFree();
        };
        return screen;
    }
}
