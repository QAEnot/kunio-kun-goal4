using System;
using Kunio.Client.Input;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E18.p: the title screen as T358 01/0A. The background is the pack's title image (<see cref="T358Title"/>: logo, credits, "Нажмите
/// Старт!", © 1993 TECHNOS JAPAN CORP.), NES lines 8-231 on the canvas; "Нажмите Старт!" blinks as the hack's
/// (<see cref="T358Title.PressStartShown"/>). Over it, as the hack's objects 0 and 12 do (T358Machine, NOTES): the ball lies at (128, 164);
/// from frame 34 a player walks in from x 9 (3 frames a step of 3 or 4 px, the frames 5, 0, 4, 0 for 6 frames each), pushes the ball to
/// (133, 165) and stands at x 121 from frame 136. Start or A goes on (<see cref="Pressed"/>).
/// </summary>
public sealed class TitleScreen : UiScreen
{
    private static readonly int[] WalkFrames = { 5, 0, 4, 0 };

    // From frame 127 every 3 frames: the player's x and the ball's (x, y), the last one kept.
    private static readonly (int Player, int BallX, int BallY)[] Push = { (117, 129, 165), (119, 131, 165), (120, 132, 165), (121, 133, 165) };

    private readonly byte[] _picture;

    /// <param name="picture">The title image's NES colours (<see cref="T358Title.Pixels"/>).</param>
    public TitleScreen(Strings text, byte[] picture) : base(text)
    {
        _picture = picture ?? throw new ArgumentNullException(nameof(picture));
        if (picture.Length != T358Title.Width * T358Title.Height) throw new ArgumentException("Not a title image.", nameof(picture));
        Init();
    }

    /// <summary>Frames since the screen opened, from 0.</summary>
    public long Frame { get; set; }

    /// <summary>Start or A of any pad.</summary>
    public event Action? Pressed;

    /// <summary>The player (x, frame; x &lt; 0: not yet on screen) and the ball (x, y) in frame <paramref name="frame"/>, NES object
    /// coordinates.</summary>
    public static (int X, int Frame, int BallX, int BallY) Figures(long frame)
    {
        if (frame < 34) return (-1, 0, 128, 164);
        long step = (frame - 34) / 3;
        if (step < 31)
        {
            int x = 9 + (int)(step * 3 + (step + 1) / 2);
            int walk = frame < 37 ? 0 : WalkFrames[(frame - 37) / 6 % 4];
            return (x, walk, 128, 164);
        }
        var (p, bx, by) = Push[(int)Math.Min(step - 31, Push.Length - 1)];
        return (p, 0, bx, by);
    }

    protected override void Build() => Elements.Add(new Picture(this));

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & (PadBits.Start | PadBits.A)) != 0) Pressed?.Invoke();
        return true;
    }

    // The hack's blue and red exactly (a pack palette's $12 and $15 differ much, e.g. Mesen's (66, 64, 255)); white and black as the palette.
    private static byte Colour(byte nes) => nes switch { 0x12 => UiColors.TitleBlue, 0x15 => UiColors.TitleRed, _ => nes };

    private sealed class Picture : UiElement
    {
        private const int FirstLine = 8;                                        // the canvas's line 0 is NES line 8
        private readonly TitleScreen _s;
        public Picture(TitleScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            int lines = Math.Min(canvas.Height, T358Title.Height - FirstLine), width = Math.Min(canvas.Width, T358Title.Width);
            for (int y = 0; y < lines; y++)
                for (int x = 0; x < width; x++) canvas.Pixels[y * canvas.Width + x] = Colour(_s._picture[(y + FirstLine) * T358Title.Width + x]);
            if (!T358Title.PressStartShown(_s.Frame))
            {
                int x = T358Title.PressStartFirstColumn * 8, w = (T358Title.PressStartLastColumn - T358Title.PressStartFirstColumn + 1) * 8;
                canvas.Fill(x, T358Title.PressStartRow * 8 - FirstLine, w, 8, Colour(T358Title.Backdrop));
            }
            if (!canvas.Sprites) return;
            var (px, frame, bx, by) = Figures(_s.Frame);
            canvas.Objects.Add(new UiObject(T358SpriteImage.BallType, 0, bx, by - 7));
            if (px >= 0) canvas.Objects.Add(new UiObject(T358SpriteImage.PlayerType, frame, px, 164 - 7, Kit: T358SpriteImage.MenuKits[0]));
        }
    }
}
