using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shows the logo and story before the title. Boot owns the loaded menu underneath.</summary>
public partial class IntroView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/Intro.tscn";
    internal event System.Action? Completed;

    private IntroScreen? _intro;
    private double _time;
    private bool _left;

    /// <summary>The pack's intro image, or null.</summary>
    public static T358Intro.Image? Image => KunioSession.Content?.IntroImage is { } file ? T358Intro.Read(file) : null;

    protected override byte Tune => 0; // The logo is silent until the story opens.
    private bool _storyMusic;

    public override void _Process(double delta)
    {
        _time += delta;
        if (_intro != null)
        {
            _intro.Frame = (long)(_time * 60);                                  // the NES's 60 frames a second
            if (!_storyMusic && ReadPads && T358Intro.IsStory(_intro.Frame))
            {
                _storyMusic = true;
                Audio.MenuMusic.TitleOrMenu(this, title: true);
            }
            if (_intro.Done && !_left && ReadPads)
            {
                _left = true;
                if (Completed != null) Completed();
                else GetTree().ChangeSceneToFile(OptionsScreen.BootScene);
                return;
            }
        }
        base._Process(delta);
    }

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        T358Intro.Image? image = Image;
        if (image == null)
        {
            if (ReadPads) GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, OptionsScreen.BootScene);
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
        // The logo switches its background slot to white after the flash. Keep the menu navy under the art.
        if (set != T358Intro.Story) UiColors.BackgroundRgb.CopyTo(extra, (IntroScreen.FirstColour - 64) * 3);
    }

    internal bool BlankFrame { get; private set; } = true;

    protected override Color BackgroundColour
    {
        get
        {
            int level = _intro?.Colours().Level ?? T358Intro.Full;
            if (level == T358Intro.Full) return base.BackgroundColour;
            var bg = UiColors.BackgroundRgb;
            return Color.Color8(T358Intro.Dim(bg[0], level), T358Intro.Dim(bg[1], level), T358Intro.Dim(bg[2], level));
        }
    }

    protected override void Finish(byte[] rgb)
    {
        if (_intro == null) return;
        int level = _intro.Colours().Level;
        if (level != T358Intro.Full)
            for (int i = 0; i < rgb.Length; i++) rgb[i] = T358Intro.Dim(rgb[i], level);
        BlankFrame = Video.SceneTransition.IsBlank(rgb, Canvas.Width);
    }

    // A blank frame when running the scene on its own without content.
    private static byte[] Blank()
    {
        var file = new byte[T358Intro.Bytes];
        "KT358IN1"u8.CopyTo(file);
        return file;
    }
}
