using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests;

public sealed class MatchBannerTests
{
    [Fact]
    public void OnlyTheMatchingPhaseCanReplaceTheMap()
    {
        var ram = new byte[ClassicMatch.StateSize];
        foreach (byte request in new byte[] { 0, 0x80 })
        {
            void Expect(int scene, int kind, MatchBanner expected, byte script = 0)
            {
                ram[0x59] = (byte)scene;
                ram[0x5C] = script;
                ram[0x5F8] = (byte)(request | kind);
                Assert.Equal(expected, Hud.BannerFor(ram));
            }
            Expect(1, 0, MatchBanner.KickOff);
            Expect(1, 5, MatchBanner.FreeKick);
            Expect(1, 4, MatchBanner.Penalty, 0x20);
            Expect(1, 3, MatchBanner.Shootout);
            Expect(3, 1, MatchBanner.Goal, 0x42);
            Expect(3, 1, MatchBanner.Goal);
            Expect(4, 0, MatchBanner.Goal);
            Expect(3, 2, MatchBanner.GameSet, 0x40);
            Expect(3, 3, MatchBanner.Shootout, 0x40);
            Expect(3, 4, MatchBanner.Penalty, 0x60);
            Expect(3, 5, MatchBanner.FreeKick, 0x60);
            Expect(3, 6, MatchBanner.None, 0x40); // half-time
            Expect(3, 6, MatchBanner.None, 0x48); // missed shootout kick
            for (int kind = 0; kind <= 6; kind++)
                foreach (int scene in new[] { 0, 2, 5, 6, 7, 8, 9 })
                    Expect(scene, kind, MatchBanner.None);
        }
    }

    internal static StadiumArt? Art(ResolvedContent? pack) => pack?.StadiumImage is { } file
        ? new StadiumArt(T358Stadium.Palette(file), T358Stadium.TilePixelValues(file), T358Stadium.HudPixelValues(file), pack.Rom)
        : null;

    [SkippableFact]
    public void FieldEventsDistinguishTheBreakFinalWhistleShootoutAndFoul()
    {
        var pack = Pack();
        MatchBanner Event(byte script, byte half = 0, byte lead = 0, bool shootout = false)
        {
            var ram = MatchStarter.Start(new MatchConfig(), pack.Rom, 0x1357).Ram.ToArray();
            ram[0x59] = 2;
            ram[0x5F8] = 6;
            ram[0x5C] = script;
            ram[0x559] = half;
            ram[0x52E] = lead;
            if (shootout) ram[0x57] |= 0x20;
            ClassicFieldEvents.Run(ram, pack.Rom);
            return Hud.BannerFor(ram);
        }
        Assert.Equal(MatchBanner.None, Event(0x40));
        Assert.Equal(MatchBanner.GameSet, Event(0x40, half: 1, lead: 1));
        Assert.Equal(MatchBanner.Shootout, Event(0x40, half: 1));
        Assert.Equal(MatchBanner.Penalty, Event(0x60));
        Assert.Equal(MatchBanner.None, Event(0x48, shootout: true));
    }

    private static ResolvedContent Pack()
    {
        var root = LocalAssets.RepositoryRoot;
        var path = Path.Combine(root, "artifacts/packs/classic");
        if (!Directory.Exists(path)) path = Path.Combine(root, "../../artifacts/packs/classic");
        Skip.IfNot(File.Exists(Path.Combine(path, "manifest.json")), "Local pack needed for pictures.");
        var pack = ContentPack.LoadSet(path);
        Skip.If(pack.SpriteImage == null || pack.StadiumImage == null || pack.SystemPalette == null, "T358 art and palette needed.");
        return pack;
    }

    private static Hud Panel(ResolvedContent pack)
    {
        var font = PixelFont.Create(pack.Fonts);
        var text = Strings.Create("ru");
        return new Hud(c => font.Glyph(c).ToArray(), new HudLabels
        {
            Time = text["hud.time"], Score = text["hud.score"], Game = text["hud.game"], Series = text["hud.series"],
            Wind = text["hud.wind"], Humidity = text["hud.humidity"], Rain = text["hud.rain"], Storm = text["hud.storm"], Tornado = text["hud.tornado"]
        }, T358SpriteImage.Parse(pack.SpriteImage!), text.Get);
    }

    private static void Save(string name, byte[] pixels, int width, int height, byte[] palette)
    {
        if (Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is not { } dir) return;
        Directory.CreateDirectory(dir);
        StartScreenshots.SavePng(pixels, width, height, palette, Path.Combine(dir, name + ".png"));
    }

    [SkippableTheory]
    [InlineData(ClassicViewRule.Classic, MatchMode.Minibattle)]
    [InlineData(ClassicViewRule.Wide, MatchMode.Minibattle)]
    [InlineData(ClassicViewRule.Fill, MatchMode.Minibattle)]
    [InlineData(ClassicViewRule.Wide, MatchMode.PenaltyTournament)]
    public void BothTeamsScoreAndEveryCelebrationFrameHasLetters(ClassicViewRule view, MatchMode mode)
    {
        var pack = Pack();
        var config = new MatchConfig(1, 1, mode, viewRule: view, surface: FieldSurface.Grass);
        var start = MatchStarter.Start(config, pack.Rom, 0x1357);
        var ram = start.Ram.ToArray();
        var players = T358Players.WithDefaultKits(T358SpriteImage.Parse(pack.SpriteImage!), pack.SystemPalette!);
        var p = new ClassicPresentation(pack.PresentationChr!)
        {
            Field = new FieldLayer(), Sprites = new SpriteLayer { Players = players }, Stadium = Art(pack)
        };
        p.StepState.ViewRule = view;
        p.StepState.Rules = new MatchRules(config);
        p.StepState.Teams = start.Teams;
        p.InterruptsFromState(ram);
        var hud = Panel(pack);
        ModernView.Attach(p, hud);
        bool fill = view == ClassicViewRule.Fill;
        int w = fill ? 640 : ModernView.Width(view), h = fill ? 306 : ModernView.Height(view);
        int left = (w - Hud.MapWidth) / 2, top = h - Hud.HeightFor(w);
        var canvas = new byte[w * h];
        var pads = new byte[4];
        int goals = 0, celebrations = 0, returns = 0;
        bool sawMap = false;
        bool waiting = false, announced = false;
        for (int step = 0; step < 1400 && returns < 2; step++)
        {
            // Exercise 06:BA31 and the normal 07:C89C path without relying on a particular AI shot.
            if (!waiting && goals < 2 && ram[0x59] == 2 && (ram[0x492] & 0x40) == 0)
            {
                ram[0x327 + 12] = (byte)(mode == MatchMode.Minibattle && goals == 1 ? 0 : 3);
                ClassicBallBounds.Goal(ram, 12, pack.Rom);
                Assert.Equal(1, ram[0x52E + goals]);
                waiting = true;
                announced = false;
                hud.Advance(ram, [new MatchFact(MatchAction.Goal, goals, goals)]);
                goals++;
            }
            const byte a = 0x80, skip = 0x10;
            pads[0] = pads[1] = (byte)(ram[0x59] == 1 && step % 8 == 0 ? a :
                ram[0x59] == 5 || ram[0x59] == 3 && goals == 2 ? skip : 0);
            p.Step(ram, pack.Rom, pads, frame =>
            {
                if (!p.FieldViewRendered) return;
                int scene = p.FrameRam[0x59];
                if (scene == 1)
                {
                    Assert.Equal(mode == MatchMode.Minibattle ? MatchBanner.KickOff : MatchBanner.Shootout, Hud.BannerFor(p.FrameRam));
                    if (announced) { returns++; waiting = announced = false; }
                }
                if (scene == 2 && !sawMap)
                {
                    Assert.Equal(MatchBanner.None, Hud.BannerFor(p.FrameRam));
                    sawMap = true;
                }
                if (scene is not (3 or 4)) return;
                if (fill) ModernView.Compose(p, frame, canvas, w, h, hud);
                else ModernView.Compose(p, frame, canvas, hud);
                int lit = 0;
                for (int y = top + 2; y < h - 2; y++)
                    foreach (byte colour in canvas.AsSpan(y * w + left, Hud.MapWidth))
                    {
                        if (colour is 0x37 or 0x27 or 0x30) lit++;
                        else Assert.Equal(Hud.Backdrop, colour);
                    }
                Assert.True(lit > 500, $"Goal {goals}, frame {p.GoalBandFrame}, lit {lit}");
                if (!announced)
                {
                    announced = true;
                    celebrations++;
                }
            });
        }
        Assert.True(sawMap);
        Assert.True(returns == 2 && celebrations == 2, $"Goals {goals}, celebrations {celebrations}, returns {returns}, scene {ram[0x59]}");
    }

    [SkippableTheory]
    [InlineData(256)]
    [InlineData(416)]
    [InlineData(640)]
    public void AllSixMessagesFitAndLeaveBothSidesUntouched(int width)
    {
        var pack = Pack();
        var art = Art(pack)!;
        var ram = new byte[ClassicMatch.StateSize];
        var state = new ClassicStepState();
        int height = Hud.HeightFor(width), left = (width - Hud.MapWidth) / 2;
        var sheet = new byte[width * height * 6];
        foreach (bool fallback in new[] { false, true })
        {
            var seen = new HashSet<string>();
            for (int kind = 0; kind < 6; kind++)
            {
                var hud = Panel(pack);
                ram[0x59] = (byte)(kind is 0 or 3 or 5 ? 1 : 3);
                ram[0x5F8] = (byte)(kind | 0x80);
                ram[0x5C] = (byte)(kind == 1 ? 0x42 : kind == 4 ? 0x60 : 0);
                ram[0x57] = (byte)(kind == 3 ? 0x20 : 0);
                ram[0x55B] = (byte)(kind == 5 ? 1 : 0);
                ram[0x52E] = (byte)(kind is 1 or 2 ? 1 : 0);
                ram[0x5C1] = (byte)(kind is 2 or 3 ? 0 : 1);
                if (kind == 1) hud.Advance(ram, [new MatchFact(MatchAction.Goal, 0)]);
                else if (kind == 4) hud.Advance(ram, [new MatchFact(MatchAction.FreeKickFoul, 0)]);
                else hud.Advance(ram, []);
                var playing = ram.ToArray();
                playing[0x59] = 2;
                var normal = new byte[width * height];
                hud.Render(playing, state, normal, width, 0);
                var panel = sheet.AsSpan(kind * normal.Length, normal.Length);
                hud.Render(ram, state, panel, width, 0, fallback ? null : art, kind == 1 && !fallback ? 1 : 0);
                if (kind != 1 && !fallback) Assert.False(art.Message((MatchBanner)kind).IsEmpty);
                var centre = new byte[Hud.MapWidth * height];
                for (int y = 0; y < height; y++)
                {
                    int row = y * width;
                    Assert.True(normal.AsSpan(row, left).SequenceEqual(panel.Slice(row, left)));
                    Assert.True(normal.AsSpan(row + width - left, left).SequenceEqual(panel.Slice(row + width - left, left)));
                    panel.Slice(row + left, Hud.MapWidth).CopyTo(centre.AsSpan(y * Hud.MapWidth));
                }
                Assert.True(centre.Count(c => c == 0x37 || c == 0x27) > 100);
                Assert.True(seen.Add(Convert.ToHexString(centre)));
                hud.Render(playing, state, panel, width, 0, art);
                Assert.True(normal.AsSpan().SequenceEqual(panel));
                hud.Render(ram, state, panel, width, 0, fallback ? null : art);
            }
            Save($"banners-{width}" + (fallback ? "-fallback" : ""), sheet, width, height * 6, pack.SystemPalette!);
        }
    }
}
