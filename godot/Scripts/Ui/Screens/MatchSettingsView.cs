using Godot;
using System.Linq;
using Kunio.Client.Boot;
using Kunio.Game.Content.Packs;
using Kunio.Client.Settings;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shows <see cref="MatchSettingsScreen"/> (E14.d) for the config of the team select; Start goes on to the weather (E14.e) with
/// <see cref="NextMatch"/>; B returns to the team select.</summary>
public partial class MatchSettingsView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/MatchSettings.tscn";

    /// <summary>The config with the match settings.</summary>
    public static MatchConfig? NextMatch { get; internal set; }

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        var config = TeamSelectView.NextMatch ?? new MatchConfig();
        var library = ReadPads ? new StadiumLibrary(RomPicker.ModsFolder()) : null;
        var screen = new MatchSettingsScreen(ClientText.For(settings), config, library?.Designs.ToArray(),
            StadiumChoice.Chosen ? StadiumChoice.Selected : library?.For(StadiumChoice.Home(config)));
        screen.Started += _ =>
        {
            NextMatch = screen.ToConfig();
            if (NextMatch.CpuDuel) TeamSelectView.NextMatch = NextMatch; // Returning from weather keeps both choices.
            if (ReadPads) StadiumChoice.Choose(screen.SelectedStadium);
            if (ReadPads) GetTree().ChangeSceneToFile(WeatherView.ScenePath);
        };
        screen.GoBack += () =>
        {
            if (!ReadPads) return;
            if (config.CpuDuel) TeamSelectView.NextMatch = screen.ToConfig();
            GetTree().ChangeSceneToFile(TeamSelectView.ScenePath);
        };
        return screen;
    }
}
