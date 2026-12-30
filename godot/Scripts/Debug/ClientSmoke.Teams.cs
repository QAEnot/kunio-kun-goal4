using Kunio.Game.Core;
using System;
using System.IO;
using System.Linq;
using Godot;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Screens = Kunio.Client.Ui.Screens;

namespace Kunio.Client.Boot;

internal sealed partial class ClientSmoke
{
    private static void SeriesEditorSmoke()
    {
        foreach (var language in new[] { "ru", "en" })
        {
            var text = Kunio.Game.Content.Text.Strings.Create(language);
            var series = new Series(107, true);
            var screen = new Screens.TeamSelectScreen(text, new MatchConfig(0, 0, allowSameTeam: true, winTarget: 5), series,
                rows: [new(0), new(0, "mirror", "Club"), new(1)]);
            byte[] pads = new byte[4];
            void Tap(byte bits)
            {
                pads[0] = bits; screen.Update(pads);
                pads[0] = 0; screen.Update(pads);
            }
            Tap(PadBits.A); // no bans
            screen.Summary = new Kunio.Game.Content.Statistics.MinibattleSummary(0, null, null, []);
            var saved = series.ToBytes();
            Tap(PadBits.Select);
            if (!screen.EditingSeries) throw new InvalidOperationException("No series editor");
            Tap(PadBits.A); Tap(PadBits.Down); Tap(PadBits.A); Tap(PadBits.B);
            if (screen.EditingSeries || !saved.SequenceEqual(series.ToBytes()))
                throw new InvalidOperationException("Series draft leaked");
            Tap(PadBits.Select);
            Tap(PadBits.Select); // lower bound
            for (int i = 0; i < 6; i++) Tap(PadBits.A);
            Tap(PadBits.Select); Tap(PadBits.Select); // target 5, max 4, back to 2
            Tap(PadBits.Right); Tap(PadBits.A);
            Tap(PadBits.Down); Tap(PadBits.Down); Tap(PadBits.A); // mod row, side 2
            Tap(PadBits.Start);
            if (series.Wins(0) != 2 || series.Wins(1) != 1 || series.IsUsed(0, 0)
                || !series.IsUsed(1, 0) || !series.CanPick(1, 0) || series.Games != 0)
                throw new InvalidOperationException("Series edit failed");
            if (!screen.Summary.Edited(series) || screen.Summary.Last != null)
                throw new InvalidOperationException("Manual wins fabricated a match");
            Tap(PadBits.Select); Tap(PadBits.B);
            Tap(PadBits.A); Tap(PadBits.A);
            if (series.Pick(0) < 0 || series.Pick(1) < 0) throw new InvalidOperationException("CPU picks after edit");
            series.FinishGame(1);
            if (series.Wins(0) != 2 || series.Wins(1) != 2 || series.Games != 1)
                throw new InvalidOperationException("Real result lost after manual score");
            var remote = new Screens.TeamSelectScreen(text, new MatchConfig(1, 1), series);
            remote.UseNet(0, host: true);
            pads[0] = PadBits.Select; remote.Update(pads);
            if (remote.Summary != null) throw new InvalidOperationException("Local archive in room");
            if (remote.EditingSeries) throw new InvalidOperationException("Server series editable");
        }
        GD.Print("KUNIO SMOKE SERIES EDITOR ok");
    }

    /// <summary>E14.c: team select with synthetic input: autoban, both lists (player 1 chooses for a CPU side), take back, used mark, the config.</summary>
    private void TeamSelectSmoke()
    {
        SeriesEditorSmoke();
        using var _ = new Kunio.Client.Ui.Screens.MenuState();
        Kunio.Client.Ui.Screens.MainMenuView.Chosen = new Kunio.Game.Core.Flow.MatchConfig(1, 0);
        Kunio.Client.Ui.Screens.TeamSelectView.Series = new Kunio.Game.Core.Flow.Series(7);
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.TeamSelectView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.TeamSelectView>();
        view.ReadPads = false;
        _host.AddChild(view);
        try
        {
            var s = (Kunio.Client.Ui.Screens.TeamSelectScreen)view.Screen;
            var series = s.Series;
            var pads = new byte[4];
            void Tap(int pad, byte bits) { pads[pad] = bits; s.Update(pads); pads[pad] = 0; s.Update(pads); }
            bool ask = s.Autoban;
            Tap(1, PadBits.Right);                                              // only player 1 answers the autoban question
            Tap(0, PadBits.Left);
            if (s.BanCount != MatchConfig.MaxAutoban) throw new InvalidOperationException("Autoban lower boundary");
            Tap(0, PadBits.Right);
            for (int i = 0; i < 3; i++) Tap(0, PadBits.Right);
            Tap(0, PadBits.A);
            int banned = Kunio.Client.Ui.Screens.TeamSelectScreen.Order.Count(series.IsBanned);
            bool bans = !s.Autoban && banned == 3 && s.Visible().Count == 11 && s.Visible().All(t => !series.IsBanned(t));
            var unedited = series.ToBytes();
            Tap(0, PadBits.Select);
            Tap(0, PadBits.Down);
            view.Redraw();
            if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } folder)
            {
                Directory.CreateDirectory(folder);
                view.SavePng(Path.Combine(folder, "e47-editor.png"));
            }
            Tap(0, PadBits.B);
            if (!unedited.SequenceEqual(series.ToBytes())) throw new InvalidOperationException("Autoban changed by editor");
            int statsTeam = s.Under(0);                                            // E22.i: the stats tab keeps the team
            Tap(0, PadBits.Right); Tap(0, PadBits.Down); Tap(0, PadBits.A);
            if (s.Summary is not { Complete: true, Last: null, Goals.First: 0, Goals.Second: 0 })
                throw new InvalidOperationException("Unplayed Minibattle inherited a previous result");
            view.Redraw();
            if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } statsDir)
            {
                view.SavePng(Path.Combine(statsDir, "e47-stats.png"));
                var savedText = s.Text;
                s.Relabel(Kunio.Game.Content.Text.Strings.Create("en"));
                view.Redraw();
                view.SavePng(Path.Combine(statsDir, "e47-stats-en.png"));
                s.Relabel(savedText);
            }
            bool stats = s.Tab == 1 && s.Under(0) == statsTeam && series.Pick(0) < 0;
            Tap(0, PadBits.Left);
            stats &= s.Tab == 0;
            if (!stats) GD.Print($"team select stats tab: tab={s.Tab} under {statsTeam}->{s.Under(0)} pick={series.Pick(0)}");
            Tap(0, PadBits.Down); Tap(0, PadBits.Down);
            int left = s.Under(0);
            Tap(0, PadBits.A);
            bool kits = true;
            if (s.Kits != null)
            {
                // E20.i: the field player's kit (Right: next shirt, Down: next shorts), then the keeper's (Left), each live on the figure.
                byte field = s.KitOf(0).Field, keeper = s.KitOf(0).Keeper;
                bool fieldStage = s.StageOf(0) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Field;
                Tap(0, PadBits.Right); Tap(0, PadBits.Down);
                byte changed = Kunio.Game.Presentation.Modern.KitPick.Of(Kunio.Game.Presentation.Modern.KitPick.Shirt(field) + 1, Kunio.Game.Presentation.Modern.KitPick.Shorts(field) + 1);
                bool tab = s.Tab == 0;                                          // Left/Right dress the player, not the tabs
                view.Redraw();
                string? kitShots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
                if (kitShots != null) { Directory.CreateDirectory(kitShots); view.SavePng(Path.Combine(kitShots, "e20i-team-select-kit.png")); }
                Tap(0, PadBits.A);
                bool keeperStage = s.StageOf(0) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Keeper;
                Tap(0, PadBits.B); bool backToField = s.StageOf(0) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Field;
                Tap(0, PadBits.A); Tap(0, PadBits.Left); Tap(0, PadBits.A);
                byte keeperChanged = Kunio.Game.Presentation.Modern.KitPick.Of(Kunio.Game.Presentation.Modern.KitPick.Shirt(keeper) - 1, Kunio.Game.Presentation.Modern.KitPick.Shorts(keeper));
                kits = fieldStage && tab && keeperStage && backToField && s.KitOf(0).Field == changed && s.KitOf(0).Keeper == keeperChanged
                    && s.StageOf(0) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Done;
                if (!kits) GD.Print($"team select kits: field={fieldStage} tab={tab} keeper={keeperStage} back={backToField} {s.KitOf(0)} {changed:X2} {keeperChanged:X2}");
            }
            bool cpuTurn = series.Pick(0) == left && s.SideOf(0) == 1;
            Tap(0, PadBits.Down);
            bool same = !series.CanPick(1, s.Under(1)) && s.Under(1) == left;   // the same team twice is not allowed here
            Tap(0, PadBits.A);
            bool refused = series.Pick(1) < 0;
            Tap(0, PadBits.Down); Tap(0, PadBits.A);
            int right = series.Pick(1);
            bool cpuKit = s.Kits == null || s.StageOf(1) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Done && !s.Clash;   // E20.i
            Tap(0, PadBits.B);                                                  // take the CPU's pick back, then pick again
            bool back = series.Pick(1) < 0;
            Tap(0, PadBits.A);
            series.SetUsed(0, left, true);
            view.Redraw();
            bool red = view.Canvas.Pixels.Contains(Kunio.Client.Ui.UiColors.Used);
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14c-team-select.png")); }
            Kunio.Game.Core.Flow.MatchConfig? done = null;
            s.Done += c => done = c;
            Tap(0, PadBits.A);
            bool config = same && refused && done != null && done.Team(0) == left && done.Team(1) == right && done.AutobanCount == 3 && done.Autoban && left != right;

            // Two humans: team 2's captain (pad 1) has a cursor of their own; player 1 cannot move it.
            var two = new Kunio.Client.Ui.Screens.TeamSelectScreen(Kunio.Game.Content.Text.Strings.Create("ru"), new Kunio.Game.Core.Flow.MatchConfig(1, 1),
                new Kunio.Game.Core.Flow.Series(9));
            void Tap2(int pad, byte bits) { pads[pad] = bits; two.Update(pads); pads[pad] = 0; two.Update(pads); }
            Tap2(0, PadBits.A);                                                 // no bans
            int before = two.Under(1);
            Tap2(1, PadBits.Down);
            bool own = two.Under(1) != before && two.SideOf(0) == 0;
            Tap2(1, PadBits.A); Tap2(0, PadBits.A);
            bool both = two.Series.Pick(0) >= 0 && two.Series.Pick(1) >= 0;

            // E20.i: two humans in the same kit: the screen says so; another shirt ends it.
            bool clash = true;
            if (s.Kits != null)
            {
                var menu = new Screens.MainMenuScreen(s.Text).ToConfig();
                if (!menu.AllowSameTeam) throw new InvalidOperationException("Mirror picks disabled in new games");
                var mirror = new Screens.TeamSelectScreen(s.Text, Screens.MatchConfigs.With(menu, humans0: 1, humans1: 1),
                    new Series(17, menu.AllowSameTeam), s.Kits);
                void Mirror(int pad, byte bits) { pads[pad] = bits; mirror.Update(pads); pads[pad] = 0; mirror.Update(pads); }
                Mirror(0, PadBits.A);
                Mirror(1, PadBits.Up);
                for (int p = 0; p < 2; p++)
                {
                    Mirror(p, PadBits.A);
                    for (int role = 0; role < 2; role++)
                    {
                        if (p == 1)
                            for (int k = 0; k < 16 && s.Kits.ShirtClashes(mirror.KitOf(1).For(role == 1), mirror.KitOf(0)); k++)
                                Mirror(1, PadBits.Right);
                        Mirror(p, PadBits.A);
                    }
                }
                MatchConfig? mirrored = null;
                mirror.Done += result => mirrored = result;
                Mirror(0, PadBits.Start);
                if (mirrored == null || mirrored.Team(0) != mirrored.Team(1) || mirror.Clash)
                    throw new InvalidOperationException("Same team with distinct kits did not start");
                var three = new Kunio.Client.Ui.Screens.TeamSelectScreen(Kunio.Game.Content.Text.Strings.Create("ru"), new Kunio.Game.Core.Flow.MatchConfig(1, 1),
                    new Kunio.Game.Core.Flow.Series(11), s.Kits);
                void Tap3(int pad, byte bits) { pads[pad] = bits; three.Update(pads); pads[pad] = 0; three.Update(pads); }
                Tap3(0, PadBits.A); Tap3(0, PadBits.A); Tap3(1, PadBits.A);
                for (int i = 0; i < 16 && Kunio.Game.Presentation.Modern.KitPick.Shirt(three.KitOf(1).Field) != Kunio.Game.Presentation.Modern.KitPick.Shirt(three.KitOf(0).Field); i++)
                    Tap3(1, PadBits.Right);
                bool shown = three.Clash;
                // E20.g: both sides done in clashing kits: player 1's A does not start; side 1 steps back, changes its shirt, starts.
                int starts = 0;
                three.Done += _ => starts++;
                Tap3(1, PadBits.A); Tap3(1, PadBits.A); Tap3(0, PadBits.A); Tap3(0, PadBits.A);
                bool done3 = three.StageOf(0) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Done
                    && three.StageOf(1) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Done;
                Tap3(0, PadBits.A); Tap3(0, PadBits.Start);
                bool blocked = done3 && three.Clash && starts == 0;
                Tap3(1, PadBits.B); Tap3(1, PadBits.B);
                for (int i = 0; i < 16 && s.Kits.ShirtClashes(three.KitOf(1).Field, three.KitOf(0)); i++)
                    Tap3(1, PadBits.Right);
                Tap3(1, PadBits.A);
                // Force the remaining conflict to be keeper against outfield, regardless of saved kits.
                for (int i = 0; i < 16 && (three.KitOf(1).Keeper & 15) != (three.KitOf(0).Field & 15); i++)
                    Tap3(1, PadBits.Right);
                Tap3(1, PadBits.A); Tap3(0, PadBits.Start);
                blocked &= three.Clash && starts == 0;
                Tap3(1, PadBits.B);
                for (int i = 0; i < 16 && three.Clash; i++) Tap3(1, PadBits.Right);
                bool changed = !three.Clash;
                Tap3(1, PadBits.A); Tap3(0, PadBits.A);
                clash = shown && blocked && changed && starts == 1;
                if (!clash) throw new InvalidOperationException($"team select clash: shown={shown} done={done3} blocked={blocked} changed={changed} starts={starts} stages {three.StageOf(0)}/{three.StageOf(1)}");
            }
            // E20.l: the lobby's team select: pad 0 steers only the own side (here side 1), which waits for side 0; the choices are raised,
            // nothing starts here.
            var net = new Kunio.Client.Ui.Screens.TeamSelectScreen(Kunio.Game.Content.Text.Strings.Create("ru"), new Kunio.Game.Core.Flow.MatchConfig(1, 1),
                new Kunio.Game.Core.Flow.Series(13), s.Kits);
            net.UseNet(1, host: false);
            var raised = new System.Collections.Generic.List<string>();
            net.NetPicked += (sd, _) => raised.Add($"pick{sd}");
            net.NetKit += (sd, _) => raised.Add($"kit{sd}");
            net.NetReady += (sd, r) => raised.Add($"ready{sd}{r}");
            int netStarts = 0;
            net.Done += _ => netStarts++;
            void TapN(int pad, byte bits) { pads[pad] = bits; net.Update(pads); pads[pad] = 0; net.Update(pads); }
            TapN(1, PadBits.Down); TapN(0, PadBits.A);
            bool waits = net.Series.Pick(1) < 0 && raised.Count == 0;
            net.ShowSide(0, net.Visible()[0], Kunio.Game.Presentation.Modern.KitPick.Default(0), Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Done);
            TapN(0, PadBits.Down); TapN(0, PadBits.A);
            if (net.Kits != null) { TapN(0, PadBits.Right); TapN(0, PadBits.A); TapN(0, PadBits.A); }
            TapN(0, PadBits.A); TapN(0, PadBits.Start);
            bool readied = raised.Contains("ready1True") && net.StageOf(1) == Kunio.Client.Ui.Screens.TeamSelectScreen.KitStage.Done;
            TapN(0, PadBits.B);
            bool netOk = waits && net.Series.Pick(1) >= 0 && raised.Contains("pick1") && readied && raised.Contains("ready1False") && netStarts == 0
                && (net.Kits == null || raised.Contains("kit1")) && !raised.Any(r => r.EndsWith("0") || r.Contains("ready0") || r == "pick0" || r == "kit0");
            if (!netOk) GD.Print($"net team select: waits={waits} raised={string.Join(",", raised)} starts={netStarts} stage1={net.StageOf(1)}");
            if (!ask || !bans || !stats || !cpuTurn || !back || !red || !config || !own || !both || !kits || !cpuKit || !clash || !netOk)
                throw new InvalidOperationException($"team select: ask={ask} bans={bans} stats={stats} cpuTurn={cpuTurn} back={back} red={red} config={config} ({done?.Team(0)}/{left} {done?.Team(1)}/{right} {done?.AutobanCount}) own={own} both={both} kits={kits} cpuKit={cpuKit} clash={clash} net={netOk}");
            GD.Print($"KUNIO SMOKE TEAM SELECT ok{(s.Kits != null ? $": kits {s.KitOf(0)} / cpu {s.KitOf(1)}" : "")}");
        }
        finally { _host.RemoveChild(view); view.QueueFree(); }
    }

    /// <summary>E14.d: half time (fixed and own value with its editor), bot speed, humidity, back.</summary>
    /// <summary>E7.o: a mod pack with one team (template Brazil, HP $77): offered after the classic teams, hidden by the setting, picked
    /// on team select, named on the screens and played with its record.</summary>
    private static void ModTeamSmoke(string packPath)
    {
        string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kunio-smoke-mod-" + System.Guid.NewGuid().ToString("N"));
        ResolvedContent? saved = KunioSession.Content;
        try
        {
            WriteSmokeMod(dir);
            KunioSession.Content = ContentPack.LoadSet(packPath, dir);
            var settings = new ClientSettings();
            var rows = Kunio.Client.Ui.Screens.TeamSelectView.Rows(settings)!;
            bool offered = rows.Count == 15 && rows[^1].StableId == "smoke/wolves" && rows[^1].Look == 5;
            settings.HiddenTeams = new[] { "smoke/wolves", "classic/korea" };
            bool hidden = Kunio.Client.Ui.Screens.TeamSelectView.Rows(settings)!.Count == 13;

            var text = ClientText.For(new ClientSettings());
            var s = new Kunio.Client.Ui.Screens.TeamSelectScreen(text, new Kunio.Game.Core.Flow.MatchConfig(1, 0), new Kunio.Game.Core.Flow.Series(9), null, rows);
            Kunio.Game.Core.Flow.MatchConfig? done = null;
            s.Done += c => done = c;
            var pads = new byte[4];
            void Tap(byte bits) { pads[0] = bits; s.Update(pads); pads[0] = 0; s.Update(pads); }
            Tap(PadBits.A);                                                     // the autoban question: no bans
            Tap(PadBits.Up);                                                    // from Japan 1 up to the last row: the mod team
            bool under = s.UnderRow(0).StableId == "smoke/wolves";
            Tap(PadBits.A);                                                     // side 0 picks it, then player 1 picks side 1's team
            Tap(PadBits.A);
            Tap(PadBits.A);
            bool picked = done != null && s.PickedId(0) == "smoke/wolves" && s.PickedId(1) == null && done.Team(0) == 5;
            if (done == null) throw new InvalidOperationException($"mod team: offered={offered} hidden={hidden} under={under}: team select did not end");
            TeamChoice.Set(done, s.PickedId(0), s.PickedId(1));
            var records = TeamChoice.Records(done!, KunioSession.Prg!);
            var match = records != null ? Kunio.Game.Core.Flow.MatchStarter.Start(done!, KunioSession.Prg!, 0x1357, records) : null;
            bool played = match != null && Enumerable.Range(0, 6).All(i => new ClassicMatchState(match.Ram).Health(2 * i) == 0x77) && new ClassicMatchState(match.Ram).Health(1) != 0x77;
            bool named = TeamChoice.Name(text, done!, 0) == KunioSession.Content.Teams.Find("smoke/wolves")!.Name(text)
                && TeamChoice.Name(text, done!, 1) == text[$"team.{done!.Team(1)}"];
            if (!offered || !hidden || !under || !picked || !played || !named)
                throw new InvalidOperationException($"mod team: offered={offered} hidden={hidden} under={under} picked={picked} played={played} named={named}");
            GD.Print($"KUNIO SMOKE MOD TEAM ok: {TeamChoice.Name(text, done, 0)} vs {TeamChoice.Name(text, done, 1)}, gameplay hash {KunioSession.Content.GameplayHash[..12]}");
        }
        finally
        {
            TeamChoice.Clear();
            KunioSession.Content = saved;
            try { System.IO.Directory.Delete(dir, true); } catch (System.IO.IOException) { }
        }
    }

    /// <summary>E7.o: a mod pack "smoke" in <paramref name="dir"/> with one team, "wolves" (template Brazil, HP $77).</summary>
    internal static void WriteSmokeMod(string dir) => WriteSmokeMod(dir, false);

    /// <summary>E27.i: with <paramref name="ownSuper"/> the mod also holds custom super "smoke/comet" (<see cref="SmokeSuper"/>, with
    /// art: two looks of a 3 x 3 block in own colours) and the wolves' first player shoots it.</summary>
    internal static void WriteSmokeMod(string dir, bool ownSuper)
    {
        System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dir, "teams"));
        string hp = string.Join(",", Enumerable.Repeat("{\"hp\":119}", 6));
        if (ownSuper) hp = "{\"hp\":119,\"super\":{\"ref\":\"" + SmokeSuper + "\"}}" + hp.Substring(hp.IndexOf(','));
        byte[] team = System.Text.Encoding.UTF8.GetBytes(
            "{\"id\":\"wolves\",\"template\":\"classic/brazil\",\"names\":{\"ru\":\"Волки\",\"en\":\"Wolves\"},\"characters\":[" + hp + "]}");
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "teams", "wolves.team.json"), team);
        string sha = System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(team)).ToLowerInvariant();
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "manifest.json"),
            "{\"format\":1,\"id\":\"smoke\",\"name\":\"smoke\",\"version\":\"1.0.0\",\"kind\":\"mod\",\"requires\":[{\"id\":\"classic\",\"version\":\">=1.0.0 <2.0.0\"}]," +
            $"\"files\":[{{\"path\":\"teams/wolves.team.json\",\"kind\":\"team\",\"sha256\":\"{sha}\",\"size\":{team.Length}}}]}}");
        if (!ownSuper) return;
        var phase = new Kunio.Game.Core.Shots.SuperPhase { Speed = 10, Lift = 2 };
        phase.Steps.Add(new Kunio.Game.Core.Shots.SuperStep(2, 0));
        phase.Steps.Add(new Kunio.Game.Core.Shots.SuperStep(2, 1));
        var super = new Kunio.Game.Core.Shots.CustomSuper(SmokeSuper) { OwnArt = true };
        super.Phases.Add(phase);
        var layout = new Kunio.Game.Content.TeamFiles.SuperArtLayout(8, 8, 4, 7, 2);
        var pixels = new byte[layout.Width * layout.Height];
        for (int look = 0; look < 2; look++)
            for (int y = 3; y <= 5; y++)
                for (int x = 3; x <= 5; x++) pixels[y * layout.Width + look * layout.CellWidth + x] = (byte)(1 + look);
        byte[] palette = { 0, 0, 0, 0xF0, 0x40, 0x10, 0x30, 0xC0, 0xF8 };   // two colours outside the NES palette's
        byte[] png = Kunio.Game.Content.Packs.IndexedPng.Encode(layout.Width, layout.Height, pixels, palette);
        ModWriter.SaveSuper(System.IO.Path.GetDirectoryName(dir)!, "smoke", "smoke", "classic", "1.0.0", "comet", "Комета", "Comet", super, png, layout);
    }

    /// <summary>E27.i: the smoke mod's custom super.</summary>
    internal const string SmokeSuper = "smoke/comet";
}
