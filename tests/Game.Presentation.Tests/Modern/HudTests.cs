using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E14.f: the 16:9 HUD panel. A synthetic font gives every character its own glyph, so the text can be read back from the canvas.</summary>
public sealed class HudTests
{
    private const int W = Hud.Width, Top = 184, H = Top + Hud.Height;
    private const string Chars = "0123456789:-.! TIMESCOREGPAUSWNDHYRKLVПаузаВетер";

    private static byte[] Glyph(string c) => new byte[] { 0xFF, (byte)c[0], (byte)(c[0] >> 8), 0x5A, 0, 0, 0, 0 };

    private static Hud NewHud() => new(Glyph, new HudLabels());

    private static string Read(byte[] canvas, int x, int y, int count, byte ink = Hud.Text, int width = W)
    {
        var map = Chars.Select(c => c.ToString()).Distinct().ToDictionary(c => Convert.ToHexString(Glyph(c)), c => c);
        var text = new System.Text.StringBuilder();
        for (int i = 0; i < count; i++)
        {
            var rows = new byte[8];
            for (int r = 0; r < 8; r++)
                for (int c = 0; c < 8; c++)
                    if (canvas[(y + r) * width + x + 8 * i + c] == ink) rows[r] |= (byte)(0x80 >> c);
            text.Append(rows.All(b => b == 0) ? " " : map.TryGetValue(Convert.ToHexString(rows), out string? ch) ? ch : "?");
        }
        return text.ToString().TrimEnd();
    }

    private static (byte[] Canvas, byte[] Ram) Render(Hud hud, Action<byte[]> setup, byte pause = 0)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x568] = ram[0x569] = ram[0x56A] = ram[0x56B] = 0xFF;
        setup(ram);
        var canvas = new byte[W * H];
        canvas.AsSpan(0, W * Top).Fill(0x21);
        hud.Render(ram, new ClassicStepState { Pause = pause }, canvas, W, Top);
        return (canvas, ram);
    }

    // Left panel text origin: (8, Top + 4), rows 9 pixels apart (Hud.Clock).
    private const int Lx = 8, Ly = Top + 4;

    [Fact]
    public void LeftPanelShowsHalfClockAndScores()
    {
        Hud hud = NewHud();
        (byte[] c, _) = Render(hud, r => { r[0x559] = 2; r[0x5C1] = 1; r[0x5C0] = 5; r[0x5BF] = 6; r[0x52E] = 0x12; r[0x52F] = 0x03; });
        Assert.Equal("TIME", Read(c, Lx, Ly, 5));
        Assert.Equal("3", Read(c, Lx, Ly + 9, 1, Hud.Backdrop));                 // the half (overtime 1 = 3), dark on a box
        Assert.Equal("1:56", Read(c, Lx + 16, Ly + 9, 4));
        Assert.Equal("SCORE", Read(c, Lx + 8, Ly + 18, 5));
        Assert.Equal("G 12-3", Read(c, Lx, Ly + 27, 6));
        Assert.Equal("", Read(c, Lx, Ly + 36, 6));                              // no series
        Assert.All(c.AsSpan(0, W * Top).ToArray(), b => Assert.Equal(0x21, b)); // the field area is not touched
        hud.SeriesWins = new[] { 2, 1 };
        (c, _) = Render(hud, _ => { });
        Assert.Equal("M 2-1", Read(c, Lx, Ly + 36, 6));
    }

    [Fact]
    public void SeriesFollowsTheHostAndStaysSeparateFromPenaltyGoals()
    {
        var series = new Series(7);
        series.SetWins(0, 2);
        series.SetWins(1, 1);
        var hud = NewHud();
        hud.SetSeries(new MatchConfig(), series);
        Assert.Equal("M 2-1", Read(Render(hud, _ => { }).Canvas, Lx, Ly + 36, 6));

        hud.SetSeries(new MatchConfig(mode: MatchMode.PenaltyTournament, hostTeam: 1), series);
        var (wide, ram) = Render(hud, r => { r[0x57] = MatchStarter.TournamentMode; r[0x52E] = 3; r[0x52F] = 2; });
        Assert.Equal("G 3-2", Read(wide, Lx, Ly + 27, 6));
        Assert.Equal("M 1-2", Read(wide, Lx, Ly + 36, 6));
        const int width = ModernView.ClassicWidth;
        var compact = new byte[width * Hud.CompactHeight];
        hud.Render(ram, new ClassicStepState(), compact, width, 0);
        Assert.Equal("G 3-2", Read(compact, 3, 21, 6, width: width));
        Assert.Equal("M 1-2", Read(compact, 3, 30, 6, width: width));

        hud.SetSeries(new MatchConfig(mode: MatchMode.PenaltyTraining), series);
        Assert.Null(hud.SeriesWins);
        hud.SetSeries(new MatchConfig(), new Series(7));
        Assert.Equal("M 0-0", Read(Render(hud, _ => { }).Canvas, Lx, Ly + 36, 6));
        hud.SetSeries(new MatchConfig(), null);
        Assert.Null(hud.SeriesWins);
    }

    [Fact]
    public void PauseShowsWhoPausedThenTheCountdown()
    {
        Hud hud = NewHud();
        hud.PadHumans[1] = 7;
        Assert.Equal("PAUSE 7", Read(Render(hud, _ => { }, pause: 2).Canvas, Lx, Ly, 7));
        hud.PadHumans[1] = 12;
        Assert.Equal("PAUSE12", Read(Render(hud, _ => { }, pause: 2).Canvas, Lx, Ly, 7));
        Assert.Equal("PAUSE", Read(Render(hud, _ => { }, pause: 5).Canvas, Lx, Ly, 7));          // the owner left: anybody resumes
        Assert.Equal("TIME 4", Read(Render(hud, _ => { }, pause: 5 + 64).Canvas, Lx, Ly, 7));
        Assert.Equal("TIME 1", Read(Render(hud, _ => { }, pause: 5 + 1).Canvas, Lx, Ly, 7));
    }

    [Fact]
    public void MapShowsHumansBotsAndTheBall()
    {
        Hud hud = NewHud();
        (byte[] c, _) = Render(hud, r =>
        {
            r[0x568] = 0;                                                       // pad 0 plays object 0 (human 1)
            void At(int o, int x, int y) { r[0x314 + o] = (byte)x; r[0x327 + o] = (byte)(x >> 8); r[0x34D + o] = (byte)y; r[0x360 + o] = (byte)(y >> 8); }
            for (int o = 0; o < 13; o++) At(o, 0, 0);
            At(0, 512, 193);                                                    // kickoff spot
            At(3, 160, 48);                                                     // far left corner
            At(12, 901, 348);                                                   // near right corner
        });
        int mx = Hud.MapLeft, my = Top + Hud.MapTop;
        Assert.Equal(Hud.TeamColours[1], c[(my + 3) * W + mx + 5]);
        Assert.Equal(Hud.Backdrop, c[(my + 3) * W + mx + 6]);
        Assert.Equal(Hud.Backdrop, c[(my + 1) * W + mx + 5]);
        Assert.All(new[] { 122, 123, 124 }, x => Assert.Equal(Hud.Ball, c[(my + 43) * W + mx + x]));
        Assert.Equal(Hud.Backdrop, c[(my + 43) * W + mx + 121]);
        Assert.Equal(1, Tiny(c, mx + 63, my + 21));                            // the human: only the number (3 x 5), centred on the player
        int box = 0;
        for (int y = my + 19; y < my + 28; y++) for (int x = mx + 61; x < mx + 67; x++) if (c[y * W + x] == Hud.TeamColours[0]) box++;
        Assert.Equal(0, box);                                                    // no box or square in the team's colour
    }

    [Fact]
    public void HumanNumberStaysInsideTheMap()
    {
        Hud hud = NewHud();
        (byte[] c, _) = Render(hud, r =>
        {
            r[0x568] = 0;
            r[0x314] = 0x00; r[0x327] = 0x02; r[0x34D] = 0x10; r[0x360] = 0;      // beyond the far touchline
        });
        int mx = Hud.MapLeft, my = Top + Hud.MapTop;
        Assert.Equal(1, Tiny(c, mx + 63, my + 1));                             // one pixel down for the outline
    }

    [Fact]
    public void HiddenObjectsGetNoMark()
    {
        Hud hud = NewHud();
        (byte[] c, _) = Render(hud, r =>
        {
            r[0x568] = 0;
            void At(int o, int x, int y) { r[0x314 + o] = (byte)x; r[0x327 + o] = (byte)(x >> 8); r[0x34D + o] = (byte)y; r[0x360 + o] = (byte)(y >> 8); }
            for (int o = 0; o < 13; o++) { At(o, 0x200, 0xB8); r[0x74 + o] = 0xFF; }   // all on map (64, 23), all hidden (animation $7F)
        });
        int mx = Hud.MapLeft, my = Top + Hud.MapTop;
        for (int y = my + 19; y < my + 28; y++)
            for (int x = mx + 60; x < mx + 68; x++)
                Assert.DoesNotContain(c[y * W + x], new[] { Hud.Text, Hud.Ball, Hud.TeamColours[0], Hud.TeamColours[1] });
    }

    // The 3 x 5 digit at (x, y), -1 when none matches.
    private static int Tiny(byte[] canvas, int x, int y)
    {
        var rows = new byte[Hud.TinyHeight];
        for (int r = 0; r < Hud.TinyHeight; r++)
            for (int col = 0; col < Hud.TinyWidth; col++)
                if (canvas[(y + r) * W + x + col] == Hud.Text) rows[r] |= (byte)(1 << (Hud.TinyWidth - 1 - col));
        return Array.FindIndex(Hud.TinyDigits, d => d.SequenceEqual(rows));
    }

    [Theory]
    [InlineData(0x2A, 0x1A)]
    [InlineData(0x17, 0x07)]
    [InlineData(0x30, 0x20)]
    [InlineData(0x07, 0x07)]
    [InlineData(0x0F, 0x0F)]
    [InlineData(0x1D, 0x1D)]
    public void DimIsOneBrightnessRowDarker(byte colour, byte dimmed) => Assert.Equal(dimmed, Hud.Dim(colour));

    [Fact]
    public void ClockShowsLossOnlyWhenTheMainClockExpiresWithStoppage()
    {
        Hud hud = NewHud();
        foreach (int address in new[] { 0x5C2, 0x5C3, 0x5C4, 0x5C5 })
        {
            var (c, ram) = Render(hud, r => r[address] = 1);
            Assert.Equal("LOSS", Read(c, Lx + 16, Ly + 9, 4, 0x28));
            hud.Render(ram, new ClassicStepState(), c, 256, 0);
            Assert.Equal("LOSS", Read(c, 19, 12, 4, 0x28, 256));
        }
        Assert.Equal("0:00", Read(Render(hud, _ => { }).Canvas, Lx + 16, Ly + 9, 4));
        Assert.Equal("0:01", Read(Render(hud, r => r[0x5BF] = r[0x5C3] = 1).Canvas, Lx + 16, Ly + 9, 4));
        Assert.Equal("10:00", Read(Render(hud, r => r[0x5C1] = 10).Canvas, Lx + 16, Ly + 9, 5));
        Assert.Equal("0:00", Read(Render(hud, r => { r[0x57] = 0x20; r[0x5C2] = 1; }).Canvas, Lx + 16, Ly + 9, 4));
    }

    [Fact]
    public void WindArrowsUseAllEightSectorsAndIgnoreTheLowBits()
    {
        var hud = NewHud();
        var arrows = new HashSet<string>();
        for (int i = 0; i < 8; i++)
        {
            var (c, ram) = Render(hud, r => { r[0x5FD] = 1; r[0x5FE] = (byte)(i << 5); });
            byte[] Arrow(int w, int x, int y) => Enumerable.Range(0, 8).SelectMany(r => c.AsSpan((y + r) * w + x, 8).ToArray()).ToArray();
            var wide = Arrow(W, Hud.MapLeft - 27, Ly);
            Assert.Contains((byte)0x28, wide);
            Assert.True(arrows.Add(Convert.ToHexString(wide)));
            ram[0x5FE] |= 31;
            hud.Render(ram, new ClassicStepState(), c, 256, 0);
            Assert.Equal(wide, Arrow(256, 3, 40));
        }
    }

    [Fact]
    public void BuiltInCallsFitTheCompactPanel()
    {
        foreach (var table in Strings.BuiltIn)
            foreach (var line in table.Strings.Where(s => s.Key.StartsWith("hud.")))
            {
                if (line.Value.Length <= 8) continue;
                int split = line.Value.LastIndexOf(' ', 8);
                Assert.True(split > 0 && line.Value.Length - split - 1 <= 8, line.Value);
            }
    }

    [SkippableFact]
    public void LocalPackProducesFourDistinctBustsAndKeepsTheMapClear()
    {
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Private T358 ROM not available.");
        var rom = File.ReadAllBytes(path);
        var image = T358SpriteImage.Parse(T358Sprites.PackFile(rom));
        var stadium = T358Stadium.PackFile(rom);
        var art = new StadiumArt(T358Stadium.Palette(stadium), T358Stadium.TilePixelValues(stadium), T358Stadium.HudPixelValues(stadium));
        Assert.True(image.HasCommentator);
        foreach (int width in new[] { 256, W, 640 })
        {
            var hud = new Hud(Glyph, new HudLabels(), image, Strings.Create("en").Get);
            var state = new ClassicStepState();
            var ram = new byte[ClassicMatch.StateSize];
            int height = Hud.HeightFor(width);
            var c = new byte[width * height];
            int scale = width == 256 ? 1 : 2;
            int x = width == 256 ? 215 : width - 47;
            int y = height - (width == 256 ? 4 : 3) - 22 * scale;
            byte[] Area(int x0, int y0, int w, int h) => Enumerable.Range(y0, h)
                .SelectMany(row => c.AsSpan(row * width + x0, w).ToArray()).ToArray();
            hud.Render(ram, state, c, width, 0);
            byte[] Map() => Area((width - Hud.MapWidth) / 2 - 1, 0, Hud.MapWidth + 2, height);
            var map = Map();
            var faces = new HashSet<string>();
            foreach (MatchFact[] facts in new[] { Array.Empty<MatchFact>(), new[] { new MatchFact(MatchAction.Pass, 1) },
                new[] { new MatchFact(MatchAction.Shot, 0, 3) }, new[] { new MatchFact(MatchAction.Goal, 0) } })
            {
                hud.Advance(ram, facts);
                hud.Render(ram, state, c, width, 0);
                Assert.Equal(map, Map());
                byte[] face = Area(x, y, 20 * scale, 22 * scale);
                Assert.Contains((byte)0x37, face);
                Assert.True(faces.Add(Convert.ToHexString(face)));
                var previous = c.ToArray();
                hud.Render(ram, state, c, width, 0);
                Assert.Equal(previous, c);
            }
            int left = (width - Hud.MapWidth) / 2;
            byte[] boxes = Area(0, 0, left, height).Concat(Area(left + Hud.MapWidth, 0, left, height)).ToArray();
            hud.Render(ram, state, c, width, 0, art, 16);
            Assert.NotEqual(map, Map());
            Assert.Contains((byte)0x37, Map());
            Assert.Equal(boxes, Area(0, 0, left, height).Concat(Area(left + Hud.MapWidth, 0, left, height)));
        }
    }

    [Theory]
    [InlineData(256)]
    [InlineData(W)]
    [InlineData(640)]
    public void HidingCommentaryOnlyClearsTheBroadcastPanel(int width)
    {
        var hud = new Hud(Glyph, new HudLabels());
        var ram = new byte[ClassicMatch.StateSize];
        var state = new ClassicStepState();
        int height = Hud.HeightFor(width);
        var canvas = new byte[width * height];
        hud.Advance(ram, new[] { new MatchFact(MatchAction.Goal, 0) });
        hud.Render(ram, state, canvas, width, 0);
        var visible = canvas.ToArray();
        hud.ShowCommentator = false;
        hud.Render(ram, state, canvas, width, 0);
        int right = (width - Hud.MapWidth) / 2 + Hud.MapWidth + 2;
        for (int y = 0; y < height; y++)
        {
            Assert.True(canvas.AsSpan(y * width, right).SequenceEqual(visible.AsSpan(y * width, right)));
            Assert.All(canvas.AsSpan(y * width + right, width - right).ToArray(), pixel => Assert.Equal(Hud.Backdrop, pixel));
        }
        Assert.NotEqual(visible, canvas);
        hud.ShowCommentator = true;
        hud.Render(ram, state, canvas, width, 0);
        Assert.Equal(visible, canvas);
    }

    [Fact]
    public void CommentaryPrioritisesResultsAndReturnsToIdle()
    {
        var calls = new Commentary();
        void Step(params MatchFact[] facts) => calls.Advance(0, false, facts);
        Step(new MatchFact(MatchAction.Shot, 0, 3));
        Assert.Equal("hud.super", calls.Caption);
        Assert.Equal(Commentary.Expression.Surprised, calls.Face);
        Step(new MatchFact(MatchAction.Contact, 11, 0x10));
        Assert.Equal("hud.parry", calls.Caption);
        Step(new MatchFact(MatchAction.Goal, 0), new MatchFact(MatchAction.Pass, 1));
        Assert.Equal("hud.goal", calls.Caption);
        Assert.Equal(Commentary.Expression.Delighted, calls.Face);
        var poses = new HashSet<Commentary.Expression>();
        for (int i = 0; i < 40; i++) { Step(); poses.Add(calls.Face); }
        Assert.Contains(Commentary.Expression.Speaking, poses);
        Assert.Contains(Commentary.Expression.Watching, poses);
        Assert.False(calls.Speaking);
        calls.Advance(0, true, Array.Empty<MatchFact>());
        Assert.Equal("hud.added", calls.Caption);
        calls.Advance(1, false, Array.Empty<MatchFact>());
        Assert.Equal("hud.live", calls.Caption);
    }

    [Fact]
    public void WeatherMetersFollowTheCurrentWeather()
    {
        Hud hud = NewHud();
        (byte[] c, _) = Render(hud, r => { r[0x5FD] = 9; r[0x5FE] = 0x40; r[0x5FB] = 0x50; r[0x466] = 0x82; r[0x494] = 0x03; r[0x495] = 0x1C; });
        int x = 74, meterX = Hud.MapLeft - 16;
        int Bars(int row) => Enumerable.Range(0, 4).Count(b => c[(Ly + 9 * row + 7) * W + meterX + 3 * b] == Hud.MeterOn);
        Assert.Equal(new[] { 4, 4, 3, 4, 1 }, Enumerable.Range(0, 5).Select(Bars));
        Assert.Equal("WIND", Read(c, x, Ly, 4));
        Assert.Contains((byte)0x28, c.AsSpan((Ly + 3) * W + meterX - 11, 8).ToArray());
        (c, _) = Render(hud, r => { r[0x494] = 0x03; });                        // rain set, but it does not rain now; no wind
        Assert.Equal(new[] { 0, 0, 0, 0, 0 }, Enumerable.Range(0, 5).Select(Bars));
        Assert.DoesNotContain((byte)0x28, c.AsSpan((Ly + 3) * W + meterX - 11, 8).ToArray());
    }

    [Fact]
    public void CompactHudKeepsTheMapAndFitsTwoDigitScoresAndPauseOwner()
    {
        const int width = ModernView.ClassicWidth;
        var hud = new Hud(Glyph, new HudLabels { Pause = "Пауза", Wind = "Ветер", Humidity = "HUMIDITY", Tornado = "TORNADO" });
        hud.PadHumans[1] = 12;
        hud.SeriesWins = new[] { 10, 11 };
        var (_, ram) = Render(hud, r =>
        {
            r[0x52E] = 0x12; r[0x52F] = 0x34; r[0x5FD] = 9; r[0x5FE] = 0x40; r[0x327 + 12] = 2; r[0x34D + 12] = 48;
        }, pause: 2);
        var c = new byte[width * Hud.CompactHeight];
        hud.Render(ram, new ClassicStepState { Pause = 2 }, c, width, 0);
        Assert.Equal("Пауза12", Read(c, 3, 3, 7, width: width));
        Assert.Equal("G 12-34", Read(c, 3, 21, 7, width: width));
        Assert.Equal("M 10-11", Read(c, 3, 30, 7, width: width));
        Assert.Contains((byte)0x28, c.AsSpan(43 * width + 3, 8).ToArray());
        Assert.Equal(Hud.MeterOn, c[51 * width + 11]);
        Assert.Equal(Hud.MeterOff, c[51 * width + 23]);
        Assert.Equal("LIVE", Read(c, 209, 22, 4, width: width));
        Assert.Equal(Hud.Ball, c[5 * width + 128]);                            // far touchline, expanded compact pitch
        Assert.Equal(Hud.Backdrop, c[7 * width + 128]);
        for (int y = 0; y < Hud.CompactHeight; y++)
            foreach (int x in new[] { 0, 61, 63, 192, 194, 255 }) Assert.Equal(Hud.Frame, c[y * width + x]);
    }

    /// <summary>On a real match the panel replaces the classic status bar and the map shows the field's lines. With KUNIO_SCREENSHOTS
    /// and the local pack (font and palette) it saves pictures for a look.</summary>
    [SkippableTheory]
    [InlineData(ClassicViewRule.Wide)]
    [InlineData(ClassicViewRule.Classic)]
    public void ComposesTheHudUnderTheField(ClassicViewRule rule)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var options = new ClassicMatchOptions(0, 11, 0x20, 1, 0x2525, new ClassicMatchEnvironment(0, 1, 0x50, 2, 1, 0, 0, 0));
        byte[] ram = ClassicMatch.NewMatch(rom, options).SaveState().AsSpan(0, ClassicMatch.StateSize).ToArray();
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer() };
        p.StepState.ViewRule = rule;
        p.InterruptsFromState(ram);
        string packPath = Path.Combine(LocalAssets.RepositoryRoot, "artifacts", "packs", "classic");
        if (!File.Exists(Path.Combine(packPath, "manifest.json")))                 // a worktree: the main checkout's pack
            packPath = Path.GetFullPath(Path.Combine(LocalAssets.RepositoryRoot, "..", "..", "artifacts", "packs", "classic"));
        ResolvedContent? pack = File.Exists(Path.Combine(packPath, "manifest.json")) ? ContentPack.LoadSet(packPath) : null;
        p.Stadium = MatchBannerTests.Art(pack);
        var image = pack?.SpriteImage is byte[] data ? T358SpriteImage.Parse(data) : null;
        if (image != null && pack?.SystemPalette is { } system)
            p.Sprites.Players = T358Players.WithDefaultKits(image, system);
        PixelFont font = PixelFont.Create(pack?.Fonts);
        Strings ru = Strings.Create("ru");
        var hud = new Hud(c => font.Glyph(c).ToArray(), new HudLabels
        {
            Time = ru["hud.time"], Score = ru["hud.score"], Game = ru["hud.game"], Series = ru["hud.series"], Pause = ru["hud.pause"],
            Wind = ru["hud.wind"], Humidity = ru["hud.humidity"], Rain = ru["hud.rain"], Storm = ru["hud.storm"], Tornado = ru["hud.tornado"],
        }, image, ru.Get) { SeriesWins = new[] { 1, 0 } };
        p.StepState.Facts = new List<MatchFact>();
        ModernView.Attach(p, hud);
        int width = ModernView.Width(rule), height = ModernView.Height(rule);
        int panel = ClassicPresentation.FieldLines;
        var canvas = new byte[width * height];
        string? folder = Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
        byte[]? palette = pack?.SystemPalette;
        if (folder != null && palette != null) Directory.CreateDirectory(folder);
        var random = new Random(5);
        byte[] pads = new byte[4];
        int fieldFrames = 0, shots = 0;
        bool lines = false;
        int best = -1;
        string histogram = "";
        for (int step = 0; step < 1500; step++)
        {
            p.StepState.Facts.Clear();
            if (random.Next(4) == 0) pads[0] = (byte)(random.Next(256) & 0xDF);
            p.Step(ram, rom, pads, frame =>
            {
                ModernView.Compose(p, frame, canvas, hud);
                if (!p.FieldViewRendered) return;
                fieldFrames++;
                if (rule == ClassicViewRule.Classic)
                {
                    foreach (int x in (ReadOnlySpan<int>)[2, 128, 253])
                    {
                        Assert.Equal(Hud.Frame, canvas[panel * width + x]);
                        Assert.Equal(Hud.Frame, canvas[(height - 1) * width + x]);
                    }
                    if (p.FrameRam[0x59] is 2 or 6)
                    {
                        var ground = hud.Map.Slice(hud.Map.Length - Hud.MapWidth);
                        Assert.True(ground.SequenceEqual(canvas.AsSpan((panel + 1) * width + 64, Hud.MapWidth)));
                        Assert.True(ground.SequenceEqual(canvas.AsSpan((height - 2) * width + 64, Hud.MapWidth)));
                    }
                }
                else Assert.Equal(Hud.Frame, canvas[(panel + 1) * width + 2]);
                for (int y = 0; y < ClassicPresentation.FieldLines; y++)
                    Assert.True(canvas.AsSpan(y * width, width).SequenceEqual(p.ViewPixels.AsSpan(y * width, width)));
                // Wet ground uses the same dimmed dry surface as a clear match.
                byte[] map = hud.Map.ToArray();
                lines |= map.Count(b => b == 0x37) is > 100 and < 3000 && map.Count(b => b == Hud.Dim(0x27)) > 2000 && !map.Contains((byte)0x18);
                if (map.Count(b => b == 0x37) > best) { best = map.Count(b => b == 0x37); histogram = string.Join(" ", map.GroupBy(b => b).Select(g => $"{g.Key:X2}={g.Count()}")); }
                if (folder != null && palette != null && fieldFrames % 300 == 150)
                    StartScreenshots.SavePng(canvas, width, height, palette, Path.Combine(folder, $"e14f-hud-{rule}-{shots++:D2}.png"),
                        p.Sprites.Players is { } players ? players.Colours : default);
            });
            if (ram[0x59] is 2 or 6) hud.Advance(ram, p.StepState.Facts);
        }
        Assert.True(fieldFrames > 100, $"{fieldFrames} field frames");
        Assert.True(lines, $"the map has no field lines ({hud.MapUpdates} updates): {histogram}");
    }
}
