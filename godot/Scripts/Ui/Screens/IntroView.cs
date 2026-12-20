using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shows <see cref="IntroScreen"/> (E18.q) when the pack has the intro image, then the main menu (E25.y: the T358 title screen
/// is gone, developer 2026-12-16); without the image (a pack built without the T358 ROM) it opens the main menu at once.</summary>
public partial class IntroView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/Intro.tscn";

    private IntroScreen? _intro;
    private double _time;
    private bool _left;

    /// <summary>The pack's intro image, or null.</summary>
    public static T358Intro.Image? Image => KunioSession.Content?.IntroImage is { } file ? T358Intro.Read(file) : null;

    protected override byte Tune => 0;                                          // the hack's intro is silent

    public override void _Process(double delta)
    {
        _time += delta;
        if (_intro != null)
        {
            _intro.Frame = (long)(_time * 60);                                  // the NES's 60 frames a second
            if (_intro.Done && !_left && ReadPads)
            {
                _left = true;
                GetTree().ChangeSceneToFile(MainMenuView.ScenePath);
            }
        }
        base._Process(delta);
    }

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        T358Intro.Image? image = Image;
        if (image == null)
        {
            if (ReadPads) GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, MainMenuView.ScenePath);
            image = T358Intro.Read(Blank());
        }
        var screen = new IntroScreen(ClientText.For(settings), image);
        _intro = screen;
        screen.SkipLogo += () => _time = T358Intro.StoryOpen / 60.0;
        return screen;
    }

    protected override void Recolour(byte[] extra)
    {
        if (_intro == null) return;
        int set = _intro.Colours().Set;
        for (int p = 0; p < T358Intro.Positions; p++)
            for (int k = 0; k < 3; k++) extra[(IntroScreen.FirstColour - 64 + p) * 3 + k] = _intro.Rgb(set, p, k);
    }

    internal bool BlankFrame { get; private set; } = true;

    protected override void Finish(byte[] rgb)
    {
        if (_intro == null) return;
        int level = _intro.Colours().Level;
        if (level != T358Intro.Full)
            for (int i = 0; i < rgb.Length; i++) rgb[i] = T358Intro.Dim(rgb[i], level);
        BlankFrame = Video.SceneTransition.IsBlank(rgb, Canvas.Width);
    }

    // A black intro for the moment before the main menu opens.
    private static byte[] Blank()
    {
        var file = new byte[T358Intro.Bytes];
        "KT358IN1"u8.CopyTo(file);
        return file;
    }
}
