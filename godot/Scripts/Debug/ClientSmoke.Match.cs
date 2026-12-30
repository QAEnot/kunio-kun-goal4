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
    private void MatchSettingsSmoke()
    {
        using var _ = new Kunio.Client.Ui.Screens.MenuState();
        Kunio.Client.Ui.Screens.TeamSelectView.NextMatch = new Kunio.Game.Core.Flow.MatchConfig(1, 1);
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.MatchSettingsView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.MatchSettingsView>();
        view.ReadPads = false;
        _host.AddChild(view);
        try
        {
            var s = (Kunio.Client.Ui.Screens.MatchSettingsScreen)view.Screen;
            var pads = new byte[4];
            void Tap(byte bits) { pads[0] = bits; s.Update(pads); pads[0] = 0; s.Update(pads); }
            void Taps(byte bits, int n) { for (int i = 0; i < n; i++) Tap(bits); }
            bool start = s.Minutes == 2 && s.BotSpeed == 0 && s.Humidity == 0;
            Tap(PadBits.Left);                                                  // E22.k: 1 min, left of the default 2
            bool one = s.Minutes == 1;
            Tap(PadBits.Left);                                                  // wrap to the own value (5 min)
            bool Fits() { var (l, r) = s.HalfRow.Bounds(); return l >= 0 && r <= Kunio.Client.Ui.UiCanvas.DefaultWidth; }
            Tap(PadBits.A);                                                     // edit: 5 -> 10 -> 1 -> 10 -> 9
            bool fits = Fits();
            for (int i = 0; i < 6; i++) { Tap(PadBits.Right); fits &= Fits(); }  // E22.q: the row and its cursor stay on the screen
            Tap(PadBits.Left);
            bool editing = s.HalfRow.Editing && s.Minutes == 10;
            Tap(PadBits.Left);
            view.Redraw();
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14d-match-settings.png")); }
            Tap(PadBits.A);                                                     // ends the editor and moves on to bot speed
            bool own = !s.HalfRow.Editing && s.Minutes == 9 && s.Focused == s.BotRow;
            Tap(PadBits.Left);
            if (s.ToConfig().BotSpeed != BotSpeed.Prime || s.BotRow == null ||
                s.BotRow.X < (s.BotRow.MarkerAbove ? 0 : 8) ||
                s.BotRow.X + s.BotRow.Width > Kunio.Client.Ui.UiCanvas.DefaultWidth)
                throw new InvalidOperationException("Prime bot setting or row bounds.");
            view.Redraw();
            if (shots != null) view.SavePng(Path.Combine(shots, "e46k-prime.png"));
            Tap(PadBits.Left);
            if (s.ToConfig().BotSpeed != BotSpeed.R5 || s.BotRow.Values[s.BotRow.Selected] != "R5")
                throw new InvalidOperationException("R5 bot setting or localization.");
            view.Redraw();
            if (shots != null) view.SavePng(Path.Combine(shots, "e28g-r5.png"));
            Taps(PadBits.Right, 3);                                             // R5 -> Prime -> Normal -> Medium
            Tap(PadBits.Down); Taps(PadBits.Right, 2);
            Tap(PadBits.Start);
            var c = Kunio.Client.Ui.Screens.MatchSettingsView.NextMatch;
            bool config = c != null && c.HalfSeconds == 540 && c.BotSpeed == Kunio.Game.Core.Flow.BotSpeed.Medium && c.Humidity == 40 && c.Humans(1) == 1;
            bool back = false;
            s.GoBack += () => back = true;
            Tap(PadBits.B);                                                     // humidity -> bot speed -> half time, then team select
            bool rowBack = !back && s.Focused == s.BotRow;
            Tap(PadBits.B); Tap(PadBits.B);
            back &= rowBack;
            if (!start || !one || !fits || !editing || !own || !config || !back)
                throw new InvalidOperationException($"match settings: start={start} one={one} fits={fits} editing={editing} own={own} config={config} back={back}");
            BotLevelSmoke();
            DuelSettingsSmoke(s.Text);
            GD.Print("KUNIO SMOKE MATCH SETTINGS ok");
        }
        finally { _host.RemoveChild(view); view.QueueFree(); }
    }

    private static void BotLevelSmoke()
    {
        BotSpeed[] levels = [BotSpeed.Normal, BotSpeed.Medium, BotSpeed.Hard, BotSpeed.R5, BotSpeed.Prime];
        byte[] codes = [1, 2, 3, 5, 4];
        var ru = Kunio.Game.Content.Text.Strings.Create("ru");
        string[] labels = ["Обычные", "Средние", "Сложные", "R5", "Прайм"];
        if (Screens.BotLevelMenu.OverrideCode(0) != 0 || Screens.BotLevelMenu.OverrideIndex(0) != 0)
            throw new InvalidOperationException("A position lost its shared bot setting.");
        for (int i = 0; i < levels.Length; i++)
        {
            var config = new MatchConfig(1, 1, botSpeed: levels[i]);
            var local = new Screens.MatchSettingsScreen(ru, config);
            var room = new Screens.RoomSettingsScreen(ru, config);
            if (local.BotRow is not { } row || row.Selected != i || !row.Values.SequenceEqual(labels) ||
                !row.MarkerAbove || row.X < 0 || row.X + row.Width > Kunio.Client.Ui.UiCanvas.DefaultWidth ||
                local.ToConfig().BotSpeed != levels[i] || room.ToConfig().BotSpeed != levels[i] ||
                Screens.BotLevelMenu.OverrideIndex(codes[i]) != i + 1 || Screens.BotLevelMenu.OverrideCode(i + 1) != codes[i])
                throw new InvalidOperationException($"Bot menu mapping failed for {levels[i]}.");
        }
    }

    private static void DuelSettingsSmoke(Kunio.Game.Content.Text.Strings text)
    {
        var duel = new Screens.MatchSettingsScreen(text, new MatchConfig(0, 0, hostTeam: 1, team0: 12, team1: 13));
        void Tap(byte button) { duel.Update([button, 0, 0, 0]); duel.Update([0, 0, 0, 0]); }
        Tap(PadBits.A);
        Tap(PadBits.Left);
        Tap(PadBits.Down);
        Tap(PadBits.Left);
        Tap(PadBits.Left);
        duel.Relabel(Kunio.Game.Content.Text.Strings.Create("en", KunioSession.Content?.Text));
        if (duel.Focused != duel.Team2Bots || duel.Team1Bots?.Selected != 4 ||
            duel.Team2Bots?.Selected != 3)
            throw new InvalidOperationException("CPU team rows after language change.");
        Tap(PadBits.Down);
        Tap(PadBits.B);
        Tap(PadBits.B);
        if (duel.Focused != duel.Team1Bots) throw new InvalidOperationException("CPU team rows on Back.");
        var weather = new Screens.WeatherScreen(text, duel.ToConfig()).ToConfig();
        if (weather is not { BotSpeed: BotSpeed.Prime, BotSpeed1: BotSpeed.R5, HostTeam: 1 })
            throw new InvalidOperationException("Weather changed the CPU matchup.");
        foreach (var other in new[] { Screens.MatchConfigs.With(weather, humans0: 1), Screens.MatchConfigs.With(weather, humans1: 1),
                     Screens.MatchConfigs.With(weather, mode: MatchMode.PenaltyTraining), Screens.MatchConfigs.With(weather, mode: MatchMode.PenaltyTournament) })
        {
            var shared = new Screens.MatchSettingsScreen(text, other);
            if (shared.BotRow == null || shared.Team1Bots != null || shared.Team2Bots != null || other.BotSpeed != other.BotSpeed1)
                throw new InvalidOperationException("Unexpected separate bot levels outside CPU duels.");
        }
    }

    /// <summary>E14.e: the weather rows, a refused start, and a match of the new menus started through MatchStarter that reaches play.</summary>
    private void WeatherSmoke()
    {
        using var _ = new Kunio.Client.Ui.Screens.MenuState();
        Kunio.Client.Ui.Screens.MatchSettingsView.NextMatch = new MatchConfig(4, 1); // More humans than local pads.
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.WeatherView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.WeatherView>();
        view.ReadPads = false;
        _host.AddChild(view);
        try
        {
            var s = (Kunio.Client.Ui.Screens.WeatherScreen)view.Screen;
            var pads = new byte[4];
            void Tap(byte bits) { pads[0] = bits; s.Update(pads); pads[0] = 0; s.Update(pads); }
            void Taps(byte bits, int n) { for (int i = 0; i < n; i++) Tap(bits); }
            bool start = s.Rain == 0 && s.Wind == 0 && s.Surface == 1 && s.Lightning == 0 && s.Tornado == 0;
            Taps(PadBits.Right, 4);                                             // rain: downpour
            Tap(PadBits.Down); Taps(PadBits.Right, 2);                           // wind: medium
            Tap(PadBits.Down); Tap(PadBits.Left);                               // grass
            Tap(PadBits.Down); Taps(PadBits.Right, 3);                          // lightning: often
            Tap(PadBits.Down); Tap(PadBits.Right);                              // tornado: rare
            var c = s.ToConfig();
            bool rows = c.Rain == 4 && c.Wind == 2 && c.Surface == Kunio.Game.Core.Flow.FieldSurface.Grass && c.Lightning == 3 && c.Tornado == 1;
            Tap(PadBits.A);                                                     // A on the last row starts; five local humans are unsupported
            bool refused = s.Message != null;
            view.Redraw();
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14e-weather.png")); }

            // A supported config (E28.a: with the Hard bots): MatchStarter's first step with the rules reaches play in the frame source (HUD, pause flow included).
            var config = Kunio.Client.Ui.Screens.MatchConfigs.With(c, humans0: 1, humans1: 1, botSpeed: Kunio.Game.Core.Flow.BotSpeed.Hard);
            var first = Kunio.Client.Ui.Screens.WeatherView.TryStart(config, out string? error);
            bool play = false;
            string reached = "";
            if (first != null)
            {
                using var match = new Kunio.Client.Video.PpuFrameSource(KunioSession.Prg!, KunioSession.Chr!, first.Ram,
                    Kunio.Game.Core.ClassicViewRule.Wide) { Rules = MatchRules.ForPlay(config), Humans = first.Humans(), Teams = first.Teams };
                var bots = new Kunio.Game.Net.Simulation.BotPads(config, first.Teams, first.Ram);
                if (KunioSession.Palette is { } system)
                {
                    match.UseClassicArt(KunioSession.SpriteImage, system, KunioSession.Stadium);
                    match.Hud = ClientText.Hud(new SettingsStore().Load());
                    first.PadHumans.Slice(0, 4).CopyTo(match.Hud.PadHumans);
                }
                var press = new byte[HumanControl.Humans];
                for (int i = 0; i < 1500 && !play; i++)
                {
                    press[0] = press[1] = (byte)(i % 40 == 0 ? PadBits.A : 0);
                    bots.Play(match.Rules!, match.Ram, match.Humans!, press, match.Paused);
                    match.Step(press);
                    match.DropQueued();
                    var sample = match.ReadState();
                    play = sample.OnField;
                    reached = $"{sample.Screen:X2}/{sample.Subscreen:X2}";
                }
                for (int i = 0; i < 200 && play; i++)
                {
                    match.DropQueued();
                    press[0] = press[1] = 0;
                    bots.Play(match.Rules!, match.Ram, match.Humans!, press, match.Paused);
                    match.Step(press);
                }
                var ground = match.ReadState();
                reached += $" ground {ground.Surface:X2}/{ground.GroundBank:X2}";
                GD.Print($"KUNIO SMOKE WEATHER match {reached}, config surface {config.Surface}");
                if (shots != null && KunioSession.Palette is { } pal)
                {
                    var indices = new byte[match.Width * match.Height];
                    var colours = new byte[Video.PpuFrameSource.ExtraColours];
                    while (match.TryTake(indices, null, colours)) { }               // the newest frame
                    var rgb = new byte[indices.Length * 3];
                    new Video.NesPalette(pal).ToRgb(indices, rgb, colours);
                    using var picture = Image.CreateFromData(match.Width, match.Height, false, Image.Format.Rgb8, rgb);
                    picture.SavePng(Path.Combine(shots, "e14e-weather-match.png"));
                }
            }
            // E14.m: the versus screen for the same config runs to its end; Start ends it early; a picture of it is saved.
            bool versus = false;
            int versusSteps = 0;
            if (first != null)
            {
                using var vs = new Kunio.Client.Video.PpuFrameSource(KunioSession.Prg!, KunioSession.Chr!,
                    Kunio.Game.Core.Flow.MatchStarter.Versus(config, KunioSession.Prg!, 0x1234), Kunio.Game.Core.ClassicViewRule.Wide);
                var press = new byte[4];
                for (; versusSteps < 2000 && !Kunio.Game.Core.Flow.MatchStarter.VersusOver(vs.Ram); versusSteps++)
                {
                    press[0] = (byte)(versusSteps == 150 ? PadBits.Start : 0);
                    vs.Step(press);
                    if (versusSteps == 120 && shots != null && KunioSession.Palette is { } pal)
                    {
                        var indices = new byte[vs.Width * vs.Height];
                        var newest = new byte[indices.Length];
                        while (vs.TryTake(newest)) newest.CopyTo(indices, 0);
                        var rgb = new byte[indices.Length * 3];
                        new Kunio.Client.Video.NesPalette(pal).ToRgb(indices, rgb);
                        // E14.q, E18.o: the hack's presentation screen, as the match runner draws it.
                        var art = Kunio.Client.Ui.VersusArt.Create(KunioSession.SpriteImage, config,
                            Kunio.Client.Settings.ClientText.For(new Kunio.Client.Settings.SettingsStore().Load()), Kunio.Client.Settings.ClientText.Font());
                        art?.Draw(rgb, vs.Width, vs.Height, versusSteps, vehicle: false);
                        Video.Backdrop.FillPillarbox(rgb, vs.Width, vs.Height, presentation: art != null);
                        art?.DrawVehicle(rgb, vs.Width, vs.Height);
                        GD.Print($"KUNIO SMOKE VERSUS art {(art != null ? "T358 presentation" : "none (pack without the hack's presentation objects)")}");
                        Image.CreateFromData(vs.Width, vs.Height, false, Image.Format.Rgb8, rgb).SavePng(Path.Combine(shots, "e14m-versus.png"));
                    }
                    vs.DropQueued();
                }
                versus = Kunio.Game.Core.Flow.MatchStarter.VersusOver(vs.Ram) && versusSteps > 150 && versusSteps < 400;
            }
            if (!start || !rows || !refused || first == null || !play || !versus)
                throw new InvalidOperationException($"weather: start={start} rows={rows} refused={refused} first={first != null} ({error}) play={play} at {reached} versus={versus} ({versusSteps} steps)");
            GD.Print("KUNIO SMOKE WEATHER ok");
        }
        finally { _host.RemoveChild(view); view.QueueFree(); }
    }

    /// <summary>E14.h.1: the locker room: the original's cursor moves, only the captain's pad steers, disabled items, B, В игру; the captains'
    /// order; a picture.</summary>
    private void LockerRoomSmoke()
    {
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.LockerRoomView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.LockerRoomView>();
        view.ReadPads = false;
        _host.AddChild(view);
        try
        {
            view.Redraw();
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14h1-locker-room.png")); }
            // E20.g: В игру in clashing kits is refused: the cursor goes to Форма (when offered) and the screen says why.
            var shown = (Kunio.Client.Ui.Screens.LockerRoomScreen)view.Screen;
            shown.PlayBlocked = () => true;
            var both = new byte[4];
            both[0] = both[1] = PadBits.A; shown.Update(both); both[0] = both[1] = 0; shown.Update(both);
            bool refused = shown.Refused && shown.Cursor == (shown.Enabled.Contains(Kunio.Client.Ui.Screens.LockerRoomScreen.Item.Kit) ? 7 : 2);
            view.Redraw();
            if (shots != null) view.SavePng(Path.Combine(shots, "e20g-locker-clash.png"));
            shown.PlayBlocked = null;
            var s = new Kunio.Client.Ui.Screens.LockerRoomScreen(Kunio.Game.Content.Text.Strings.Create("ru"), 2, 1);
            var pads = new byte[4];
            void Tap(int pad, byte bits) { pads[pad] = bits; s.Update(pads); pads[pad] = 0; s.Update(pads); }
            var chosen = new System.Collections.Generic.List<Kunio.Client.Ui.Screens.LockerRoomScreen.Item>();
            s.Chosen += chosen.Add;
            Tap(0, PadBits.Down);                                               // pad 0 is not this captain
            bool owner = s.Cursor == 2;                                         // E18.j: opens on В игру
            Tap(1, PadBits.Up); Tap(1, PadBits.Right);                           // 2 -> 1 (Игроки) -> 4 (Информация): 05:90D2
            bool moves = s.Cursor == 4;
            Tap(1, PadBits.Left); Tap(1, PadBits.A);                             // -> 1, disabled: nothing
            bool disabled = s.Cursor == 1 && chosen.Count == 0;
            Tap(1, PadBits.B);                                                  // back to В игру
            bool back = s.Cursor == 2;
            Tap(1, PadBits.A);
            bool play = chosen.Count == 1 && chosen[0] == Kunio.Client.Ui.Screens.LockerRoomScreen.Item.Play;
            var two = Kunio.Client.Ui.Screens.LockerRoomView.Captains(new Kunio.Game.Core.Flow.MatchConfig(1, 1, hostTeam: 1));
            bool captains = two.Count == 2 && two[0] == (1, 1) && two[1] == (0, 0)
                && Kunio.Client.Ui.Screens.LockerRoomView.Captains(new Kunio.Game.Core.Flow.MatchConfig(1, 0)).Count == 1
                && Kunio.Client.Ui.Screens.LockerRoomView.Captains(new Kunio.Game.Core.Flow.MatchConfig(0, 0)).Count == 0;
            if (!owner || !moves || !disabled || !back || !play || !captains || !refused)
                throw new InvalidOperationException($"locker room: owner={owner} moves={moves} disabled={disabled} back={back} play={play} captains={captains} refused={refused}");
            GD.Print("KUNIO SMOKE LOCKER ROOM ok");
        }
        finally { _host.RemoveChild(view); view.QueueFree(); }
    }

    /// <summary>E14.h.2: the tactics screen: formation, one substitution, Start; the match start writes them ($0530, $0532+); a picture.</summary>
    private void TacticsSmoke()
    {
        Kunio.Client.Ui.Screens.TacticsView.Team = 0;
        Kunio.Client.Ui.Screens.TacticsView.Pad = 0;
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.TacticsView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.TacticsView>();
        view.ReadPads = false;
        _host.AddChild(view);
        try
        {
            var s = (Kunio.Client.Ui.Screens.TacticsScreen)view.Screen;
            var pads = new byte[4];
            void Tap(int pad, byte bits) { pads[pad] = bits; s.Update(pads); pads[pad] = 0; s.Update(pads); }
            Kunio.Game.Core.Flow.TeamLineup? done = null;
            byte plan = 0;
            s.Done += (l, p) => { done = l; plan = p; };
            Tap(1, PadBits.Right);                                              // not the captain's pad
            bool owner = !s.Yes;
            var order = s.Characters.ToArray();
            // Exercise the scaled Godot input path as well as the canvas-level gestures.
            view.ReadPads = true;
            view.Redraw();
            var picture = view.GetChildren().OfType<TextureRect>().Single();
            Vector2 Pixel(int x, int y) => picture.Position + picture.Size * new Vector2((x + 0.5f) / view.Canvas.Width, (y + 0.5f) / view.Canvas.Height);
            void Mouse(MouseButton button, bool down, int x, int y) =>
                view._GuiInput(new InputEventMouseButton { ButtonIndex = button, Pressed = down, Position = Pixel(x, y) });
            void Carry()
            {
                Mouse(MouseButton.Left, true, 128, 72);
                view._GuiInput(new InputEventMouseMotion { Position = Pixel(56, 71), ButtonMask = MouseButtonMask.Left });
                if (!s.Dragging || view.MouseDefaultCursorShape != Control.CursorShape.CanDrop)
                    throw new InvalidOperationException("Pitch drag motion");
            }
            Carry();
            Mouse(MouseButton.Right, true, 56, 71);
            Mouse(MouseButton.Left, false, 56, 71);
            if (s.Holding || !s.Characters.SequenceEqual(order)) throw new InvalidOperationException("Pitch drag cancellation");
            Carry();
            view.Redraw();
            if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } fieldShots)
                view.SavePng(Path.Combine(fieldShots, "drag-field.png"));
            Mouse(MouseButton.Left, false, 56, 71);
            view.ReadPads = false;
            if (s.Characters[5] != order[0] || s.Characters[0] != order[5]) throw new InvalidOperationException("Pitch swap");
            DragSmoke(view, 40, 145, 56, 71, "card");
            if (!s.Characters.SequenceEqual(order)) throw new InvalidOperationException("Card to pitch");
            Tap(0, PadBits.Right); Tap(0, PadBits.A);                            // Да: the formation list
            Tap(0, PadBits.Down); Tap(0, PadBits.A);                             // 1-2-2
            bool formation = s.Formation == 1 && s.Current == Kunio.Client.Ui.Screens.TacticsScreen.Stage.SubstitutionQuestion;
            Tap(0, PadBits.Right); Tap(0, PadBits.A);                            // Да: the positions in turn
            // E14.r: position 0 gets character 2 (Down from card 0), then the cursor skips it: Up from 2 goes to 0.
            Tap(0, PadBits.Down); Tap(0, PadBits.A);
            bool skip = s.Position == 1 && s.Assigned(2);
            DragSmoke(view, 128, 48, 56, 71);
            if (s.Characters[5] != 2 || s.Characters.ToArray().Distinct().Count() != 6)
                throw new InvalidOperationException("Partial assignment to pitch");
            DragSmoke(view, 56, 71, 128, 48);
            DragSmoke(view, 128, 48, 168, 96); // return to the initial order
            Tap(0, PadBits.Right); Tap(0, PadBits.A);
            Tap(0, PadBits.Down); Tap(0, PadBits.A);
            skip &= s.Position == 1 && s.Assigned(2);
            if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } assignShots)
            {
                Directory.CreateDirectory(assignShots);
                view.Redraw();
                view.SavePng(Path.Combine(assignShots, "e14r-assign.png"));
            }
            Tap(0, PadBits.Up); Tap(0, PadBits.Up);
            bool skipped = !s.Assigned(s.Card);
            Tap(0, PadBits.B);                                                   // back: position 0 again, character 2 free
            bool back = s.Position == 0 && !s.Assigned(2);
            Tap(0, PadBits.A);                                                   // character 2 on position 0 again
            for (int i = 0; i < 5; i++) Tap(0, PadBits.A);                       // the others: the cursor stands on a free card
            bool assigned = s.Current == Kunio.Client.Ui.Screens.TacticsScreen.Stage.Plan && s.Characters[0] == 2
                && s.Characters.ToArray().Distinct().Count() == 6;
            Tap(0, PadBits.Right);                                               // attack: Вестись (2)
            Tap(0, PadBits.Down); Tap(0, PadBits.Left);                          // shooting: Всегда (0)
            bool planned = s.Plan == 0x52;
            bool swap = skip && skipped && back && assigned && planned;
            view.Redraw();
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14h2-tactics.png")); }
            Tap(0, PadBits.A);                                                   // the plan's A ends
            bool start = false;
            if (done != null && plan == 0x52)
            {
                var config = Kunio.Client.Ui.Screens.MatchConfigs.With(new Kunio.Game.Core.Flow.MatchConfig(1, 1), lineup0: done);
                byte[] ram = Kunio.Game.Core.Flow.MatchStarter.Start(config, KunioSession.Prg!, 0x1234).Ram.ToArray();
                var left = new ClassicMatchState(ram).Team(0);
                start = (byte)left.Formation == 1 && left.RosterIndex(0) == 2;                      // team 0 = left: position 0 at $0532
            }
            if (!owner || !formation || !swap || done == null || !start)
                throw new InvalidOperationException($"tactics: owner={owner} formation={formation} assign={swap} done={done != null} start={start}");
            GD.Print("KUNIO SMOKE TACTICS ok");
        }
        finally { _host.RemoveChild(view); view.QueueFree(); }
    }

    /// <summary>E14.h.4: the locker room's weather: the set weather and the puddles; any of A, B, Start of the captain closes it.</summary>
    private void ForecastSmoke()
    {
        var config = new Kunio.Game.Core.Flow.MatchConfig(rain: 3, wind: 1, humidity: 60, surface: Kunio.Game.Core.Flow.FieldSurface.Grass, lightning: 2);
        Kunio.Game.Core.Flow.MatchConfig? saved = KunioSession.Config;
        int half = Kunio.Client.Ui.Screens.LockerRoomView.Half;
        KunioSession.Config = config;
        Kunio.Client.Ui.Screens.LockerRoomView.Half = 1;
        Kunio.Client.Ui.Screens.ForecastView.Pad = 0;
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.ForecastView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.ForecastView>();
        view.ReadPads = false;
        _host.AddChild(view);
        try
        {
            var s = (Kunio.Client.Ui.Screens.ForecastScreen)view.Screen;
            var pads = new byte[4];
            int closed = 0;
            s.Closed += () => closed++;
            pads[1] = PadBits.A; s.Update(pads); pads[1] = 0; s.Update(pads);   // not the captain
            pads[0] = PadBits.B; s.Update(pads); pads[0] = 0; s.Update(pads);
            bool wetness = s.Wetness == 3
                && Kunio.Client.Ui.Screens.ForecastView.Wetness(Kunio.Client.Ui.Screens.MatchConfigs.With(config, surface: Kunio.Game.Core.Flow.FieldSurface.Sand)) == 0;
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null)
            {
                Directory.CreateDirectory(shots);
                view.Redraw();
                view.SavePng(Path.Combine(shots, "e14h4-forecast.png"));
            }
            if (closed != 1 || !wetness) throw new InvalidOperationException($"forecast: closed={closed} wetness={wetness}");
            GD.Print("KUNIO SMOKE FORECAST ok");
        }
        finally
        {
            _host.RemoveChild(view);
            view.QueueFree();
            KunioSession.Config = saved;
            Kunio.Client.Ui.Screens.LockerRoomView.Half = half;
        }
    }
}
