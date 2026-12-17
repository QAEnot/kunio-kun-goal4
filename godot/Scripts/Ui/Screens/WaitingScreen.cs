using System;
using System.Collections.Generic;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Ui.Screens;

/// <summary>E30.j: what an info spectator reads around the waiting screen's figures (docs/UPDATES.md §5): header lines at the top (above
/// the message), a column of names under each side's figures, footer lines at the bottom (wrapped, E30.u). Other lines too wide are cut;
/// lines that would reach the message, the sprites or each other are left out.</summary>
public sealed record WaitingInfo(IReadOnlyList<string> Header, IReadOnlyList<string> Left, IReadOnlyList<string> Right, IReadOnlyList<string> Footer);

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
    /// <see cref="WaitingLayout.DefaultProgress"/> (below 1 MB <see cref="WaitingLayout.DefaultSmallProgress"/>).</summary>
    public const string MessageId = "wait.locker", ProgressId = "wait.progress", SmallProgressId = "wait.progress.kb";

    private readonly WaitingBall? _ball;
    private readonly PixelBox _coach, _captain;
    private WaitingLayout? _layout;
    private string? _laidOut;

    /// <param name="text">The language's texts.</param>
    /// <param name="left">The left side's coach and captain (the host team); null: none.</param>
    /// <param name="right">The right side's, drawn mirrored; null: none.</param>
    /// <param name="image">The hack's image (the figures' frames D0-D3); null: no figures.</param>
    /// <param name="ball">The ball; null (no ROM): the font's ball glyph.</param>
    public WaitingScreen(Strings text, LockerFigures? left, LockerFigures? right, T358SpriteImage? image, WaitingBall? ball) : base(text)
    {
        Left = left;
        Right = right;
        _ball = ball;
        if (image != null)
        {
            _coach = FigureBox(image, 0xD0, 0xD1);
            _captain = FigureBox(image, 0xD2, 0xD3);
        }
        Owners = 0;
        Init();
    }

    /// <summary>Frames since the screen opened, from 1 (60 a second: the figures and the ball).</summary>
    public long Frame { get; set; } = 1;

    /// <summary>The left side's figures; null: none (E30.u: settable any time, each side on its own).</summary>
    public LockerFigures? Left { get; set; }

    /// <summary>The right side's, drawn mirrored; null: none.</summary>
    public LockerFigures? Right { get; set; }

    /// <summary>Another message instead of the locker room's (null: <see cref="MessageId"/>).</summary>
    public string? Message { get; set; }

    /// <summary>A download in progress: bytes done and in all (null: no progress line). The API of mod downloads and updates (E7.w,
    /// E30.h).</summary>
    public (long Done, long Total)? Progress { get; set; }

    /// <summary>E30.j: the room's information around the figures (an info spectator); null: none.</summary>
    public WaitingInfo? Info { get; set; }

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
        bool figures = canvas.Sprites && (Left != null || Right != null);       // one side alone keeps its place
        string key = $"{canvas.Width}x{canvas.Height}:{message}:{figures}";
        if (_layout == null || _laidOut != key)
        {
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
                if ((f.Right ? _s.Right : _s.Left) is not { } side) continue;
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
                string format = WaitingLayout.IsSmall(progress.Total) ? _s.Say(SmallProgressId, WaitingLayout.DefaultSmallProgress)
                    : _s.Say(ProgressId, WaitingLayout.DefaultProgress);
                string line = WaitingLayout.Progress(format, progress.Done, progress.Total);
                canvas.Text(layout.ProgressBox(UiCanvas.Measure(line)).X, layout.ProgressY, line, UiColors.Text);
            }
            if (_s.Info is { } info) DrawInfo(canvas, layout, info, _s.Progress != null);
        }

        // E30.j: the header above the message (or the sprites), the names under the figures (and the progress line), the footer at the
        // bottom; each line centred in its column, the footer's wrapped, the others cut to fit.
        private static void DrawInfo(UiCanvas canvas, WaitingLayout layout, WaitingInfo info, bool progress)
        {
            int top = layout.Lines.Count > 0 ? layout.Lines[0].Y : layout.ProgressY;
            foreach (PixelBox box in layout.Sprites) if (!box.IsEmpty) top = Math.Min(top, box.Y);
            int full = canvas.Width - 2 * WaitingLayout.Margin;
            for (int i = 0, y = 8; i < info.Header.Count && y + WaitingLayout.GlyphHeight <= top - 4; i++, y += WaitingLayout.LineHeight)
                Centred(canvas, info.Header[i], canvas.Width / 2, full, y, i == 0 ? UiColors.Text : UiColors.Other);

            var footer = new List<string>();
            foreach (string line in info.Footer) footer.AddRange(WaitingLayout.Wrap(line, full, UiCanvas.Measure));
            int footerTop = canvas.Height - 4 - footer.Count * WaitingLayout.LineHeight;
            for (int i = 0; i < footer.Count; i++)
                Centred(canvas, footer[i], canvas.Width / 2, full, footerTop + 2 + i * WaitingLayout.LineHeight, UiColors.Dim);

            int y0 = layout.ProgressY + (progress ? WaitingLayout.LineHeight : 0);
            foreach (PixelBox box in layout.Sprites) if (!box.IsEmpty) y0 = Math.Max(y0, box.Bottom + 4);
            int half = canvas.Width / 2 - 8;
            for (int side = 0; side < 2; side++)
            {
                IReadOnlyList<string> names = side == 0 ? info.Left : info.Right;
                int centre = side == 0 ? canvas.Width / 4 : canvas.Width * 3 / 4;
                for (int i = 0, y = y0; i < names.Count && y + WaitingLayout.GlyphHeight <= footerTop; i++, y += WaitingLayout.LineHeight)
                    Centred(canvas, names[i], centre, half, y, UiColors.Other);
            }
        }

        private static void Centred(UiCanvas canvas, string text, int centre, int maxWidth, int y, byte colour)
        {
            string line = Cut(text, maxWidth);
            int x = Math.Max(0, centre - UiCanvas.Measure(line) / 2);
            canvas.Text(x, y, line, colour);
        }

        /// <summary>The longest start of <paramref name="text"/> that fits <paramref name="maxWidth"/> pixels.</summary>
        public static string Cut(string text, int maxWidth)
        {
            if (UiCanvas.Measure(text) <= maxWidth) return text;
            int n = text.Length;
            while (n > 0 && UiCanvas.Measure(text[..n]) > maxWidth) n--;
            return text[..n].TrimEnd();
        }
    }
}
