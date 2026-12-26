using System;
using System.IO;
using System.Linq;
using Godot;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Statistics;
using Kunio.Game.Core.Flow;
using BootItem = Kunio.Client.Boot.BootMenuScreen.Item;
using Screens = Kunio.Client.Ui.Screens;
using StatsScreen = Kunio.Client.Ui.Screens.StatisticsScreen;

namespace Kunio.Client.Boot;

internal sealed partial class ClientSmoke
{
    /// <summary>Exercise the title without quitting the smoke process, then check both builds' game lists.</summary>
    private void BootSmoke()
    {
        var view = new BootView { Create = settings => new BootMenuScreen(ClientText.For(settings), developer: true), ReadPads = false };
        _host.AddChild(view);
        try
        {
            BootMenuScreen menu = view.Menu;
            BootItem[] game = [BootItem.Play, BootItem.Career, BootItem.Network, BootItem.Stats, BootItem.Return];
            var t = ClientText.For(new SettingsStore().Load());
            RomPicker.EnableActions(menu, false);
            BootItem? chosen = null;
            menu.Chosen += item => chosen = item;
            var pads = new byte[4];
            void Tap(byte bits) { pads[0] = bits; menu.Update(pads); pads[0] = 0; menu.Update(pads); }
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            void Shot(string name)
            {
                view.Redraw();
                if (view.Canvas.Pixels[^1] != Ui.UiColors.Background) throw new InvalidOperationException($"Background on {name}");
                if (shots == null) return;
                Directory.CreateDirectory(shots);
                view.SavePng(Path.Combine(shots, name + ".png"));
            }
            if (!menu.Items.SequenceEqual([BootItem.Game, BootItem.Options, BootItem.Exit]) || menu.Current != BootItem.Game)
                throw new InvalidOperationException("Title actions");
            var backdrop = view.GetNode<ColorRect>("Backdrop");
            view.SetBusy(t["net.check_files"]);
            view.Redraw();
            if (backdrop.Color != Video.Backdrop.Colour.Darkened(0.5f)) throw new InvalidOperationException("Busy margins");
            view.SetBusy(null);
            view.Redraw();
            if (backdrop.Color != Video.Backdrop.Colour) throw new InvalidOperationException("Title margins");
            var fallback = BootFont.For(Kunio.Game.Content.Text.PixelFont.Create());
            foreach (var table in Kunio.Game.Content.Text.Strings.BuiltIn)
                foreach (string key in new[] { "boot.game", "boot.options", "boot.exit", "boot.warning", "boot.pack_missing",
                    "menu.minibattle", "career.title", "boot.network", "stats.title", "common.back", "boot.tools", "boot.open_tools" })
                    if (table.Strings[key].Any(c => !fallback.Covers(c.ToString())))
                        throw new InvalidOperationException($"Missing fallback glyph in {table.Language} {key}");
            menu.Show(t["boot.pack_missing"], false);
            Tap(PadBits.A);
            if (menu.IsEnabled(BootItem.Play) || menu.Current != BootItem.Stats || !menu.Items.SequenceEqual(game))
                throw new InvalidOperationException("Missing pack");
            Shot("e22w-missing");
            Tap(PadBits.Select);
            if (menu.Current != BootItem.Rom || !menu.Items.SequenceEqual([BootItem.Classic, BootItem.Rom, BootItem.Capture, BootItem.Return]))
                throw new InvalidOperationException("Developer tools");
            Shot("e22y-tools");
            Tap(PadBits.B);
            if (menu.Current != BootItem.Stats) throw new InvalidOperationException("Return from tools");
            Tap(PadBits.B);
            Tap(PadBits.Up); Tap(PadBits.Start);
            if (chosen != BootItem.Exit) throw new InvalidOperationException("Title exit");
            if (!menu.Pointer(128, 172, true) || chosen != BootItem.Options) throw new InvalidOperationException("Title settings");
            Tap(PadBits.Up);
            RomPicker.EnableActions(menu, true, network: true);
            menu.Show(t.Format("boot.pack_loaded", KunioSession.Content?.PackList ?? "rom", (KunioSession.Content?.GameplayHash ?? "0000000000000000")[..16]), ok: true);
            foreach (string language in new[] { "ru", "en" })
            {
                menu.Relabel(t.WithLanguage(language));
                Shot("e22w-title-" + language);
            }
            menu.Relabel(t);
            Shot("e22m-boot");
            var release = new BootMenuScreen(t, developer: false);
            release.Update([PadBits.Start, 0, 0, 0]);
            release.Update([PadBits.Select, 0, 0, 0]);
            if (!release.Items.SequenceEqual(game))
                throw new InvalidOperationException("Release actions");
            Tap(PadBits.Start);
            if (menu.Current != BootItem.Play || !menu.Items.SequenceEqual(game)) throw new InvalidOperationException("Game actions");
            foreach (string language in new[] { "ru", "en" })
            {
                menu.Relabel(t.WithLanguage(language));
                Shot("e22y-game-" + language);
            }
            menu.Relabel(t);
            Shot("e22w-game");
            if (menu.Pointer(128, 84, true)) throw new InvalidOperationException("Game row gap");
            for (int i = 0; i < game.Length; i++)
                if (!menu.Pointer(128, 68 + 30 * i, false) || menu.Current != game[i])
                    throw new InvalidOperationException($"Game pointer row {i}");
            if (!menu.Pointer(128, 188, true) || !menu.OnTitle) throw new InvalidOperationException("Game pointer return");
            Tap(PadBits.Start);
            Tap(PadBits.Up); Tap(PadBits.A);
            if (!menu.OnTitle || menu.Current != BootItem.Game) throw new InvalidOperationException("Title return");
            Tap(PadBits.A); Tap(PadBits.A);
            if (chosen != BootItem.Play) throw new InvalidOperationException("Title play");
            Tap(PadBits.Down); Tap(PadBits.A);
            if (chosen != BootItem.Career) throw new InvalidOperationException("No career on boot menu");
            Kunio.Client.Ui.Screens.CareerView.Smoke(_host, shots);
            Tap(PadBits.Down); Tap(PadBits.A);
            if (chosen != BootItem.Network) throw new InvalidOperationException("No network game on boot menu");
            Tap(PadBits.Down); Tap(PadBits.A);
            if (chosen != BootItem.Stats) throw new InvalidOperationException("No archive on boot menu");
            StatisticsSmoke(view, shots);
            GD.Print("KUNIO SMOKE BOOT ok");
        }
        finally { view.QueueFree(); }
    }

    private static void StatisticsSmoke(BootView parent, string? shots)
    {
        var sides = new SideReport[] { new(0, 0, "a", "Метеор", 0, 2, new()), new(1, 1, "b", "Стрела", 1, 1, new()) };
        var rows = Enumerable.Range(0, 12).Select(i => new Row(new Participant(i + 1, i % 2, i + 1,
            "Игрок " + (i + 1), i / 2, i >= 10 ? "GK" : "MF", i / 2, i / 2 + 1, "Капитан"), true, new())).ToArray();
        var match = new MatchReport("s", 1, "minibattle", "id", "finished", 10, 2, 0, false, sides, rows);
        var entry = new ReviewEntry(new MatchReview(match, [new(4, 1, 74, "goal", 1, 3, "super", 0, false)]));
        var text = parent.Menu.Text;
        var archive = new StatsScreen(text, [entry], null);
        int exports = 0, seriesExports = 0;
        archive.OpenHtml += (selected, series) =>
        {
            if (selected != entry) throw new InvalidOperationException("Wrong HTML selection");
            if (series) seriesExports++; else exports++;
            return true;
        };
        archive.Update([PadBits.Select, 0, 0, 0]);
        archive.Update([0, 0, 0, 0]);
        archive.Update([PadBits.A, 0, 0, 0]);
        archive.Update([0, 0, 0, 0]);
        archive.Update([PadBits.Select, 0, 0, 0]);
        if (exports != 2) throw new InvalidOperationException("HTML from archive and match");
        if (archive.Current != StatsScreen.Page.Match) throw new InvalidOperationException("Archive");
        archive.Update([PadBits.Right, 0, 0, 0]);
        archive.Update([PadBits.Select, 0, 0, 0]);
        if (archive.Current != StatsScreen.Page.Series || seriesExports != 1 || exports != 2)
            throw new InvalidOperationException("Series HTML");
        parent.ReadPads = true;
        Kunio.Client.Ui.Screens.StatisticsView.Open(parent, [entry]);
        var view = parent.GetChild<Kunio.Client.Ui.Screens.StatisticsView>(-1);
        var screen = (StatsScreen)view.Screen;
        void Check(byte bit, StatsScreen.Page page)
        {
            screen.Update([bit, 0, 0, 0]);
            screen.Update([0, 0, 0, 0]);
            if (screen.Current != page || parent.ReadPads) throw new InvalidOperationException($"Statistics {page}");
            view.Redraw();
            if (shots != null) view.SavePng(Path.Combine(shots, $"e33-{page}.png"));
        }
        Check(0, StatsScreen.Page.Match);
        for (int i = 0; i < 5; i++) Check(PadBits.Down, StatsScreen.Page.Match);
        Check(PadBits.Right, StatsScreen.Page.Series);
        Check(PadBits.A, StatsScreen.Page.Players);
        Check(PadBits.Select, StatsScreen.Page.Players);
        Check(PadBits.A, StatsScreen.Page.Card);
        Check(PadBits.A, StatsScreen.Page.Pick);
        Check(PadBits.A, StatsScreen.Page.Compare);
        Check(PadBits.B, StatsScreen.Page.Pick);
        Check(PadBits.B, StatsScreen.Page.Card);
        Check(PadBits.B, StatsScreen.Page.Players);
        DragSmoke(view, 42, 52, 42, 68);
        Check(0, StatsScreen.Page.Compare);
        Check(PadBits.B, StatsScreen.Page.Pick);
        Check(PadBits.B, StatsScreen.Page.Card);
        Check(PadBits.B, StatsScreen.Page.Players);
        Check(PadBits.Right, StatsScreen.Page.Timeline);
        screen.Update([PadBits.B, 0, 0, 0]);
        if (!parent.ReadPads) throw new InvalidOperationException("Statistics did not release input");
        parent.ReadPads = false;
        GD.Print("KUNIO SMOKE STATISTICS ok");
    }
}
