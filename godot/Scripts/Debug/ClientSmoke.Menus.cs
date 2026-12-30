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
    /// <summary>E14.a: the UI kit's test screen builds, draws in the pack font and navigates with synthetic pad input (only the owner's pad).</summary>
    private void UiSmoke()
    {
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.UiDemoView.ScenePath).Instantiate<Kunio.Client.Ui.UiDemoView>();
        view.ReadPads = false;
        _host.AddChild(view);
        try
        {
            var screen = (Kunio.Client.Ui.UiDemoScreen)view.Screen;
            MenuRepeatSmoke(screen.Text);
            var pads = new byte[4];
            void Frame(byte pad0, byte pad1 = 0) { pads[0] = pad0; pads[1] = pad1; screen.Update(pads); }
            void Tap(byte bits) { Frame(bits); Frame(0); }
            bool drawn = view.Canvas.Pixels.Contains(Kunio.Client.Ui.UiColors.Text) && view.Canvas.Pixels.Contains(Kunio.Client.Ui.UiColors.Other);
            bool focus = screen.Focused == screen.HalfTimeRow;
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14a-ui-demo.png")); }
            var sounds = new System.Collections.Generic.List<byte>();         // E22.h: a sound per press, by button
            screen.Sound += sounds.Add;
            Tap(PadBits.Right);
            bool half = screen.HalfTime == 1;
            Frame(0, PadBits.Down); Frame(0, 0);                                 // pad 2 does not steer player 1's screen
            bool owner = screen.Focused == screen.HalfTimeRow;
            Tap(PadBits.Down);
            foreach (var _choice in screen.BotSpeedRow.Values) Tap(PadBits.Right);
            bool cycle = screen.Focused == screen.BotSpeedRow && screen.BotSpeed == 0;
            Tap(PadBits.Down);
            for (int f = 0; f <= 32; f++) Frame(PadBits.Right);                 // press + repeats at 20, 26, 32
            Frame(0);
            bool repeat = screen.Humidity == 4;
            Tap(PadBits.Down);
            bool wrap = screen.Focused == screen.HalfTimeRow;
            int confirmed = -1, back = -1;
            screen.Confirmed += p => confirmed = p;
            screen.Back += p => back = p;
            int started = -1;
            screen.Started += p => started = p;
            Tap(PadBits.A);                                                     // A moves on to the next row
            bool advance = screen.Focused == screen.BotSpeedRow && started < 0;
            Tap(PadBits.B);                                                     // B: back to the previous row, the screen stays
            advance &= screen.Focused == screen.HalfTimeRow && back < 0;
            Tap(PadBits.B);                                                     // B on the first row: leave the screen
            screen.Relabel(Kunio.Game.Content.Text.Strings.Create("en", KunioSession.Content?.Text));
            bool relabel = screen.Focused == screen.HalfTimeRow && screen.HalfTimeRow.Values[0] == "2 MIN" && screen.HalfTime == 1 &&
                screen.BotSpeedRow.Values[3] == "R5" && screen.BotSpeedRow.Values[4] == "PRIME";
            Tap(PadBits.A); Tap(PadBits.A); Tap(PadBits.A);                     // A on the last row: the screen is done
            advance &= started == 0;
            string heard = string.Join(",", sounds.Select(s => s.ToString("X2")));
            int moves = 8 + screen.BotSpeedRow.Values.Count; // one full cycle plus moves on the other rows
            bool sound = heard == string.Join(",", Enumerable.Repeat("32", moves).Concat(new[] { "33", "34", "34", "33", "33", "33" }));
            if (!sound) throw new InvalidOperationException($"ui: menu sounds {heard}");
            string probes = string.Join(",", new byte[] { 0x32, 0x33, 0x34 }.Select(s => $"{s:X2}:{Kunio.Client.Audio.MenuMusic.Probe(s)}"));
            if (probes.Contains(":0")) throw new InvalidOperationException($"ui: a menu sound is silent {probes}");
            view.Redraw();
            if (shots != null) view.SavePng(Path.Combine(shots, "e14a-ui-demo-en.png"));
            if (!drawn || !focus || !half || !owner || !cycle || !repeat || !wrap || confirmed != 0 || back != 0 || !relabel || !advance)
                throw new InvalidOperationException($"ui: drawn={drawn} focus={focus} half={half} owner={owner} cycle={cycle} repeat={repeat} wrap={wrap} confirmed={confirmed} back={back} relabel={relabel} advance={advance}");
            GD.Print($"KUNIO SMOKE UI ok (sounds {sounds.Count}, APU writes {probes})");
        }
        finally { _host.RemoveChild(view); view.QueueFree(); }
    }

    /// <summary>E14.b: every row of the main menu with synthetic input, then the config it gives.</summary>
    private void MainMenuSmoke()
    {
        using var state = new Kunio.Client.Ui.Screens.MenuState();
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.MainMenuView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.MainMenuView>();
        view.ReadPads = false;
        _host.AddChild(view);
        try
        {
            var screen = (Kunio.Client.Ui.Screens.MainMenuScreen)view.Screen;
            var pads = new byte[4];
            void Tap(byte bits) { pads[0] = bits; screen.Update(pads); pads[0] = 0; screen.Update(pads); }
            void Taps(byte bits, int n) { for (int i = 0; i < n; i++) Tap(bits); }
            var defaults = screen.ToConfig();
            bool start = defaults.Humans(0) == 1 && defaults.Humans(1) == 1 && defaults.Mode == Kunio.Game.Core.Flow.MatchMode.Minibattle
                && defaults.Overtime && defaults.Penalties && defaults.HostTeam == 0 && !defaults.SelectSwitch && screen.HostInterval == 2;
            Tap(PadBits.A);
            bool advance = screen.Focused == screen.Team2Row && screen.Team1Row.Picked;  // A moves on; E25.a: the default "1" is picked
            Tap(PadBits.Left);
            if (screen.ToConfig().Humans(1) != 0 || screen.WinTarget != 5)
                throw new InvalidOperationException("Minibattle: expected 1 vs CPU and five wins");
            if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } folder)
            {
                view.Redraw();
                view.SavePng(Path.Combine(folder, "minibattle-setup.png"));
            }
            Tap(PadBits.Right);
            if (screen.ToConfig().Humans(1) != 1) throw new InvalidOperationException("CPU must cycle to 1");
            Tap(PadBits.Up);
            Tap(PadBits.Left);                                                  // team 1: CPU
            Tap(PadBits.Down); Taps(PadBits.Right, 2);                           // team 2: 3 players
            Tap(PadBits.Down);                                                  // mode: minibattle
            Tap(PadBits.Down); Tap(PadBits.Right);                              // +penalties off
            Tap(PadBits.Down); Tap(PadBits.Right);                              // +overtime off
            Tap(PadBits.Down); Tap(PadBits.Right);                              // SELECT: yes
            Tap(PadBits.Down); Tap(PadBits.Right);                              // interval 2 -> 3
            var c = screen.ToConfig();
            bool rows = c.Humans(0) == 0 && c.Humans(1) == 3 && !c.Penalties && !c.Overtime && c.SelectSwitch && c.HostTeam == 0 && screen.HostInterval == 3;
            Tap(PadBits.Down);
            Taps(PadBits.Left, 5);
            if (screen.WinTarget != Series.MaxWins) throw new InvalidOperationException("Win target lower boundary");
            Tap(PadBits.Right);
            if (screen.WinTarget != 1) throw new InvalidOperationException("Win target upper boundary");
            Taps(PadBits.Up, 5); Taps(PadBits.Right, 2);                         // mode: PK training; the toggles are skipped now
            bool pk = screen.Mode == 2 && !screen.PenaltiesToggle.Focusable && !screen.TargetRow.Focusable;
            Tap(PadBits.Down);
            bool skip = screen.Focused == screen.SelectRow;
            Kunio.Game.Core.Flow.MatchConfig? chosen = null;
            screen.Started += _ => chosen = screen.ToConfig();
            Tap(PadBits.Start);
            bool done = chosen?.Mode == Kunio.Game.Core.Flow.MatchMode.PenaltyTraining && Kunio.Client.Ui.Screens.MainMenuView.Chosen?.Mode == chosen.Mode;
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            view.Redraw();
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14b-main-menu.png")); }
            if (!start || !rows || !pk || !skip || !done || !advance)
                throw new InvalidOperationException($"main menu: start={start} rows={rows} pk={pk} skip={skip} done={done} advance={advance}");
            var resumed = new Kunio.Client.Ui.Screens.MainMenuScreen(screen.Text, defaults, [2, 4], 6);
            resumed.TargetRow.Step(-1);
            if (resumed.WinTarget != 5) throw new InvalidOperationException("Cannot reduce target with a lead");
            resumed.TargetRow.Step(-1);
            if (resumed.WinTarget != Series.MaxWins) throw new InvalidOperationException("Target below current wins");
            PointerSmoke(screen.Text, defaults);
            CheckMinibattleEnd(defaults);
            CheckHostRotation(screen.Text);
            GD.Print("KUNIO SMOKE MAIN MENU ok");
        }
        finally { _host.RemoveChild(view); view.QueueFree(); }
    }

    private static void CheckHostRotation(Kunio.Game.Content.Text.Strings text)
    {
        using var state = new Screens.MenuState();
        var setup = Screens.MainMenuView.Chosen = new MatchConfig(2, 2, winTarget: 7);
        var series = Screens.TeamSelectView.Series = new Series(15);
        Screens.MainMenuView.HostInterval = 2;
        for (int game = 0; game < 6; game++)
        {
            int left = game is 2 or 3 ? 1 : 0;
            var config = Screens.TeamSelectView.ForNextGame();
            var again = Screens.TeamSelectView.ForNextGame();
            if (config.HostTeam != left || again.HostTeam != left || config.Lineup(0).Captain != 1 || config.Lineup(1).Captain != 2)
                throw new InvalidOperationException($"Host rotation game {game + 1}");
            var settings = new Screens.MatchSettingsScreen(text, config);
            var weather = new Screens.WeatherScreen(text, config);
            int pad = left, other = pad ^ 1;
            static void Tap(Ui.UiScreen s, int p, byte button)
            {
                byte[] pads = new byte[4];
                pads[p] = button;
                s.Update(pads);
                s.Update(new byte[4]);
            }
            int before = settings.BotSpeed;
            Tap(settings, pad, PadBits.Down);
            Tap(settings, other, PadBits.Right);
            Tap(weather, other, PadBits.Right);
            if (weather.Rain != 0 || settings.BotSpeed != before)
                throw new InvalidOperationException("The away pad changed conditions");
            Tap(settings, pad, PadBits.Right);
            Tap(weather, pad, PadBits.Right);
            if (weather.Rain != 1 || settings.BotSpeed == before || weather.ToConfig().HostTeam != left)
                throw new InvalidOperationException("The home captain could not change conditions");
            var start = MatchStarter.Start(config, KunioSession.Prg!, 45);
            byte[] pads = new byte[4];
            LocalHumans.ClassicPads([1, 2, 3, 4], LocalHumans.Map(config)!, start.PadHumans, pads);
            if (!pads.SequenceEqual(left == 0 ? new byte[] { 1, 2, 3, 4 } : new byte[] { 2, 1, 4, 3 }))
                throw new InvalidOperationException("The controllers changed teams");
            series.SetPick(0, 1);
            series.SetPick(1, 2);
            series.FinishGame(game % 3 - 1);
        }
        var changed = new Screens.MainMenuScreen(text, setup, [2, 2], games: 6);
        changed.HostRow.Step(-1);
        changed.HostRow.Step(-1);
        if (changed.HostInterval != 0 || changed.Host != 0 || LocalHumans.SettingsPad(new MatchConfig(1, 0, hostTeam: 1)) != 0)
            throw new InvalidOperationException("Disabled rotation or solo play");
        Screens.TeamSelectView.Series = null;
        if (Screens.TeamSelectView.ForNextGame().HostTeam != 0) throw new InvalidOperationException("New series starts on team 1");
        GD.Print("KUNIO SMOKE HOST ROTATION ok 112211");

        var retry = Screens.TeamSelectView.Series = new Series(17);
        retry.DrawBans(3);
        int[] clubs = Enumerable.Range(0, MatchConfig.TeamCount).Where(t => !retry.IsBanned(t)).TakeLast(2).ToArray();
        for (int i = 0; i < 3; i++)
        {
            var before = retry.ToBytes();
            retry.SetPick(0, clubs[0]);
            retry.SetPick(1, clubs[1]);
            var fixture = new MatchConfig(team0: clubs[0], team1: clubs[1], rain: 2, autoban: true, autobanCount: 3,
                hostTeam: i / 2);
            Screens.TeamSelectView.RetryGame(fixture);
            var replay = Screens.TeamSelectView.ForNextGame();
            var select = new Screens.TeamSelectScreen(text, replay, retry, reselecting: Screens.TeamSelectView.Reselecting);
            if (select.Autoban || !retry.ToBytes().SequenceEqual(before) || replay.HostTeam != i / 2 || replay.Rain != 2 ||
                select.ShownTeam(0) != clubs[0] || select.ShownTeam(1) != clubs[1] || retry.Pick(0) != -1 || retry.Pick(1) != -1)
                throw new InvalidOperationException("Return changed the series, host or team cursors");
            retry.SetPick(0, clubs[0]);
            retry.SetPick(1, clubs[1]);
            retry.FinishGame(i % 2);
            if (Screens.TeamSelectView.Reselecting) throw new InvalidOperationException("Retry carried into next game");
        }
        GD.Print("KUNIO SMOKE MATCH RETURN ok");
    }

    internal static void DragSmoke(Ui.UiScreenView view, int x, int y, int tx, int ty, string? shot = null)
    {
        view.Redraw();
        var menu = view.Screen.GestureOwner;
        menu.BeginGesture(x, y);
        bool valid = menu.MoveGesture(tx, ty);
        view.Redraw(); // The actual release usually arrives after a redraw.
        if (shot != null && System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } folder)
            view.SavePng(Path.Combine(folder, "drag-" + shot + ".png"));
        menu.EndGesture(tx, ty);
        if (!valid || menu.Holding || menu.DragHint != null)
            throw new InvalidOperationException($"Drag {menu.GetType().Name} ({x},{y}) to ({tx},{ty})");
    }

    private static void PointerSmoke(Kunio.Game.Content.Text.Strings text, MatchConfig config)
    {
        var canvas = new Ui.UiCanvas(ClientText.Font());
        bool Point(Ui.UiScreen screen, int x, int y, bool click = true)
        {
            screen.Render(canvas);
            return screen.Pointer(x, y, click);
        }

        var local = new Screens.MainMenuScreen(text, config);
        var cpu = local.Team2Row.Values[^1];
        if (!Point(local, cpu.X, cpu.Y, false) || local.ToConfig().Humans(1) != 1 ||
            !Point(local, cpu.X, cpu.Y) || local.ToConfig().Humans(1) != 0 ||
            !Point(local, 143, 98) || local.Mode != 2 || Point(local, 200, 210) || Point(local, 42, 89))
            throw new InvalidOperationException("Pointer: hover, player counts or PK locks");

        var settings = new Screens.MatchSettingsScreen(text, config);
        if (settings.BotRow == null) throw new InvalidOperationException("Missing shared bot level.");
        int last = settings.BotRow.X!.Value + settings.BotRow.Width - 1;
        if (!Point(settings, last, settings.BotRow.Y) || settings.ToConfig().BotSpeed != BotSpeed.Prime)
            throw new InvalidOperationException("Pointer: Prime must be clickable at the right edge.");

        var duel = new Screens.MatchSettingsScreen(text, new MatchConfig(0, 0));
        if (duel.BotRow != null || duel.Team1Bots is not { } first || duel.Team2Bots is not { } second ||
            !Point(duel, first.ValueX - 4, first.Y) || !Point(duel, second.ValueX + 4, second.Y) ||
            duel.ToConfig() is not { BotSpeed: BotSpeed.Prime, BotSpeed1: BotSpeed.Medium })
            throw new InvalidOperationException("Independent CPU levels with the pointer.");

        var host = new Screens.RoomSettingsScreen(text, config);
        var guest = new Screens.RoomSettingsScreen(text, config, readOnly: true);
        for (int i = 0; i < 3; i++)
            if (!Point(host, 209, 119)) throw new InvalidOperationException("Room bot choice");
        if (host.ToConfig().BotSpeed != BotSpeed.R5 || Point(guest, 209, 119))
            throw new InvalidOperationException("R5 must be selectable by the host");
        if (!Point(host, 209, 119) || host.ToConfig().BotSpeed != BotSpeed.Prime || Point(guest, 209, 119))
            throw new InvalidOperationException("Prime must be selectable by the host");
        if (!Point(host, 194, 89) || host.WinTarget != 6 || Point(guest, 194, 89) ||
            !Point(host, 150, 26) || !Point(guest, 150, 26) || !Point(host, 164, 52) || Point(guest, 164, 52) ||
            !Point(host, 164, 182) || !Point(host, 164, 198) || Point(guest, 164, 182) || Point(guest, 164, 198) ||
            !Point(host, 164, 168) || Point(guest, 164, 168) || host.GoalReplays || !guest.GoalReplays ||
            Point(host, 164, 182) || Point(host, 164, 198) ||
            host.ToConfig().Rain == config.Rain || guest.ToConfig().Rain != config.Rain)
            throw new InvalidOperationException("Pointer: room settings or host-only rules");
        if (host.HostInterval != 2 || !Point(host, 158, 133) || host.HostInterval != 3 || Point(guest, 158, 133))
            throw new InvalidOperationException("Room rotation control");
        guest.Show(host.ToConfig(), host.HostInterval);
        if (guest.HostInterval != 3) throw new InvalidOperationException("Room rotation did not reach guest");
        if (guest.GoalReplays || guest.ReplaySeconds != GoalReplay.LastShot || guest.ReplaySlowdown != 1 ||
            guest.WinTarget != 6 || guest.ToConfig().Rain != host.ToConfig().Rain || guest.ToConfig().BotSpeed != BotSpeed.Prime)
            throw new InvalidOperationException("Pointer: guest did not receive updated rules");
        var captain = new Screens.RoomSettingsScreen(text, new MatchConfig(hostTeam: 1), conditions: true);
        if (Point(captain, 194, 89) || Point(captain, 140, 58) || !Point(captain, 209, 119) ||
            !Point(captain, 150, 26) || Point(captain, 158, 133) || Point(captain, 160, 119) ||
            !Point(captain, 164, 52) || captain.ToConfig().Rain == 0 || captain.ToConfig().HostTeam != 1)
            throw new InvalidOperationException("The captain may adjust conditions but not series settings");
        var ongoing = new Screens.RoomSettingsScreen(text, config, hasGames: true);
        if (!Point(ongoing, 150, 26) || Point(ongoing, 160, 119) || Point(ongoing, 158, 133))
            throw new InvalidOperationException("Pointer: cannot redraw bans after a draw");
        var career = new Screens.RoomSettingsScreen(text, config, career: true);
        if (Point(career, 194, 89) || Point(career, 140, 58) || !Point(career, 194, 104))
            throw new InvalidOperationException("Pointer: career rules");
        var room = new Screens.RoomInfoScreen(text);
        string? chosen = null;
        room.Chosen += id => chosen = id;
        room.Set([], [("one", "1"), ("two", "2")]);
        if (!Point(room, 30, 57, false) || chosen != null || !Point(room, 30, 57) || chosen != "two")
            throw new InvalidOperationException("Pointer: room actions");
        var teams = new Screens.TeamSelectScreen(text, new MatchConfig(1, 1), new Series(19));
        teams.Command(PadBits.A);
        canvas.Sprites = true;
        teams.Render(canvas);
        teams.BeginGesture(62, 107);
        teams.EndGesture(92, 185);
        if (teams.Series.Pick(0) < 0) throw new InvalidOperationException("Team drop");
        teams.Render(canvas);
        teams.BeginGesture(92, 185);
        teams.EndGesture(62, 107);
        if (teams.Series.Pick(0) >= 0) throw new InvalidOperationException("Return team");
        var draft = new Screens.DraftScreen(text) { PlayerId = 1 };
        int[,] slots = new int[2, 6];
        slots[0, 0] = 1;
        slots[1, 0] = 2;
        void Sync(int turn, int selected)
        {
            draft.Draft = new([3], slots, 1, 2, turn, 0, 0, selected, 0, false, false, -1);
            draft.ConfirmSelection();
            draft.Render(canvas);
        }
        int requests = 0;
        draft.Request += (_, _, _) => requests++;
        Sync(1, 0);
        draft.BeginGesture(110, 50);
        draft.EndGesture(30, 66);
        if (requests != 0 || draft.DragHint != text["drag.blocked"]) throw new InvalidOperationException("Out of turn");
        draft.BeginGesture(195, 50);
        draft.EndGesture(30, 66);
        if (requests != 0 || draft.DragHint != text["drag.blocked"]) throw new InvalidOperationException("Opponent drag");
        Sync(0, 0);
        draft.BeginGesture(110, 50);
        draft.EndGesture(30, 50);
        if (requests != 0 || draft.DragHint != text["drag.invalid"]) throw new InvalidOperationException("Occupied drop");
        draft.BeginGesture(110, 50);
        draft.EndGesture(-1, -1);
        if (requests != 0 || draft.Holding) throw new InvalidOperationException("Outside drop");
        draft.BeginGesture(110, 50);
        draft.EndGesture(30, 66);
        if (requests != 1 || !draft.AwaitingSelection) throw new InvalidOperationException("Selection request");
        slots[0, 1] = 4;
        Sync(0, 3);
        if (requests != 1 || draft.AwaitingSelection) throw new InvalidOperationException("Stale draft drop");
        draft.BeginGesture(30, 50);
        draft.EndGesture(111, 130);
        if (requests != 1) throw new InvalidOperationException("Cannot return the captain");
        local.BeginGesture(cpu.X, cpu.Y);
        local.EndGesture(cpu.X + 1, cpu.Y + 1);
        if (local.Focused != local.Team2Row) throw new InvalidOperationException("Click jitter");
        GD.Print("KUNIO SMOKE DRAG locks and cancellation ok");
        GD.Print("KUNIO SMOKE POINTER ok");
    }

    private void CheckMinibattleEnd(MatchConfig config)
    {
        var series = Screens.TeamSelectView.Series = new Series(7);
        Screens.MainMenuView.WinTarget = 5;
        var last = Screens.ResultsView.Last;
        try
        {
            foreach (int winner in new[] { 0, 0, 1, 0, 0, -1, 0 })
            {
                series.SetPick(0, 0);
                series.SetPick(1, 1);
                series.FinishGame(winner);
                Screens.ResultsView.Last = (config, [winner == 0 ? 1 : 0, winner == 1 ? 1 : 0], winner);
                var view = new Screens.ResultsView { ReadPads = false };
                _host.AddChild(view);
                bool final = ((Screens.ResultsScreen)view.Screen).Leaders != null;
                _host.RemoveChild(view);
                view.QueueFree();
                if (final != (series.Games == 7)) throw new InvalidOperationException($"Unexpected series end at game {series.Games}");
            }
        }
        finally { Screens.ResultsView.Last = last; }
    }
}
