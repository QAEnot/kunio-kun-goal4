using System;
using System.Collections.Generic;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E30.e: the waiting screen (docs/UPDATES.md §6, developer 2026-12-16): the locker room's coach and captain (E18.j) on the left and
/// mirrored on the right, the match's ball spinning in place in the middle (<see cref="WaitingBall"/>: the loader), above it centred
/// «Команды в раздевалках делают что то важное», laid out so it overlaps no sprite (<see cref="WaitingLayout"/>), and under them a
/// progress line while something is downloaded (<see cref="Progress"/>). Shown to whoever waits (a non-captain in team select and the
/// locker room, a held break, the wait for the start, downloads). Nothing to steer.
/// </summary>
public sealed class WaitingScreen : UiScreen
{
    /// <summary>The text ids (data/text); while a table lacks them, <see cref="WaitingLayout.DefaultMessage"/> and
    /// <see cref="WaitingLayout.DefaultProgress"/>.</summary>
    public const string MessageId = "wait.locker", ProgressId = "wait.progress";

    private readonly LockerFigures? _left, _right;
    private readonly WaitingBall? _ball;
    private readonly PixelBox _coach, _captain;
    private WaitingLayout? _layout;
    private string? _laidOut;

    /// <param name="text">The language's texts.</param>
    /// <param name="left">The left side's coach and captain (the host team); null: none.</param>
    /// <param name="right">The right side's, drawn mirrored; null: the left side's again.</param>
    /// <param name="image">The hack's image (the figures' frames D0-D3); null: no figures.</param>
    /// <param name="ball">The ball; null (no ROM): the font's ball glyph.</param>
    public WaitingScreen(Strings text, LockerFigures? left, LockerFigures? right, T358SpriteImage? image, WaitingBall? ball) : base(text)
    {
        _left = left;
        _right = right ?? left;
        _ball = ball;
        if (image != null && left != null)
        {
            _coach = FigureBox(image, 0xD0, 0xD1);
            _captain = FigureBox(image, 0xD2, 0xD3);
        }
        Owners = 0;
        Init();
    }

    /// <summary>Frames since the screen opened, from 1 (60 a second: the figures and the ball).</summary>
    public long Frame { get; set; } = 1;

    /// <summary>Another message instead of the locker room's (null: <see cref="MessageId"/>).</summary>
    public string? Message { get; set; }

    /// <summary>A download in progress: bytes done and in all (null: no progress line). The API of mod downloads and updates (E7.w,
    /// E30.h).</summary>
    public (long Done, long Total)? Progress { get; set; }

    /// <summary>The layout of the last frame drawn (tests, screenshots).</summary>
    public WaitingLayout? Layout => _layout;

    protected override void Build() => Elements.Add(new Scene(this));

    private string Say(string id, Func<string?, string> fallback)
    {
        string s = Text.Get(id);
        return s == id ? fallback(Text.Language) : s;
    }

    private static PixelBox FigureBox(T358SpriteImage image, int a, int b)
    {
        var pieces = new List<T358Piece>();
        var box = default(PixelBox);
        foreach (int frame in new[] { a, b })
            if (image.ObjectFrame(T358SpriteImage.MenuType, frame, pieces)) box = box.Union(PixelBox.OfPieces(pieces));
        return box;
    }

    // The font's ball (UiHeader.Ball) stands in without the ROM's ball: one 8 × 8 cell above its point.
    private static readonly PixelBox GlyphBall = new(-4, -8, 8, 8);

    private WaitingLayout LayoutFor(UiCanvas canvas, string message)
    {
        string key = $"{canvas.Width}x{canvas.Height}:{message}:{canvas.Sprites}";
        if (_layout == null || _laidOut != key)
        {
            bool figures = canvas.Sprites && _left != null;
            _layout = new WaitingLayout(canvas.Width, canvas.Height, message, UiCanvas.Measure, figures ? _coach : default, figures ? _captain : default,
                _ball?.Box ?? GlyphBall);
            _laidOut = key;
        }
        return _layout;
    }

    private sealed class Scene : UiElement
    {
        private readonly WaitingScreen _s;
        private readonly List<ObjectPixel> _pixels = new();
        public Scene(WaitingScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            string message = _s.Message ?? _s.Say(MessageId, WaitingLayout.DefaultMessage);
            WaitingLayout layout = _s.LayoutFor(canvas, message);
            foreach (WaitingLine line in layout.Lines) canvas.Text(line.X, line.Y, line.Text, UiColors.Text);
            long frame = _s.Frame;
            foreach (WaitingFigure f in layout.Figures)                       // E18.j: the coach first (on top), as the locker room
            {
                LockerFigures side = (f.Right ? _s._right : _s._left)!.Value;
                canvas.Objects.Add(f.Coach
                    ? new UiObject(T358SpriteImage.MenuType, f.Frame(frame), f.X, f.Y, side.Team, side.Coach, Kit: side.Kit.Field, Facing: f.Facing)
                    : new UiObject(T358SpriteImage.MenuType, f.Frame(frame), f.X, f.Y, side.Team, side.Captain, Keeper: true, Kit: side.Kit.Keeper, Facing: f.Facing));
            }
            if (_s._ball is { } ball)
            {
                ball.Pixels(frame, _pixels);
                foreach (ObjectPixel p in _pixels)
                {
                    int x = layout.BallX + p.X, y = layout.BallY + p.Y;
                    if (x >= 0 && y >= 0 && x < canvas.Width && y < canvas.Height) canvas.Pixels[y * canvas.Width + x] = p.Colour;
                }
            }
            else canvas.Text(layout.BallX + GlyphBall.X, layout.BallY + GlyphBall.Y, UiHeader.Ball, UiColors.Text);
            if (_s.Progress is { } progress)
            {
                string line = WaitingLayout.Progress(_s.Say(ProgressId, WaitingLayout.DefaultProgress), progress.Done, progress.Total);
                canvas.Text(layout.ProgressBox(UiCanvas.Measure(line)).X, layout.ProgressY, line, UiColors.Text);
            }
        }
    }
}
