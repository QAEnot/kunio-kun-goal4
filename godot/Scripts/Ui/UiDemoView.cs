using Kunio.Client.Settings;

namespace Kunio.Client.Ui;

/// <summary>The kit's test screen (<see cref="UiDemoScreen"/>); B returns to the boot screen.</summary>
public partial class UiDemoView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/UiDemo.tscn";

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        var screen = new UiDemoScreen(ClientText.For(settings));
        screen.Back += _ => { if (ReadPads) GetTree().ChangeSceneToFile(OptionsScreen.BootScene); };
        return screen;
    }
}
