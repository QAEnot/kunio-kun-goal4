using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shows <see cref="TitleScreen"/> (E18.p) when the pack has the title image; Start goes to the main menu. Without the image
/// (a pack built without the T358 ROM) it opens the main menu at once. E18.q: after the intro the title first fades in as the hack's
/// 01/09 (<see cref="FadeIn"/>, <see cref="T358Intro.TitleDim"/>), buttons ignored.</summary>
public partial class TitleView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/Title.tscn";

    private TitleScreen? _title;
    private double _time;
    private bool _fadeIn;

    /// <summary>E18.q: the next title opens with the hack's 01/09 fade-in (set by the intro; cleared when used).</summary>
    public static bool FadeIn { get; set; }

    // Frames since the view opened.
    private long Frames => (long)(_time * 60);                                  // the NES's 60 frames a second

    /// <summary>The image's NES colours, or null.</summary>
    public static byte[]? Picture => KunioSession.Content?.TitleImage is { } file ? T358Title.Pixels(file) : null;

    protected override byte Tune => Kunio.Client.Audio.MenuMusic.Title;

    public override void _Process(double delta)
    {
        _time += delta;
        if (_title != null) _title.Frame = _fadeIn ? System.Math.Max(0, Frames - T358Intro.TitleFadeFrames) : Frames;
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
        _fadeIn = FadeIn;
        FadeIn = false;
        screen.Pressed += () =>
        {
            if (_fadeIn && Frames < T358Intro.TitleFadeFrames) return;
            if (ReadPads) GetTree().ChangeSceneToFile(MainMenuView.ScenePath);
        };
        return screen;
    }

    protected override void Finish(byte[] rgb)
    {
        if (!_fadeIn || Frames >= T358Intro.TitleFadeFrames) return;
        long frame = Frames;
        for (int i = 0; i < rgb.Length; i++) rgb[i] = T358Intro.TitleDim(rgb[i], frame);
    }
}
