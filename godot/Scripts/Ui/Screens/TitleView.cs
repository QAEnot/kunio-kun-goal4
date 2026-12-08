using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shows <see cref="TitleScreen"/> (E18.p) when the pack has the title image; Start goes to the main menu. Without the image
/// (a pack built without the T358 ROM) it opens the main menu at once.</summary>
public partial class TitleView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/Title.tscn";

    private TitleScreen? _title;
    private double _time;

    /// <summary>The image's NES colours, or null.</summary>
    public static byte[]? Picture => KunioSession.Content?.TitleImage is { } file ? T358Title.Pixels(file) : null;

    protected override byte Tune => Kunio.Client.Audio.MenuMusic.Title;

    public override void _Process(double delta)
    {
        _time += delta;
        if (_title != null) _title.Frame = (long)(_time * 60);                  // the NES's 60 frames a second
        base._Process(delta);
    }

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        byte[]? picture = Picture;
        if (picture == null)
        {
            if (ReadPads) GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, MainMenuView.ScenePath);
            picture = new byte[T358Title.Width * T358Title.Height];
        }
        var screen = new TitleScreen(ClientText.For(settings), picture);
        _title = screen;
        screen.Pressed += () => { if (ReadPads) GetTree().ChangeSceneToFile(MainMenuView.ScenePath); };
        return screen;
    }
}
