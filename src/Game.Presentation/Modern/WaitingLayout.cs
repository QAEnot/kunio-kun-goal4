using System;
using System.Collections.Generic;
using Kunio.Game.Core;
using Kunio.Game.Core.Sprites;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>E30.e: a rectangle of canvas pixels: <see cref="X"/>, <see cref="Y"/> its top left, <see cref="Right"/> and
    /// <see cref="Bottom"/> exclusive; empty when <see cref="Width"/> or <see cref="Height"/> is 0.</summary>
    public readonly struct PixelBox : IEquatable<PixelBox>
    {
        public PixelBox(int x, int y, int width, int height)
        {
            if (width < 0 || height < 0) throw new ArgumentOutOfRangeException(nameof(width));
            X = x; Y = y; Width = width; Height = height;
        }

        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }
        public int Right => X + Width;
        public int Bottom => Y + Height;
        public bool IsEmpty => Width == 0 || Height == 0;

        public PixelBox Offset(int dx, int dy) => IsEmpty ? this : new PixelBox(X + dx, Y + dy, Width, Height);

        /// <summary>Mirrored about x = 0 (pixel x goes to −x − 1), as a figure on the right side is to its point.</summary>
        public PixelBox Mirrored => IsEmpty ? this : new PixelBox(-Right, Y, Width, Height);

        /// <summary>The smallest box holding both (an empty one adds nothing).</summary>
        public PixelBox Union(PixelBox other)
        {
            if (IsEmpty) return other;
            if (other.IsEmpty) return this;
            int x = X < other.X ? X : other.X, y = Y < other.Y ? Y : other.Y;
            int right = Right > other.Right ? Right : other.Right, bottom = Bottom > other.Bottom ? Bottom : other.Bottom;
            return new PixelBox(x, y, right - x, bottom - y);
        }

        public bool Overlaps(PixelBox other) =>
            !IsEmpty && !other.IsEmpty && X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

        /// <summary>The box of a hack menu object's <paramref name="pieces"/> relative to its point, drawn as every menu object is (mirrored:
        /// a piece at x − dx − 8, y + dy, 8 × 8; <c>MenuSprites</c>, E18.f).</summary>
        public static PixelBox OfPieces(IEnumerable<T358Piece> pieces)
        {
            if (pieces is null) throw new ArgumentNullException(nameof(pieces));
            var box = default(PixelBox);
            foreach (T358Piece p in pieces) box = box.Union(new PixelBox(-p.Dx - 8, p.Dy, 8, 8));
            return box;
        }

        /// <summary>The box of drawn pixels (offsets from an object's point).</summary>
        public static PixelBox OfPixels(IEnumerable<ObjectPixel> pixels)
        {
            if (pixels is null) throw new ArgumentNullException(nameof(pixels));
            var box = default(PixelBox);
            foreach (ObjectPixel p in pixels) box = box.Union(new PixelBox(p.X, p.Y, 1, 1));
            return box;
        }

        public bool Equals(PixelBox other) => X == other.X && Y == other.Y && Width == other.Width && Height == other.Height;
        public override bool Equals(object? obj) => obj is PixelBox other && Equals(other);
        public override int GetHashCode() => ((X * 397 ^ Y) * 397 ^ Width) * 397 ^ Height;
        public override string ToString() => $"({X}, {Y}, {Width} x {Height})";
    }

    /// <summary>E30.e: a figure of the waiting screen: the hack's menu frame at an object point; <see cref="Facing"/> the right side's (not
    /// mirrored, so it looks the other way: the left side mirrored).</summary>
    public readonly struct WaitingFigure
    {
        public WaitingFigure(bool right, bool coach, int x, int y) { Right = right; Coach = coach; X = x; Y = y; }
        public bool Right { get; }
        public bool Coach { get; }
        public int X { get; }
        public int Y { get; }
        public bool Facing => Right;

        /// <summary>The frame at <paramref name="frame"/> (frames since the screen opened, from 1).</summary>
        public int Frame(long frame) => Coach ? WaitingLayout.CoachFrame(frame) : WaitingLayout.CaptainFrame(frame);
    }

    /// <summary>E30.e: a line of the waiting screen's text at its left edge and top line.</summary>
    public readonly struct WaitingLine
    {
        public WaitingLine(string text, int x, int y, int width) { Text = text; X = x; Y = y; Width = width; }
        public string Text { get; }
        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public PixelBox Box => new PixelBox(X, Y, Width, WaitingLayout.GlyphHeight);
    }

    /// <summary>
    /// E30.e (docs/UPDATES.md §6, developer 2026-12-16): the waiting screen, laid out on a canvas of any size. The locker room's figures
    /// (E18.j: the coach, frames D0/D1, and the captain, D2/D3, at the locker room's points) on the left and mirrored on the right, a ball
    /// spinning in place in the middle (the loader), the text centred above it in as few balanced lines as fit, and a progress line under
    /// the sprites. Top to bottom: the text, <see cref="TextGap"/>, the band of sprites (the ball centred in it), <see cref="ProgressGap"/>,
    /// the progress line; the whole block centred on the canvas, so the text lies above every sprite and never overlaps one.
    /// </summary>
    public sealed class WaitingLayout
    {
        public const int GlyphHeight = 8, LineHeight = 10, Margin = 16, TextGap = 12, ProgressGap = 8;

        /// <summary>E18.j: the locker room's object points (canvas, object y − 7) of the coach and the captain of the left side on the
        /// 256-pixel canvas (<c>LockerRoomScreen</c>); on a wider canvas they keep their distance from the centre.</summary>
        public const int CoachX = 100, CoachY = 114 - 7, CaptainX = 60, CaptainY = 116 - 7, ClassicWidth = 256;

        /// <summary>The messages while no text table has them (the developer's wording, UPDATES.md §6).</summary>
        public const string MessageRu = "Команды в раздевалках делают что то важное",
            MessageEn = "The teams are doing something important in the locker rooms",
            ProgressRu = "Загрузка {0} / {1} МБ", ProgressEn = "Loading {0} / {1} MB",
            SmallProgressRu = "Загрузка {0} / {1} КБ", SmallProgressEn = "Loading {0} / {1} KB";

        private const long Kibibyte = 1024, Mebibyte = 1024 * 1024;

        private readonly List<WaitingLine> _lines = new List<WaitingLine>();
        private readonly List<WaitingFigure> _figures = new List<WaitingFigure>();
        private readonly List<PixelBox> _sprites = new List<PixelBox>();

        /// <param name="width">The canvas (256 × 224 for the menus, 416 × 234 for the 16:9 view).</param>
        /// <param name="height">The canvas's lines.</param>
        /// <param name="text">The message; '\n' breaks a line.</param>
        /// <param name="measure">A line's width in pixels (the UI font's).</param>
        /// <param name="coach">The coach's box over frames D0/D1 relative to its point (<see cref="PixelBox.OfPieces"/>); empty: no figures.</param>
        /// <param name="captain">The captain's over D2/D3.</param>
        /// <param name="ball">The ball's over its spin frames relative to its point (<see cref="WaitingBall.Box"/>).</param>
        public WaitingLayout(int width, int height, string text, Func<string, int> measure, PixelBox coach, PixelBox captain, PixelBox ball)
        {
            if (width < 2 * Margin + 8 || height < GlyphHeight) throw new ArgumentOutOfRangeException(nameof(width));
            if (text is null) throw new ArgumentNullException(nameof(text));
            if (measure is null) throw new ArgumentNullException(nameof(measure));
            Width = width;
            Height = height;

            int shift = width / 2 - ClassicWidth / 2;
            bool figures = !coach.IsEmpty || !captain.IsEmpty;
            if (figures)
            {
                _figures.Add(new WaitingFigure(false, true, CoachX + shift, CoachY));
                _figures.Add(new WaitingFigure(false, false, CaptainX + shift, CaptainY));
                _figures.Add(new WaitingFigure(true, true, width - (CoachX + shift), CoachY));
                _figures.Add(new WaitingFigure(true, false, width - (CaptainX + shift), CaptainY));
            }
            var band = default(PixelBox);
            foreach (WaitingFigure f in _figures) band = band.Union(FigureBox(f, coach, captain));
            int ballX = (width - ball.X - ball.Right) / 2;
            int ballY = band.IsEmpty ? -ball.Y : (band.Y + band.Bottom - ball.Y - ball.Bottom) / 2;
            PixelBox sprites = band.Union(ball.Offset(ballX, ballY));

            List<string> lines = Wrap(text, width - 2 * Margin, measure);
            int textHeight = lines.Count == 0 ? 0 : (lines.Count - 1) * LineHeight + GlyphHeight;
            int total = textHeight + (textHeight > 0 ? TextGap : 0) + sprites.Height + ProgressGap + GlyphHeight;
            int top = (height - total) / 2;
            int dy = top + textHeight + (textHeight > 0 ? TextGap : 0) - sprites.Y;

            for (int i = 0; i < lines.Count; i++)
            {
                int w = measure(lines[i]);
                _lines.Add(new WaitingLine(lines[i], (width - w) / 2, top + i * LineHeight, w));
            }
            for (int i = 0; i < _figures.Count; i++)
            {
                WaitingFigure f = _figures[i];
                _figures[i] = new WaitingFigure(f.Right, f.Coach, f.X, f.Y + dy);
                _sprites.Add(FigureBox(_figures[i], coach, captain));
            }
            BallX = ballX;
            BallY = ballY + dy;
            BallBox = ball.Offset(BallX, BallY);
            if (!BallBox.IsEmpty) _sprites.Add(BallBox);
            ProgressY = sprites.Offset(0, dy).Bottom + ProgressGap;
            Fits = top >= 0 && ProgressY + GlyphHeight <= height;
            foreach (WaitingLine l in _lines) Fits &= l.X >= Margin && l.X + l.Width <= width - Margin;
            foreach (PixelBox b in _sprites) Fits &= b.X >= 0 && b.Right <= width && b.Y >= 0 && b.Bottom <= height;
        }

        public int Width { get; }
        public int Height { get; }

        /// <summary>The text lines, centred, top to bottom.</summary>
        public IReadOnlyList<WaitingLine> Lines => _lines;

        /// <summary>The coach and captain on the left, then on the right (none without figure boxes); the first is drawn on top.</summary>
        public IReadOnlyList<WaitingFigure> Figures => _figures;

        /// <summary>The ball's point (its pixels are offsets from it).</summary>
        public int BallX { get; }
        public int BallY { get; }
        public PixelBox BallBox { get; }

        /// <summary>The boxes of every sprite on the canvas (the figures', the ball's).</summary>
        public IReadOnlyList<PixelBox> Sprites => _sprites;

        /// <summary>The top line of the progress line (centred under the sprites).</summary>
        public int ProgressY { get; }

        /// <summary>Everything is on the canvas inside the margins.</summary>
        public bool Fits { get; }

        /// <summary>The progress line's box for <paramref name="text"/> (<paramref name="measure"/>d), centred.</summary>
        public PixelBox ProgressBox(int textWidth) => new PixelBox((Width - textWidth) / 2, ProgressY, textWidth, GlyphHeight);

        private static PixelBox FigureBox(WaitingFigure f, PixelBox coach, PixelBox captain)
        {
            PixelBox box = f.Coach ? coach : captain;
            return (f.Right ? box.Mirrored : box).Offset(f.X, f.Y);
        }

        /// <summary>E18.j: the coach's frame (D0/D1, each 9 frames) at <paramref name="frame"/> frames since the screen opened (from 1).</summary>
        public static int CoachFrame(long frame) => 0xD0 + (int)(Since(frame) / 9 % 2);

        /// <summary>E18.j: the captain's frame: D3 for 6 frames three times a 62-frame round, from its 33rd frame, else D2.</summary>
        public static int CaptainFrame(long frame)
        {
            int round = (int)(Since(frame) % 62);
            return round >= 32 && (round - 32) % 12 < 6 ? 0xD3 : 0xD2;
        }

        private static long Since(long frame) => frame > 1 ? frame - 1 : 0;

        /// <summary>The message of <paramref name="language"/> while no text table has it.</summary>
        public static string DefaultMessage(string? language) => language == "ru" ? MessageRu : MessageEn;

        /// <summary>The progress format ({0} done, {1} total, in MB) of <paramref name="language"/> while no text table has it.</summary>
        public static string DefaultProgress(string? language) => language == "ru" ? ProgressRu : ProgressEn;

        /// <summary>E30.u: the same in KB, for a download below 1 MB.</summary>
        public static string DefaultSmallProgress(string? language) => language == "ru" ? SmallProgressRu : SmallProgressEn;

        /// <summary>E30.u: a download of <paramref name="total"/> bytes is shown in KB.</summary>
        public static bool IsSmall(long total) => total < Mebibyte;

        /// <summary><paramref name="bytes"/> in MiB with one decimal, rounded down ("12.4"); integer only.</summary>
        public static string Megabytes(long bytes) => Tenths(bytes, Mebibyte);

        private static string Tenths(long bytes, long unit)
        {
            if (bytes < 0) throw new ArgumentOutOfRangeException(nameof(bytes));
            long tenths = bytes * 10 / unit;
            return (tenths / 10).ToString(System.Globalization.CultureInfo.InvariantCulture) + "." + (tenths % 10).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>The progress line from <paramref name="format"/> ({0} done, {1} total): in MB, in KB when <see cref="IsSmall"/>.</summary>
        public static string Progress(string format, long done, long total)
        {
            if (format is null) throw new ArgumentNullException(nameof(format));
            if (total < 0 || done < 0) throw new ArgumentOutOfRangeException(nameof(done));
            if (done > total) done = total;
            long unit = IsSmall(total) ? Kibibyte : Mebibyte;
            return format.Replace("{0}", Tenths(done, unit)).Replace("{1}", Tenths(total, unit));
        }

        /// <summary>Words of <paramref name="text"/> in as few lines as fit <paramref name="maxWidth"/>, then balanced: the narrowest
        /// width that keeps that count (a word wider than a line stands alone). '\n' breaks a line.</summary>
        public static List<string> Wrap(string text, int maxWidth, Func<string, int> measure)
        {
            if (text is null) throw new ArgumentNullException(nameof(text));
            if (measure is null) throw new ArgumentNullException(nameof(measure));
            var all = new List<string>();
            foreach (string paragraph in text.Split('\n'))
            {
                List<string> best = Greedy(paragraph, maxWidth, measure, out _);
                for (int limit = maxWidth - 1; limit > 0; limit--)
                {
                    List<string> tried = Greedy(paragraph, limit, measure, out bool overflow);
                    if (overflow || tried.Count != best.Count) break;
                    best = tried;
                }
                all.AddRange(best);
            }
            return all;
        }

        private static List<string> Greedy(string text, int limit, Func<string, int> measure, out bool overflow)
        {
            overflow = false;
            var lines = new List<string>();
            string line = "";
            foreach (string word in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string longer = line.Length == 0 ? word : line + " " + word;
                if (line.Length == 0 || measure(longer) <= limit) line = longer;
                else { lines.Add(line); line = word; }
                if (measure(line) > limit) overflow = true;
            }
            if (line.Length > 0) lines.Add(line);
            return lines;
        }
    }

    /// <summary>
    /// E30.e: the waiting screen's ball (the loader): the match's ball (<see cref="BallSprite"/>) rolling in place: animation bytes 0-3
    /// as 06:9642 steps <c>$94</c> (bit 7 set: moving right, not mirrored), one step every <see cref="Period"/> frames, the slowest roll
    /// of 06:96D5 (its last entry, below the first speed threshold of 06:96D0); the ball's sprite set at kickoff (00:BDC9) and its CHR
    /// bank for each frame as far $16 picks it (<see cref="ClassicSpriteBanks.SelectBallBank"/>, dry weather).
    /// </summary>
    public sealed class WaitingBall
    {
        public const int Frames = 4;
        private const int Ball = 12, RollPeriods = 0x96D5, RollSpeeds = 5;

        private readonly BallSprite _sprite;
        private readonly byte _set;
        private readonly byte[] _banks = new byte[Frames];

        public WaitingBall(ClassicPrgRom rom, ReadOnlyMemory<byte> chr)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            _sprite = new BallSprite(rom, chr);
            _set = rom.ReadByte(ClassicRomAddress.Source(0, (ushort)(0xBDC9 + Ball)));
            Period = rom.ReadByte(ClassicRomAddress.Source(6, (ushort)(RollPeriods + RollSpeeds - 1)));
            if (Period == 0) throw new NotSupportedException("The ball's slowest roll period (06:96D9) is 0.");
            var ram = new byte[ClassicMatch.StateSize];
            var pixels = new List<ObjectPixel>();
            for (int k = 0; k < Frames; k++)
            {
                var image = new ClassicImage(ram);
                image.Ball.Animation = Animation(k);
                ClassicSpriteBanks.SelectBallBank(ram, rom);
                _banks[k] = image.SpriteBank(3);
                _sprite.Pixels(Animation(k), _set, _banks[k], pixels);
                Box = Box.Union(PixelBox.OfPixels(pixels));
            }
        }

        /// <summary>Frames per roll step (06:96D9).</summary>
        public int Period { get; }

        /// <summary>The box over the spin frames relative to the ball's point.</summary>
        public PixelBox Box { get; }

        /// <summary>The spin frame (0-3) at <paramref name="frame"/> frames since the screen opened.</summary>
        public int Step(long frame) => (int)((frame > 0 ? frame : 0) / Period % Frames);

        /// <summary>The ball's pixels at <paramref name="frame"/> into <paramref name="into"/> (offsets from its point, NES colours).</summary>
        public void Pixels(long frame, List<ObjectPixel> into)
        {
            int k = Step(frame);
            _sprite.Pixels(Animation(k), _set, _banks[k], into);
        }

        private static byte Animation(int k) => (byte)(0x80 | k);
    }
}
