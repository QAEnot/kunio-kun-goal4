using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E14.f: the 16:9 HUD panel. A synthetic font gives every character its own glyph, so the text can be read back from the canvas.</summary>
public sealed class HudTests
{
    private const int W = Hud.Width, Top = 184, H = Top + Hud.Height;
    private const string Chars = "0123456789:-. TIMESCOREGPAUSWNDHYRKПаузаВетер";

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

    // Left panel text origin: (10, Top + 4), rows 9 pixels apart (Hud.Clock).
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
    public void PauseShowsWhoPausedThenTheCountdown()
    {
        Hud hud = NewHud();
        hud.PadHumans[1] = 7;
        Assert.Equal("PAUSE 7", Read(Render(hud, _ => { }, pause: 2).Canvas, Lx, Ly, 8));
        Assert.Equal("PAUSE", Read(Render(hud, _ => { }, pause: 5).Canvas, Lx, Ly, 8));          // the owner left: anybody resumes
        Assert.Equal("TIME 4", Read(Render(hud, _ => { }, pause: 5 + 64).Canvas, Lx, Ly, 8));
        Assert.Equal("TIME 1", Read(Render(hud, _ => { }, pause: 5 + 1).Canvas, Lx, Ly, 8));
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
            At(0, 0x200, 0xB8);                                                 // map (64, 23)
            At(3, 0x100, 0x40);                                                 // map (32, 8)
            At(12, 0x300, 0x100);                                               // map (96, 32)
        });
        int mx = Hud.MapLeft, my = Top + Hud.MapTop;
        Assert.Equal(Hud.TeamColours[1], c[(my + 8) * W + mx + 32]);            // a bot of the right team
        Assert.Equal(Hud.Backdrop, c[(my + 8) * W + mx + 33]);                 // 2 x 2 (31-32, 7-8) in a dark rim (30-33, 6-9)
        Assert.Equal(Hud.Backdrop, c[(my + 6) * W + mx + 31]);
        Assert.All(new[] { 95, 96, 97 }, x => Assert.Equal(Hud.Ball, c[(my + 31) * W + mx + x]));   // the ball 3 x 3
        Assert.Equal(Hud.Backdrop, c[(my + 32) * W + mx + 94]);                // in a dark rim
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
            r[0x314] = 0x00; r[0x327] = 0x02; r[0x34D] = 0x10; r[0x360] = 0;      // map (64, 2)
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
    public void WeatherMetersFollowTheCurrentWeather()
    {
        Hud hud = NewHud();
        (byte[] c, _) = Render(hud, r => { r[0x5FD] = 9; r[0x5FE] = 0x40; r[0x5FB] = 0x50; r[0x466] = 0x82; r[0x494] = 0x03; r[0x495] = 0x1C; });
        int x = Hud.Width - 2 - Hud.PanelWidth + 6, meterX = x + Hud.PanelWidth - 12 - 11;
        int Bars(int row) => Enumerable.Range(0, 4).Count(b => c[(Ly + 9 * row + 7) * W + meterX + 3 * b] == Hud.MeterOn);
        Assert.Equal(new[] { 4, 4, 3, 4, 1 }, Enumerable.Range(0, 5).Select(Bars));
        Assert.Equal("WIND", Read(c, x, Ly, 4));
        Assert.Contains(Hud.Text, c.AsSpan((Ly + 3) * W + meterX - 11, 8).ToArray());   // the wind's arrow
        (c, _) = Render(hud, r => { r[0x494] = 0x03; });                        // rain set, but it does not rain now; no wind
        Assert.Equal(new[] { 0, 0, 0, 0, 0 }, Enumerable.Range(0, 5).Select(Bars));
        Assert.DoesNotContain(Hud.Text, c.AsSpan((Ly + 3) * W + meterX - 11, 8).ToArray());
    }

    [Fact]
    public void CompactHudKeepsTheMapAndFitsTwoDigitScoresAndPauseOwner()
    {
        const int width = ModernView.ClassicWidth;
        var hud = new Hud(Glyph, new HudLabels { Pause = "Пауза", Wind = "Ветер", Humidity = "HUMIDITY", Tornado = "TORNADO" });
        hud.PadHumans[1] = 12;
        hud.SeriesWins = new[] { 10, 11 };
        (byte[] wide, byte[] ram) = Render(hud, r =>
        {
            r[0x52E] = 0x12; r[0x52F] = 0x34; r[0x5FD] = 9; r[0x5FE] = 0x40; r[0x327 + 12] = 2;
        }, pause: 2);
        var c = new byte[width * Hud.Height];
        hud.Render(ram, new ClassicStepState { Pause = 2 }, c, width, 0);
        Assert.Equal("Пауза12", Read(c, 3, 4, 7, width: width));
        Assert.Equal("G 12-34", Read(c, 3, 31, 7, width: width));
        Assert.Equal("M 10-11", Read(c, 3, 40, 7, width: width));
        Assert.Equal("Ветер", Read(c, 195, 4, 5, width: width));
        Assert.Equal("HUMID.", Read(c, 195, 13, 6, width: width));
        Assert.Equal("TORNA.", Read(c, 195, 40, 6, width: width));
        Assert.Contains(Hud.Text, c.AsSpan(7 * width + 235, 8).ToArray());
        Assert.Equal(Hud.MeterOn, c[11 * width + 253]);
        Assert.Equal(Hud.Backdrop, c[11 * width + 254]);
        for (int y = 1; y < Hud.Height - 1; y++)
        {
            Assert.True(wide.AsSpan((Top + y) * W + Hud.MapLeft - 1, Hud.MapWidth + 2)
                .SequenceEqual(c.AsSpan(y * width + 63, Hud.MapWidth + 2)));
            foreach (int x in new[] { 0, 61, 194, 255 }) Assert.Equal(Hud.Frame, c[y * width + x]);
        }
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
        PixelFont font = PixelFont.Create(pack?.Fonts);
        Strings ru = Strings.Create("ru");
        var hud = new Hud(c => font.Glyph(c).ToArray(), new HudLabels
        {
            Time = ru["hud.time"], Score = ru["hud.score"], Game = ru["hud.game"], Series = ru["hud.series"], Pause = ru["hud.pause"],
            Wind = ru["hud.wind"], Humidity = ru["hud.humidity"], Rain = ru["hud.rain"], Storm = ru["hud.storm"], Tornado = ru["hud.tornado"],
        }) { SeriesWins = new[] { 1, 0 } };
        ModernView.Attach(p, hud);
        int width = ModernView.Width(rule), height = ModernView.Height(rule);
        int panel = ClassicPresentation.FieldLines + (height - ModernView.WideHeight) / 2;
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
            if (random.Next(4) == 0) pads[0] = (byte)(random.Next(256) & 0xDF);
            p.Step(ram, rom, pads, frame =>
            {
                ModernView.Compose(p, frame, canvas, hud);
                if (!p.FieldViewRendered) return;
                fieldFrames++;
                Assert.Equal(Hud.Frame, canvas[(panel + 1) * width + 2]);
                if (rule == ClassicViewRule.Classic)
                    Assert.False(canvas.AsSpan((panel + Hud.Height) * width).ContainsAnyExcept(Hud.Backdrop));
                for (int y = 0; y < ClassicPresentation.FieldLines; y++)
                    Assert.True(canvas.AsSpan(y * width, width).SequenceEqual(p.ViewPixels.AsSpan(y * width, width)));
                // Lit field (palette $37 $0F $17 on ground): the lines are the light colour.
                // The rest of the field one row darker (ground $18 -> $08).
                byte[] map = hud.Map.ToArray();
                lines |= map.Count(b => b == 0x37) is > 100 and < 3000 && map.Count(b => b == 0x08) > 2000 && !map.Contains((byte)0x18);
                if (map.Count(b => b == 0x37) > best) { best = map.Count(b => b == 0x37); histogram = string.Join(" ", map.GroupBy(b => b).Select(g => $"{g.Key:X2}={g.Count()}")); }
                if (folder != null && palette != null && fieldFrames % 300 == 150)
                    StartScreenshots.SavePng(canvas, width, height, palette, Path.Combine(folder, $"e14f-hud-{rule}-{shots++:D2}.png"));
            });
        }
        Assert.True(fieldFrames > 100, $"{fieldFrames} field frames");
        Assert.True(lines, $"the map has no field lines ({hud.MapUpdates} updates): {histogram}");
    }
}
