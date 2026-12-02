using Godot;
using Kunio.Client.Settings;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shows <see cref="MainMenuScreen"/> (E14.b). Start keeps the config in <see cref="Chosen"/> (team select, E14.c, and the match start,
/// E14.g, take it from there); B returns to the boot screen.</summary>
public partial class MainMenuView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/MainMenu.tscn";

    /// <summary>The last config chosen with Start in this run.</summary>
    public static MatchConfig? Chosen { get; internal set; }

    protected override byte Tune => Kunio.Client.Audio.MenuMusic.Title;                    // E14.o

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        var screen = new MainMenuScreen(ClientText.For(settings), Chosen);
        screen.Started += _ =>
        {
            Chosen = screen.ToConfig();
            if (!ReadPads) return;
            GD.Print($"Main menu: {Chosen.Humans(0)} vs {Chosen.Humans(1)}, {Chosen.Mode}, overtime {Chosen.Overtime}, penalties {Chosen.Penalties}, host {Chosen.HostTeam}, select {Chosen.SelectSwitch}");
            GetTree().ChangeSceneToFile(TeamSelectView.ScenePath);
        };
        screen.Back += _ => { if (ReadPads) GetTree().ChangeSceneToFile(OptionsScreen.BootScene); };
        return screen;
    }
}
