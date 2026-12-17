using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E30.e: the waiting screen's layout (docs/UPDATES.md §6): figures left and mirrored right, the ball centred, the text centred
/// above every sprite at 4:3 and 16:9 in Russian and English, the progress line under them.</summary>
public sealed class WaitingScreenTests(ITestOutputHelper output)
{
    // The menus' canvas (4:3) and the 16:9 view's.
    public static TheoryData<int, int, string> Canvases()
    {
        var data = new TheoryData<int, int, string>();
        foreach ((int w, int h) in new[] { (256, 224), (ModernView.WideWidth, ModernView.WideHeight) })
            foreach (string language in new[] { "ru", "en" }) data.Add(w, h, language);
        return data;
    }

    private static int Measure(string s) => PixelFont.Measure(s);

    // The texts as the game's tables give them (the defaults while the tables lack the ids): the widest of each language.
    private static string Message(string language) => WaitingLayout.DefaultMessage(language);

    // Boxes of the real figures when the hack's image is local, else boxes as wide and tall as a figure can be (two 8-pixel pieces
    // either side of the point, four rows up): the layout must hold for both.
    private static (PixelBox Coach, PixelBox Captain) FigureBoxes(T358SpriteImage? image)
    {
        if (image == null) return (new PixelBox(-16, -32, 32, 33), new PixelBox(-16, -32, 32, 33));
        var pieces = new List<T358Piece>();
        PixelBox Of(int a, int b)
        {
            var box = default(PixelBox);
            foreach (int f in new[] { a, b })
            {
                Assert.True(image.ObjectFrame(T358SpriteImage.MenuType, f, pieces));
                box = box.Union(PixelBox.OfPieces(pieces));
            }
            return box;
        }
        return (Of(0xD0, 0xD1), Of(0xD2, 0xD3));
    }

    private static T358SpriteImage? Image()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        return File.Exists(path) ? T358SpriteImage.Parse(T358Sprites.PackFile(File.ReadAllBytes(path))) : null;
    }

    private static WaitingBall? Ball() =>
        LocalAssets.Rom is { } rom ? new WaitingBall(new ClassicPrgRom(rom.Prg, rom.Chr), rom.Chr) : null;

    private static readonly PixelBox SomeBall = new(0, -16, 16, 16);

    [Theory]
    [MemberData(nameof(Canvases))]
    public void TextIsCentredAboveEverySprite(int width, int height, string language)
    {
        (PixelBox coach, PixelBox captain) = FigureBoxes(Image());
        PixelBox ball = Ball()?.Box ?? SomeBall;
        var layout = new WaitingLayout(width, height, Message(language), Measure, coach, captain, ball);
        output.WriteLine($"{width}x{height} {language}: {string.Join(" | ", layout.Lines.Select(l => $"{l.Text} @{l.X},{l.Y}"))}; ball {layout.BallBox}");
        Assert.True(layout.Fits);
        Assert.InRange(layout.Lines.Count, 1, 3);
        Assert.Equal(Message(language), string.Join(" ", layout.Lines.Select(l => l.Text)));
        Assert.Equal(5, layout.Sprites.Count);
        foreach (WaitingLine line in layout.Lines)
        {
            Assert.InRange(line.Width, 1, width - 2 * WaitingLayout.Margin);
            Assert.InRange(width - line.X - line.Width - line.X, 0, 7);           // centred (to the pixel the halving leaves)
            foreach (PixelBox sprite in layout.Sprites)
            {
                Assert.False(line.Box.Overlaps(sprite), $"'{line.Text}' {line.Box} overlaps {sprite}");
                Assert.True(line.Box.Bottom + WaitingLayout.TextGap <= sprite.Y, $"'{line.Text}' not above {sprite}");
            }
        }
        // Lines balanced: no line more than one word's width longer than the others need.
        int widest = layout.Lines.Max(l => l.Width), narrowest = layout.Lines.Min(l => l.Width);
        Assert.True(widest - narrowest <= width / 2, $"{widest} vs {narrowest}");
        // The ball under the text in the middle; the right side the left mirrored.
        Assert.InRange(layout.BallBox.X + layout.BallBox.Right, width - 1, width + 1);
        Assert.True(layout.Lines[^1].Box.Bottom <= layout.BallBox.Y);
        for (int i = 0; i < 2; i++)
        {
            WaitingFigure left = layout.Figures[i], right = layout.Figures[i + 2];
            Assert.False(left.Facing);
            Assert.True(right.Facing);
            Assert.Equal(left.Coach, right.Coach);
            Assert.Equal(width, left.X + right.X);
            Assert.Equal(left.Y, right.Y);
            PixelBox l = layout.Sprites[i], r = layout.Sprites[i + 2];
            Assert.Equal(width, l.X + r.Right);
            Assert.False(l.Overlaps(layout.BallBox) || r.Overlaps(layout.BallBox));
        }
        // The progress line (the widest a download shows) under every sprite and on the canvas.
        string progress = WaitingLayout.Progress(WaitingLayout.DefaultProgress(language), 999L << 20, 999L << 20);
        PixelBox bar = layout.ProgressBox(Measure(progress));
        Assert.True(bar.X >= 0 && bar.Right <= width && bar.Bottom <= height);
        Assert.All(layout.Sprites, s => Assert.True(s.Bottom <= bar.Y));
    }

    // The figures keep the locker room's points on the 4:3 canvas (E18.j) and their distance from the centre at 16:9.
    [Fact]
    public void FiguresKeepTheLockerRoomsPoints()
    {
        var box = new PixelBox(-8, -24, 16, 24);
        var classic = new WaitingLayout(256, 224, "x", Measure, box, box, SomeBall);
        Assert.Equal(WaitingLayout.CoachX, classic.Figures[0].X);
        Assert.Equal(WaitingLayout.CaptainX, classic.Figures[1].X);
        Assert.Equal(WaitingLayout.CaptainY - WaitingLayout.CoachY, classic.Figures[1].Y - classic.Figures[0].Y);
        var wide = new WaitingLayout(416, 234, "x", Measure, box, box, SomeBall);
        Assert.Equal(208 - (128 - WaitingLayout.CoachX), wide.Figures[0].X);
        Assert.Equal(416 - wide.Figures[0].X, wide.Figures[2].X);
        // Without the hack's figures the screen has only the text and the ball.
        var bare = new WaitingLayout(256, 224, "x", Measure, default, default, SomeBall);
        Assert.Empty(bare.Figures);
        Assert.Single(bare.Sprites);
        Assert.True(bare.Fits);
    }

    // E18.j's animation (as LockerRoomScreen ran it): the coach D0/D1 each 9 frames, the captain D3 for 6 frames three times a 62-frame
    // round from its 33rd frame.
    [Fact]
    public void FiguresAnimateAsInTheLockerRoom()
    {
        Assert.Equal(0xD0, WaitingLayout.CoachFrame(1));
        Assert.Equal(0xD0, WaitingLayout.CoachFrame(9));
        Assert.Equal(0xD1, WaitingLayout.CoachFrame(10));
        Assert.Equal(0xD0, WaitingLayout.CoachFrame(19));
        var d3 = Enumerable.Range(1, 62).Where(f => WaitingLayout.CaptainFrame(f) == 0xD3).ToArray();
        Assert.Equal(new[] { 33, 34, 35, 36, 37, 38, 45, 46, 47, 48, 49, 50, 57, 58, 59, 60, 61, 62 }, d3);
        Assert.Equal(0xD2, WaitingLayout.CaptainFrame(63));
    }

    [Fact]
    public void WrapBalancesAndProgressIsInteger()
    {
        Assert.Equal(new[] { "Команды в раздевалках", "делают что то важное" }, WaitingLayout.Wrap(WaitingLayout.MessageRu, 224, Measure));
        Assert.Equal(new[] { "aaaa", "bb" }, WaitingLayout.Wrap("aaaa\nbb", 224, Measure));
        Assert.Equal(new[] { "toolongword" }, WaitingLayout.Wrap("toolongword", 16, Measure));
        Assert.Equal("12.4", WaitingLayout.Megabytes(13_003_000));
        Assert.Equal("0.0", WaitingLayout.Megabytes(0));
        Assert.Equal("Загрузка 12.4 / 74.0 МБ", WaitingLayout.Progress(WaitingLayout.ProgressRu, 13_003_000, 74L << 20));
        Assert.Equal("Loading 74.0 / 74.0 MB", WaitingLayout.Progress(WaitingLayout.ProgressEn, 80L << 20, 74L << 20));
    }

    // E30.u: below 1 MB in KB (the smoke's 1651-byte mod showed "0.0 / 0.0 МБ"); the unit goes by the total.
    [Fact]
    public void SmallDownloadsShowKilobytes()
    {
        string small = WaitingLayout.DefaultSmallProgress("ru"), big = WaitingLayout.DefaultProgress("ru");
        Assert.True(WaitingLayout.IsSmall(1651));
        Assert.Equal("Загрузка 0.7 / 1.6 КБ", WaitingLayout.Progress(small, 771, 1651));
        Assert.Equal("Загрузка 1023.9 / 1023.9 КБ", WaitingLayout.Progress(small, (1 << 20) - 1, (1 << 20) - 1));
        Assert.False(WaitingLayout.IsSmall(1 << 20));
        Assert.Equal("Загрузка 0.0 / 1.0 МБ", WaitingLayout.Progress(big, 771, 1 << 20));
        Assert.Equal("Loading 0.0 / 0.0 KB", WaitingLayout.Progress(WaitingLayout.DefaultSmallProgress("en"), 0, 0));
    }

    // E30.u: the watcher's footer on the 4:3 canvas: one line with the version, so that six names a side keep their rows; a longer text
    // is wrapped, not cut.
    [Theory]
    [InlineData("ru")]
    [InlineData("en")]
    public void WatchFooterFitsTheClassicCanvas(string language)
    {
        Strings text = Strings.Create(language, null);
        int full = 256 - 2 * WaitingLayout.Margin;
        Assert.Single(WaitingLayout.Wrap(text.Format("net.info.version", language == "ru" ? "0.10.12" : "0.1.1"), full, Measure));
        string old = text.Format("net.update.watching", "0.1.1");
        List<string> lines = WaitingLayout.Wrap(old, full, Measure);
        Assert.Equal(old, string.Join(" ", lines));
        Assert.All(lines, l => Assert.InRange(Measure(l), 1, full));
    }

    // The ball: the match's ball rolling in place, four frames every 06:96D9 frames, each drawn, the box over all of them.
    [SkippableFact]
    public void BallSpinsInPlaceWithTheMatchsFrames()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        WaitingBall ball = Ball()!;
        output.WriteLine($"period {ball.Period}, box {ball.Box}");
        Assert.Equal(5, ball.Period);
        var pixels = new List<ObjectPixel>();
        var looks = new HashSet<string>();
        for (int f = 0; f < WaitingBall.Frames * ball.Period; f += ball.Period)
        {
            ball.Pixels(f, pixels);
            Assert.NotEmpty(pixels);
            Assert.All(pixels, p => Assert.True(p.X >= ball.Box.X && p.X < ball.Box.Right && p.Y >= ball.Box.Y && p.Y < ball.Box.Bottom));
            looks.Add(string.Join(",", pixels.OrderBy(p => p.Y).ThenBy(p => p.X).Select(p => $"{p.X}:{p.Y}:{p.Colour}")));
        }
        Assert.True(looks.Count >= 2, "the ball's frames should differ");
        Assert.Equal(ball.Step(0), ball.Step(ball.Period - 1));
        Assert.Equal(0, ball.Step(WaitingBall.Frames * ball.Period));
    }

    // Pixel check with the real figures and ball (both local): no glyph pixel of the text on a sprite pixel; with KUNIO_WAITING_PNG set
    // the screens are saved there for a look.
    [SkippableTheory]
    [MemberData(nameof(Canvases))]
    public void NoTextPixelOnASpritePixel(int width, int height, string language)
    {
        T358SpriteImage? image = Image();
        WaitingBall? ball = Ball();
        Skip.If(image == null || ball == null, "the T358 image or the ROM is not local");
        (PixelBox coach, PixelBox captain) = FigureBoxes(image);
        var layout = new WaitingLayout(width, height, Message(language), Measure, coach, captain, ball!.Box);
        PixelFont font = PixelFont.Create();
        var text = new byte[width * height];
        foreach (WaitingLine line in layout.Lines) font.Draw(text, width, line.X, line.Y, line.Text, 1);
        string progress = WaitingLayout.Progress(WaitingLayout.DefaultProgress(language), 13_003_000, 74L << 20);
        font.Draw(text, width, layout.ProgressBox(Measure(progress)).X, layout.ProgressY, progress, 1);
        var sprites = new byte[width * height];
        var pieces = new List<T358Piece>();
        for (long frame = 1; frame <= 62; frame++)
        {
            foreach (WaitingFigure f in layout.Figures)
            {
                int id = f.Frame(frame);
                Assert.True(image!.ObjectFrame(T358SpriteImage.MenuType, id, pieces));
                foreach (T358Piece p in pieces)
                {
                    int left = f.Facing ? f.X + p.Dx : f.X - p.Dx - 8, top = f.Y + p.Dy;
                    bool mirror = ((f.Facing ? p.Attributes : p.Attributes ^ 0x40) & 0x40) != 0, flip = (p.Attributes & 0x80) != 0;
                    int tile = image.ObjectTile(T358SpriteImage.MenuType, id, p.Tile, 0, 0, !f.Coach);
                    for (int r = 0; r < 8; r++)
                        for (int c = 0; c < 8; c++)
                        {
                            int x = left + c, y = top + r;
                            if (x < 0 || y < 0 || x >= width || y >= height) continue;
                            int slot = image.Pixel(tile, flip ? 7 - r : r, mirror ? 7 - c : c);
                            if (slot != 0 && sprites[y * width + x] == 0) sprites[y * width + x] = 0x16;
                        }
                }
            }
            var pixels = new List<ObjectPixel>();
            ball.Pixels(frame, pixels);
            foreach (ObjectPixel p in pixels)
            {
                int x = layout.BallX + p.X, y = layout.BallY + p.Y;
                if (x >= 0 && y >= 0 && x < width && y < height) sprites[y * width + x] = p.Colour;
            }
        }
        int drawn = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (sprites[i] != 0) drawn++;
            Assert.False(text[i] != 0 && sprites[i] != 0, $"text over a sprite at ({i % width}, {i / width})");
        }
        Assert.True(drawn > 200, $"only {drawn} sprite pixels");
        if (Environment.GetEnvironmentVariable("KUNIO_WAITING_PNG") is { Length: > 0 } dir)
        {
            var picture = new byte[width * height];
            for (int i = 0; i < picture.Length; i++) picture[i] = sprites[i] != 0 ? sprites[i] : text[i] != 0 ? (byte)0x30 : (byte)0x01;
            var palette = new byte[192];
            for (int i = 0; i < 64; i++) { palette[3 * i] = (byte)(i * 4); palette[3 * i + 1] = (byte)(255 - i * 3); palette[3 * i + 2] = (byte)(i * 37); }
            palette[3 * 0x30] = palette[3 * 0x30 + 1] = palette[3 * 0x30 + 2] = 255;
            palette[3 * 0x01] = 24; palette[3 * 0x01 + 1] = 60; palette[3 * 0x01 + 2] = 92;
            StartScreenshots.SavePng(picture, width, height, palette, Path.Combine(dir, $"waiting-{width}x{height}-{language}.png"));
        }
    }
}
