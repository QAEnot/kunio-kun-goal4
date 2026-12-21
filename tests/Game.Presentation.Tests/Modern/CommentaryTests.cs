using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests;

public sealed class CommentaryTests
{
    [Fact]
    public void TheClockBuildsPressureWithoutOverrulingPlay()
    {
        var calls = new Commentary();
        calls.Advance(0, false, [], seconds: 31);
        Assert.Equal("hud.live", calls.Caption);
        calls.Advance(0, false, [], seconds: 30);
        Assert.Equal("hud.thirty", calls.Caption);
        for (int i = 0; i < 50; i++) calls.Advance(0, false, [], seconds: 27);
        Assert.Equal(Commentary.Expression.Nervous, calls.Face);
        calls.Advance(0, false, [], seconds: 10);
        Assert.Equal("hud.ten", calls.Caption);
        calls.Advance(0, false, [new MatchFact(MatchAction.Shot, 3)], seconds: 9);
        Assert.Equal("hud.chance", calls.Caption);
        calls.Advance(0, false, [new MatchFact(MatchAction.Contact, 10, 0x10, true)], seconds: 9);
        Assert.Equal("hud.rescue", calls.Caption);
        calls.Advance(0, true, [new MatchFact(MatchAction.Frame, 3), new MatchFact(MatchAction.Goal, 3, 1)], seconds: 0);
        Assert.Equal("hud.level", calls.Caption);
        Assert.Equal(3, calls.Actor);
        calls.Advance(1, false, [new MatchFact(MatchAction.Shot, 3)], seconds: 9, margin: 4);
        Assert.Equal("hud.shot", calls.Caption);
    }

    [Fact]
    public void OnlyTheDecidingPairCanEndAShootout()
    {
        var hud = new Hud(_ => new byte[8], new HudLabels());
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x59] = 3;
        ram[0x5C] = 0x40;
        ram[0x5F8] = 3;
        hud.Advance(ram, []);
        Assert.Equal("hud.shootout", hud.CurrentCall);
        ram[0x57] = 0x20;
        ram[0x5F8] = 6;
        ram[0x5E2] = 14;
        ram[0x52E] = 1;
        foreach (int? kick in new int?[] { null, 1, 10, 12 })
        {
            hud.Advance(ram, [], shootoutKick: kick);
            Assert.Equal("hud.live", hud.CurrentCall);
        }
        ram[0x52F] = 1;
        hud.Advance(ram, [], shootoutKick: 11);
        Assert.Equal("hud.live", hud.CurrentCall);
        ram[0x52F] = 2;
        hud.Advance(ram, [], shootoutKick: 13);
        Assert.Equal("hud.encore", hud.CurrentCall);
    }

    [Fact]
    public void LateDramaUsesBcdScoresAndResetsBetweenHalves()
    {
        var hud = new Hud(_ => new byte[8], new HudLabels());
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x52E] = 0x10;
        ram[0x52F] = 9;
        ram[0x59] = 2;
        ram[0x5BF] = 3;
        hud.Advance(ram, [new MatchFact(MatchAction.Frame, 0)]);
        Assert.Equal("hud.so_close", hud.CurrentCall);
        ram[0x59] = 3;
        ram[0x5C] = 0x40;
        ram[0x5F8] = 6;
        hud.Advance(ram, []);
        Assert.Equal("hud.tea", hud.CurrentCall);
        ram[0x559]++;
        ram[0x5F8] = 0x82;
        hud.Advance(ram, []);
        Assert.Equal("hud.encore", hud.CurrentCall);
        ram[0x559]++;
        ram[0x52F] = 8;
        hud.Advance(ram, []);
        Assert.Equal("hud.breathe", hud.CurrentCall);
    }

    [Fact]
    public void NamesFollowTheActorAtTheTimeOfTheCall()
    {
        string? active = "Рыжий";
        var hud = new Hud(_ => new byte[8], new HudLabels()) { PlayerName = h => h == 12 ? active : null };
        var ram = new byte[ClassicMatch.StateSize];
        ram.AsSpan(0x568, 4).Fill(0xFF);
        hud.PadHumans[1] = 12;
        ram[0x569] = 3;
        hud.Advance(ram, [new MatchFact(MatchAction.Pass, 3)]);
        Assert.Equal("Рыжий", hud.ActorName);
        active = "Другой";
        hud.Advance(ram, []);
        Assert.Equal("Рыжий", hud.ActorName);
        hud.Advance(ram, [new MatchFact(MatchAction.Shot, 3)]);
        Assert.Equal("Другой", hud.ActorName);
        hud.Advance(ram, [new MatchFact(MatchAction.Goal, 3, 0)]); // own goal
        Assert.Null(hud.ActorName);
        var humans = new HumanControl();
        humans.SetObject(12, 4);
        ram[0x559]++;
        hud.Advance(ram, [new MatchFact(MatchAction.Shot, 4)], humans);
        Assert.Equal("Другой", hud.ActorName);
        ram[0x654] = 0x80; // temporary AI takeover
        hud.Advance(ram, [new MatchFact(MatchAction.Goal, 4, 0)], humans);
        Assert.Null(hud.ActorName);
        ram[0x654] = 0;
        ram[0x559]++;
        active = null;
        hud.Advance(ram, [new MatchFact(MatchAction.Shot, 4)], humans);
        Assert.Null(hud.ActorName);
    }

    [Fact]
    public void ShootoutNamesTheActualStandInKeeper()
    {
        var hud = new Hud(_ => new byte[8], new HudLabels()) { PlayerName = h => $"Player{h}" };
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x57] = 0x20;
        ram[0x59] = 1;
        var humans = new HumanControl();
        humans.SetObject(6, 0);
        humans.SetObject(7, 3);
        humans.SetCaptain(1, 7);
        hud.Advance(ram, [new MatchFact(MatchAction.ShootoutKick, 0)], humans);
        Assert.Equal("Player6", hud.ActorName);
        ram[0x59] = 2;
        hud.Advance(ram, [new MatchFact(MatchAction.Contact, 11, 0x0F)], humans);
        Assert.Equal("Player7", hud.ActorName);
    }

    [Fact]
    public void RestartIsSeparateFromTheFoulAndReleasesOnShot()
    {
        var calls = new Commentary();
        calls.Advance(0, false, [new MatchFact(MatchAction.PenaltyFoul, 2)]);
        Assert.Equal("hud.box", calls.Caption);
        Assert.Equal(Commentary.Expression.Furious, calls.Face);
        for (int step = 0; step < 100; step++) calls.Advance(0, false, [], Commentary.Restart.FreeKick);
        Assert.Equal("hud.free", calls.Caption);
        calls.Advance(0, false, [new MatchFact(MatchAction.Shot, 3)]);
        Assert.Equal("hud.shot", calls.Caption);
        calls.Advance(0, false, [], Commentary.Restart.Penalty);
        Assert.Equal("hud.spot", calls.Caption);
        calls.Advance(0, false, [new MatchFact(MatchAction.Shot, 0)]);
        Assert.Equal("hud.boom", calls.Caption);
    }

    [SkippableTheory]
    [InlineData(0, 0, "hud.hot")]
    [InlineData(1, 0, "hud.hot")] // extra time follows
    [InlineData(1, 1, "hud.encore")]
    [InlineData(3, 0, "hud.shootout")]
    public void TheFieldShowsTheWholeReactionBeforeTheScoreboard(byte half, byte lead, string expected)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(1, 1, overtime: true, penalties: true, viewRule: ClassicViewRule.Wide);
        var start = MatchStarter.Start(config, rom, 0x1357);
        var ram = start.Ram.ToArray();
        var p = new ClassicPresentation(LocalAssets.Rom.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer() };
        p.StepState.ViewRule = config.ViewRule;
        p.StepState.Rules = new MatchRules(config);
        p.StepState.Teams = start.Teams;
        p.StepState.Facts = new List<MatchFact>();
        p.InterruptsFromState(ram);
        var hud = new Hud(_ => new byte[8], new HudLabels());
        ModernView.Attach(p, hud);
        var pads = new byte[4];
        int visible = 0;
        for (int step = 0; step < 300; step++)
        {
            if (ram[0x59] == 2)
            {
                ram[0x559] = half;
                ram[0x52E] = lead;
                ram.AsSpan(0x5BE, 8).Clear();
            }
            pads[0] = pads[1] = (byte)(ram[0x59] == 1 && step % 8 == 0 ? 0x80 : 0);
            p.StepState.Facts.Clear();
            bool shown = false;
            p.Step(ram, rom, pads, _ =>
            {
                if (p.FieldViewRendered && p.FrameRam[0x59] == 3 && hud.CurrentCall == expected) shown = true;
            });
            if (shown) visible++;
            if (ram[0x59] is 7 or 9 or 11) break;
            hud.Advance(ram, p.StepState.Facts);
        }
        Assert.True(visible >= 30, $"Only {visible} field steps for {expected}, last call {hud.CurrentCall}");
    }

    [SkippableTheory]
    [InlineData(ClassicViewRule.Wide)]
    [InlineData(ClassicViewRule.Classic)]
    public void RestartPictures(ClassicViewRule view)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string path = Path.Combine(LocalAssets.RepositoryRoot, "artifacts", "packs", "classic");
        if (!Directory.Exists(path)) path = Path.GetFullPath(Path.Combine(LocalAssets.RepositoryRoot, "../../artifacts/packs/classic"));
        Skip.IfNot(File.Exists(Path.Combine(path, "manifest.json")), "Local pack needed for pictures.");
        var pack = ContentPack.LoadSet(path);
        Skip.If(pack.SpriteImage == null || pack.SystemPalette == null, "T358 art and palette needed.");
        var sprites = T358SpriteImage.Parse(pack.SpriteImage);
        var font = PixelFont.Create(pack.Fonts);
        var text = Strings.Create("ru");
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        int width = ModernView.Width(view), height = ModernView.Height(view);
        var canvas = new byte[width * height];
        for (byte variant = 0; variant <= ClassicKickoffSetup.PenaltyRestart; variant++)
        {
            bool pk = variant == 0;
            bool onlinePenalty = variant == ClassicKickoffSetup.PenaltyRestart;
            var config = new MatchConfig(1, 1, mode: pk ? MatchMode.PenaltyTournament : MatchMode.Minibattle, viewRule: view);
            var restartRom = onlinePenalty ? pack.Rom : rom;
            var start = MatchStarter.Start(config, restartRom, 0x1357);
            byte[] ram = start.Ram.ToArray();
            if (!pk)
            {
                // Start directly at 07:C539 with the restart selected by 06:9DFC, before the
                // original builds the formation, field, camera, markers and wait for the kick.
                ram[0x55B] = variant;
                ram[0x52A] = 0;
                ram[0x52B] = 1;
            }
            var p = new ClassicPresentation(LocalAssets.Rom.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer() };
            p.Stadium = MatchBannerTests.Art(pack);
            var players = T358Players.WithDefaultKits(sprites, pack.SystemPalette);
            p.Sprites.Players = players;
            p.StepState.ViewRule = view;
            p.StepState.Rules = onlinePenalty ? MatchRules.ForNetplay(config) : new MatchRules(config);
            p.StepState.Humans = start.Humans();
            p.StepState.Teams = start.Teams;
            p.StepState.Facts = new List<MatchFact>();
            p.InterruptsFromState(ram);
            Hud Create() => new Hud(c => font.Glyph(c).ToArray(), new HudLabels
            {
                Time = text["hud.time"], Score = text["hud.score"], Game = text["hud.game"], Series = text["hud.series"],
                Wind = text["hud.wind"], Humidity = text["hud.humidity"], Rain = text["hud.rain"], Storm = text["hud.storm"], Tornado = text["hud.tornado"]
            }, sprites, text.Get);
            var hud = Create();
            var series = new Series(7);
            series.SetWins(0, 2);
            series.SetWins(1, 1);
            hud.SetSeries(config, series);
            start.PadHumans.CopyTo(hud.PadHumans);
            ModernView.Attach(p, hud);
            var pads = new byte[start.Extended ? 12 : 4];
            bool shown = false;
            for (int step = 0; step < 80 && !shown; step++)
            {
                p.StepState.Facts.Clear();
                p.Step(ram, restartRom, pads, frame =>
                {
                    // A shootout goes straight to play when the fade finishes. Capture its
                    // last brightness level (07:D0CB) while the kick is still being set up.
                    if (!p.FieldViewRendered || p.FrameRam[0x59] != 1) return;
                    if (pk ? p.FrameRam[0x5B4] != 0x40 : p.FrameRam[0x5B2] < 0x80) return;
                    Assert.Equal(pk ? MatchBanner.Shootout : onlinePenalty ? MatchBanner.Penalty : MatchBanner.FreeKick, Hud.BannerFor(p.FrameRam));
                    ModernView.Compose(p, frame, canvas, hud);
                    shown = canvas.Any(pixel => pixel >= T358Players.FirstColour);
                });
                hud.Advance(ram, p.StepState.Facts, p.StepState.Humans);
            }
            Assert.True(shown, $"No lit restart for {view}, variant {variant}");
            Assert.Equal(pk || onlinePenalty ? "hud.spot" : "hud.free", hud.CurrentCall);
            Assert.Equal(pk, (ram[0x57] & 0x20) != 0);
            Assert.Contains(canvas, pixel => pixel >= T358Players.FirstColour);
            string name = pk ? "penalty" : onlinePenalty ? "online-penalty" : $"free-{variant}";
            Save(canvas, width, height, pack.SystemPalette!, $"{view}-{name}", players.Colours);
            if (variant == 3)
            {
                CheckExpressions(Create, width, pack.SystemPalette!, view);
                CheckStudio(Create, width, pack.SystemPalette!, view, rom);
            }
        }
    }

    private static void CheckStudio(Func<Hud> create, int width, byte[] palette, ClassicViewRule view, ClassicPrgRom rom)
    {
        int left = (width + Hud.MapWidth) / 2 + 2, box = width - left, height = Hud.HeightFor(width);
        var canvas = new byte[width * height];
        var state = new ClassicStepState();
        const int steps = 64;
        var strip = new byte[box * steps * height * 4];
        var sheet = new byte[box * 4 * height * 4];
        int[] samples = [1, 13, 27, 38];
        for (int scene = 0; scene < 4; scene++)
        {
            var hud = create();
            var ram = new byte[ClassicMatch.StateSize];
            ram[0x59] = 2;
            ram[0x5F8] = 6;
            ram[0x559] = (byte)(scene == 0 ? 0 : 1);
            ram[0x52E] = 1;
            if (scene < 3)
            {
                ram[0x5BF] = 1;
                hud.Advance(ram, [new MatchFact(scene == 2 ? MatchAction.Frame : MatchAction.Goal, 0)]);
                ram[0x5BF] = 0;
                ClassicMatchClock.Tick(ram, rom);
                ClassicFieldEvents.Run(ram, rom);
                Assert.Equal(3, ram[0x59]);
            }
            else ram[0x5C0] = 1;
            hud.ShowCommentator = false;
            hud.Render(ram, state, canvas, width, 0);
            byte[] baseline = canvas.ToArray();
            hud.ShowCommentator = true;
            var frames = new HashSet<int>();
            for (int t = 0; t < steps; t++)
            {
                MatchFact[] facts = (scene, t) switch
                {
                    (3, 12) => [new MatchFact(MatchAction.Shot, 3)],
                    (3, 25) => [new MatchFact(MatchAction.Contact, 10, 0x10, true)],
                    (3, 38) => [new MatchFact(MatchAction.Frame, 3)],
                    _ => []
                };
                hud.Advance(ram, facts);
                Assert.Equal(scene switch
                {
                    0 => t < 25 ? "hud.tea" : "hud.hot",
                    1 => "hud.encore",
                    2 => t < 32 ? "hud.enough" : "hud.rebound",
                    _ => t < 12 ? "hud.ten" : t < 25 ? "hud.chance" : t < 38 ? "hud.rescue" : "hud.so_close"
                }, hud.CurrentCall);
                hud.Render(ram, state, canvas, width, 0);
                var previous = canvas.ToArray();
                hud.Render(ram, state, canvas, width, 0);
                Assert.True(previous.AsSpan().SequenceEqual(canvas));
                var hash = new HashCode();
                hash.AddBytes(canvas);
                frames.Add(hash.ToHashCode());
                int sample = Array.IndexOf(samples, t);
                for (int y = 0; y < height; y++)
                {
                    Assert.True(baseline.AsSpan(y * width, left).SequenceEqual(canvas.AsSpan(y * width, left)));
                    var row = canvas.AsSpan(y * width + left, box);
                    row.CopyTo(strip.AsSpan(((scene * height + y) * steps + t) * box, box));
                    if (sample >= 0) row.CopyTo(sheet.AsSpan(((scene * height + y) * 4 + sample) * box, box));
                }
            }
            Assert.True(frames.Count >= 12, $"Only {frames.Count} poses for {scene}");
        }
        Save(sheet, box * 4, height * 4, palette, $"{view}-studio");
        Save(strip, box * steps, height * 4, palette, $"{view}-strip");
    }

    // Controlled event examples. The names here are test data, separate from the network smoke.
    private static void CheckExpressions(Func<Hud> create, int width, byte[] palette, ClassicViewRule view)
    {
        int left = (width + Hud.MapWidth) / 2 + 2, box = width - left;
        int height = Hud.HeightFor(width);
        const int columns = 5, rows = 5;
        var sheet = new byte[columns * box * rows * height];
        var captions = new HashSet<string>();
        var ram = new byte[ClassicMatch.StateSize];
        var canvas = new byte[width * height];
        var state = new ClassicStepState();
        int index = 0;
        void Cell(MatchAction? action = null, int detail = 0, int age = 0, bool repeat = false)
        {
            var hud = create();
            hud.PlayerName = h => repeat ? "Нападающий12" : "Миша";
            var actor = action == MatchAction.Contact ? 10 : 0;
            ram[0x568] = (byte)actor;
            MatchFact[] facts = action.HasValue ? [new MatchFact(action.Value, actor, detail)] : [];
            if (repeat)
            {
                hud.Advance(ram, facts);
                for (int i = 0; i < 40; i++) hud.Advance(ram, []);
            }
            hud.Advance(ram, facts);
            for (int i = 0; i < age; i++) hud.Advance(ram, []);
            hud.Render(ram, state, canvas, width, 0);
            Assert.True(captions.Add(hud.CurrentCall), hud.CurrentCall);
            int inset = width == ModernView.ClassicWidth ? 0 : 1;
            for (int r = inset; r < height - inset; r++)
            {
                Assert.Equal(Hud.Frame, canvas[r * width + left]);
                Assert.Equal(Hud.Frame, canvas[r * width + width - (width == 256 ? 1 : 3)]);
                canvas.AsSpan(r * width + left, box).CopyTo(sheet.AsSpan(((index / columns * height + r) * columns + index % columns) * box, box));
            }
            index++;
        }
        Cell();
        Cell(MatchAction.Goal);
        Cell(MatchAction.Goal, 0, 10, true);
        Cell(MatchAction.Frame);
        Cell(MatchAction.Frame, 0, 2, true);
        Cell(MatchAction.FreeKickFoul);
        Cell(MatchAction.FreeKickFoul, 0, 2, true);
        Cell(MatchAction.PenaltyFoul);
        Cell(MatchAction.Corner);
        Cell(MatchAction.GoalKick);
        Cell(MatchAction.Shot, 1, 0);
        Cell(MatchAction.Shot, 1, 10, true);
        Cell(MatchAction.Shot);
        Cell(MatchAction.Shot, 0, 2, true);
        Cell(MatchAction.ShootoutKick);
        Cell(MatchAction.Contact, 0x0F);
        Cell(MatchAction.Contact, 0x0F, 2, true);
        Cell(MatchAction.Contact, 0x10);
        Cell(MatchAction.Contact, 0x10, 2, true);
        Cell(MatchAction.Pass);
        Cell(MatchAction.Pass, 0, 1, true);
        Cell(MatchAction.ThrowIn);
        Cell(MatchAction.ThrowIn, 0, 6, true);
        ram[0x5C2] = 1;
        Cell();
        ram[0x5C2] = 0;
        ram[0x59] = ram[0x55B] = 1;
        Cell();
        Assert.Equal(columns * rows, captions.Count);
        Save(sheet, columns * box, rows * height, palette, $"{view}-expressions");
    }

    private static void Save(byte[] canvas, int width, int height, byte[] palette, string name, ReadOnlySpan<byte> extra = default)
    {
        if (Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is not { } dir) return;
        Directory.CreateDirectory(dir);
        const int zoom = 3;
        var pixels = new byte[canvas.Length * zoom * zoom];
        for (int y = 0; y < height * zoom; y++)
            for (int x = 0; x < width * zoom; x++)
                pixels[y * width * zoom + x] = canvas[(y / zoom) * width + x / zoom];
        StartScreenshots.SavePng(pixels, width * zoom, height * zoom, palette, Path.Combine(dir, name + ".png"), extra);
    }
}
