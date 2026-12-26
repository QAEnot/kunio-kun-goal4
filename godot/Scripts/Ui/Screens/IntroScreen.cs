using System;
using Kunio.Client.Input;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E18.q: the T358 hack's intro before the title, as its screens 01/01 (the NST logo fading in from black, its flash and shine, the boy
/// punching, the logo on white, fading out) and 01/03 (the story page between two rules, the monk blinking). Pictures and colours are the
/// pack's intro image; the timeline is <see cref="T358Intro"/> (checked frame by frame against the hack). NES lines 8-231 on the canvas.
/// Start on the story page fades it out (<see cref="T358Intro.OutLevel"/>) and then <see cref="Done"/>; so does the end of the page
/// (<see cref="T358Intro.StoryEnd"/>: the hack shows its demo there). Start on the logo skips to the story page (the hack ignores it).
/// E25.z: A does what Start does (developer 2026-12-16).
/// </summary>
public sealed class IntroScreen : UiScreen
{
    /// <summary>The canvas index of palette entry 0 (entry p is <see cref="FirstColour"/> + p): the view colours them each frame.</summary>
    public const byte FirstColour = 0x80;

    private const int FirstLine = 8;                                            // the canvas's line 0 is NES line 8
    private readonly T358Intro.Image _image;
    private readonly byte[] _attributes = new byte[64];

    public IntroScreen(Strings text, T358Intro.Image image) : base(text)
    {
        _image = image ?? throw new ArgumentNullException(nameof(image));
        Init();
    }

    /// <summary>Frames since 01/01 opened (<c>t</c> of <see cref="T358Intro"/>).</summary>
    public long Frame { get; set; }

    /// <summary>The frame Start was pressed on the story page, or -1.</summary>
    public long PressedAt { get; private set; } = -1;

    /// <summary>Start on the logo: the view jumps to the story page.</summary>
    public event Action? SkipLogo;

    /// <summary>The intro is over (the hack opens 01/09, the title fading in).</summary>
    public bool Done => PressedAt >= 0 ? Frame - PressedAt > T358Intro.OutFrames : Frame >= T358Intro.StoryEnd;

    /// <summary>The colour set and fade level of this frame.</summary>
    public (int Set, int Level) Colours()
    {
        (int set, int level) = T358Intro.Colours(Frame);
        return PressedAt >= 0 ? (set, T358Intro.OutLevel(Frame - PressedAt)) : (set, level);
    }

    /// <summary>RGB of palette entry <paramref name="position"/> in colour set <paramref name="set"/>.</summary>
    public byte Rgb(int set, int position, int k) => _image.Rgb(set, position, k);

    protected override void Build() => Elements.Add(new Picture(this));

    public override bool Pointer(int x, int y, bool click)
    {
        if (click) Command(PadBits.A);
        return true;
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & (PadBits.Start | PadBits.A)) == 0 || PressedAt >= 0) return true;   // E25.z: A skips as Start does
        if (Frame < T358Intro.StoryOpen) SkipLogo?.Invoke();
        else if (Frame >= T358Intro.StoryShown && Frame < T358Intro.StoryTimeout) PressedAt = Frame;
        return true;
    }

    private sealed class Picture : UiElement
    {
        private readonly IntroScreen _s;
        public Picture(IntroScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            long t = _s.Frame;
            bool story = T358Intro.IsStory(t);
            T358Intro.Attributes(_s._image, t, _s._attributes);
            int lines = Math.Min(canvas.Height, T358Intro.Height - FirstLine), width = Math.Min(canvas.Width, T358Intro.Width);
            for (int y = 0; y < lines; y++)
                for (int x = 0; x < width; x++)
                    canvas.Pixels[y * canvas.Width + x] = (byte)(FirstColour + T358Intro.Position(_s._image, story, _s._attributes, x, y + FirstLine));
            if (!canvas.Sprites) return;
            int boy = T358Intro.BoyFrame(t), monk = T358Intro.MonkFrame(t);
            if (boy >= 0) canvas.Objects.Add(new UiObject(T358SpriteImage.LogoType, boy, T358Intro.BoyX, T358Intro.BoyY - 7, Block: T358Intro.BoyBlock, BlockKit: true));
            if (monk >= 0) canvas.Objects.Add(new UiObject(T358SpriteImage.MonkType, monk, T358Intro.MonkX, T358Intro.MonkY - 7, Block: T358SpriteImage.MonkBlock));
        }
    }
}
