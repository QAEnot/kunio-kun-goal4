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
        for (byte variant = 0; variant < 4; variant++)
        {
            bool pk = variant == 0;
            var config = new MatchConfig(1, 1, mode: pk ? MatchMode.PenaltyTournament : MatchMode.Minibattle, viewRule: view);
            var start = MatchStarter.Start(config, rom, 0x1357);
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
            p.StepState.Rules = new MatchRules(config);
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
                p.Step(ram, rom, pads, frame =>
                {
                    // A shootout goes straight to play when the fade finishes. Capture its
                    // last brightness level (07:D0CB) while the kick is still being set up.
                    if (!p.FieldViewRendered || p.FrameRam[0x59] != 1) return;
                    if (pk ? p.FrameRam[0x5B4] != 0x40 : p.FrameRam[0x5B2] < 0x80) return;
                    Assert.Equal(pk ? MatchBanner.Shootout : MatchBanner.FreeKick, Hud.BannerFor(p.FrameRam));
                    ModernView.Compose(p, frame, canvas, hud);
                    shown = canvas.Any(pixel => pixel >= T358Players.FirstColour);
                });
                hud.Advance(ram, p.StepState.Facts, p.StepState.Humans);
            }
            Assert.True(shown, $"No lit restart for {view}, variant {variant}");
            Assert.Equal(pk ? "hud.spot" : "hud.free", hud.CurrentCall);
            Assert.Equal(pk, (ram[0x57] & 0x20) != 0);
            Assert.Contains(canvas, pixel => pixel >= T358Players.FirstColour);
            Save(canvas, width, height, pack.SystemPalette!, $"{view}-{(pk ? "penalty" : $"free-{variant}")}", players.Colours);
            if (variant == 3) CheckExpressions(Create, width, pack.SystemPalette!, view);
        }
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
