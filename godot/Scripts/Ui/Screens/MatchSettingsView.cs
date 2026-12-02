using Godot;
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
        var screen = new MatchSettingsScreen(ClientText.For(settings), TeamSelectView.NextMatch ?? new MatchConfig());
        screen.Started += _ =>
        {
            NextMatch = screen.ToConfig();
            if (ReadPads) GetTree().ChangeSceneToFile(OptionsScreen.BootScene);   // E14.e: weather
        };
        screen.GoBack += () => { if (ReadPads) GetTree().ChangeSceneToFile(TeamSelectView.ScenePath); };
        return screen;
    }
}
