using System;
using Godot;
using Kunio.Client.Settings;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shows <see cref="TeamSelectScreen"/> (E14.c) for the config of the main menu and the series of this run (<see cref="Series"/>).
/// Done keeps the config in <see cref="NextMatch"/> (the match start from it is E14.g) and returns to the boot screen; back goes to the menu.</summary>
public partial class TeamSelectView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/TeamSelect.tscn";

    /// <summary>The minibattle series of this run (wins, used and banned teams, picks).</summary>
    public static Series? Series { get; set; }

    /// <summary>The config of the next match: menu settings and both teams.</summary>
    public static MatchConfig? NextMatch { get; internal set; }

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        MatchConfig config = MainMenuView.Chosen ?? new MatchConfig();
        Series ??= new Series(unchecked((uint)System.Environment.TickCount64) | 1, config.AllowSameTeam);
        var screen = new TeamSelectScreen(ClientText.For(settings), config, Series);
        screen.Done += c =>
        {
            NextMatch = c;
            if (!ReadPads) return;
            GD.Print($"Team select: {c.Team(0)} vs {c.Team(1)}, autoban {c.AutobanCount}");
            GetTree().ChangeSceneToFile(MatchSettingsView.ScenePath);
        };
        screen.GoBack += () => { if (ReadPads) GetTree().ChangeSceneToFile(MainMenuView.ScenePath); };
        return screen;
    }
}

/// <summary>Saves and restores the menu flow's static state (the smoke tests must not leave a series or config behind).</summary>
public sealed class MenuState : IDisposable
{
    private readonly MatchConfig? _chosen = MainMenuView.Chosen;
    private readonly Series? _series = TeamSelectView.Series;
    private readonly MatchConfig? _teams = TeamSelectView.NextMatch, _settings = MatchSettingsView.NextMatch;

    public void Dispose()
    {
        MainMenuView.Chosen = _chosen;
        TeamSelectView.Series = _series;
        TeamSelectView.NextMatch = _teams;
        MatchSettingsView.NextMatch = _settings;
    }
}
