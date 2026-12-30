using Kunio.Game.Core;
using System;
using System.IO;
using System.Linq;
using Godot;
using Kunio.Client.Input;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Ppu;
using Screens = Kunio.Client.Ui.Screens;

namespace Kunio.Client.Boot;

internal sealed partial class ClientSmoke
{
    /// <summary>E20.d: the locker room's Форма (before the first half: between Игроки and В игру), the kit screen (a choice), and the match's
    /// kits: one team against itself gets two kits (the guest's second or a darkened one), different teams in default kits keep the
    /// original's colours.</summary>
    private void KitSmoke()
    {
        Kunio.Game.Core.Flow.MatchConfig? saved = KunioSession.Config;
        string[] names = (string[])MatchKitChoice.Names.Clone();
        var picks = ((int, Kunio.Game.Presentation.Modern.KitPick)?[])MatchKitChoice.Picks.Clone();
        var config = new Kunio.Game.Core.Flow.MatchConfig(1, 0, team0: 0, team1: 0, allowSameTeam: true);
        KunioSession.Config = config;
        MatchKitChoice.Reset();
        MatchKitChoice.ClearPicks();
        Kunio.Client.Ui.Screens.KitView.Team = 0;
        Kunio.Client.Ui.Screens.KitView.Pad = 0;
        Kunio.Client.Ui.Screens.KitView.Save = false;                       // the smoke leaves the settings file alone
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.KitView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.KitView>();
        view.ReadPads = false;
        var humans = new Kunio.Game.Core.Flow.MatchConfig(1, 1, team0: 0, team1: 0, allowSameTeam: true);
        KunioSession.Config = humans;                                       // E20.g: two humans, so the opponent stays put
        _host.AddChild(view);
        KunioSession.Config = config;
        try
        {
            var locker = new Kunio.Client.Ui.Screens.LockerRoomScreen(Kunio.Game.Content.Text.Strings.Create("ru"), 1, 0);
            locker.Enabled.Add(Kunio.Client.Ui.Screens.LockerRoomScreen.Item.Kit);
            var pads = new byte[4];
            var items = new System.Collections.Generic.List<Kunio.Client.Ui.Screens.LockerRoomScreen.Item>();
            locker.Chosen += items.Add;
            void TapLocker(byte bits) { pads[0] = bits; locker.Update(pads); pads[0] = 0; locker.Update(pads); }
            TapLocker(PadBits.Up); bool up = locker.Cursor == 7;                 // В игру -> Форма
            TapLocker(PadBits.Up); bool players = locker.Cursor == 1;            // -> Игроки
            TapLocker(PadBits.Down); TapLocker(PadBits.Right); bool stats = locker.Cursor == 5;   // -> Форма -> Характ—ки
            TapLocker(PadBits.Left); TapLocker(PadBits.A);
            bool chosen = locker.Cursor == 7 && items.Count == 1 && items[0] == Kunio.Client.Ui.Screens.LockerRoomScreen.Item.Kit;
            var plain = new Kunio.Client.Ui.Screens.LockerRoomScreen(Kunio.Game.Content.Text.Strings.Create("ru"), 2, 0);
            pads[0] = PadBits.Up; plain.Update(pads); pads[0] = 0; plain.Update(pads);
            bool original = plain.Cursor == 1;                                  // without Форма: 05:90D2, В игру -> Игроки

            // E20.j: Left/Right step the item's colour (with a wrap), Up/Down the items; each change is the match's pick at once.
            var s = (Kunio.Client.Ui.Screens.KitScreen)view.Screen;
            Kunio.Game.Presentation.Modern.KitPick before = s.Pick;
            Kunio.Game.Presentation.Modern.KitPick? changed = null;
            bool closed = false;
            s.Changed += k => changed = k;
            s.Closed += () => closed = true;
            DragSmoke(view, 190, 43, 190, 83);
            if (changed != s.Pick || s.Item != 2) throw new InvalidOperationException("Kit drag");
            DragSmoke(view, 190, 83, 190, 43);
            if (before != s.Pick || s.Item != 0) throw new InvalidOperationException("Kit drag back");
            void Tap(byte bits) { pads[0] = bits; s.Update(pads); pads[0] = 0; s.Update(pads); }
            static byte Step(byte kit, int shirt, int shorts) => Kunio.Game.Presentation.Modern.KitPick.Of(
                Kunio.Game.Presentation.Modern.KitPick.Shirt(kit) + shirt, Kunio.Game.Presentation.Modern.KitPick.Shorts(kit) + shorts);
            Tap(PadBits.Right);
            bool shirtStep = s.Pick.Field == Step(before.Field, 1, 0);
            Tap(PadBits.Up);
            bool wrap = s.Item == Kunio.Client.Ui.Screens.KitScreen.BackItem;
            Tap(PadBits.Down); Tap(PadBits.Down); Tap(PadBits.Left);            // Шорты, one back
            bool shortsStep = s.Pick.Field == Step(before.Field, 1, -1);
            Tap(PadBits.Down); Tap(PadBits.Down); Tap(PadBits.Right);           // Полоски вратаря
            bool keeperStep = s.Pick.Keeper == Step(before.Keeper, 0, 1);
            bool kit = changed == s.Pick && (KunioSession.SpriteImage == null || MatchKitChoice.Picks[0]?.Pick == s.Pick);
            bool clash = true;
            if (KunioSession.SpriteImage != null)
            {
                Tap(PadBits.Up); Tap(PadBits.Up); Tap(PadBits.Up);              // Футболка
                for (int i = 0; i < 16 && !s.Clash; i++) Tap(PadBits.Right);
                // E20.g: the clash refuses the start; a computer opponent would take another kit instead.
                clash = s.Clash && MatchKitChoice.Clash(humans) && MatchKitChoice.Avoid(config, 0, 7) && !MatchKitChoice.Clash(config);
            }
            view.Redraw();
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e20j-kit.png")); }
            Tap(PadBits.A); bool stays = !closed;                                // A on an item changes nothing
            Tap(PadBits.B); closed = closed && stays;
            if (!shirtStep || !wrap || !shortsStep || !keeperStep || !kit || !clash || !closed)
                throw new InvalidOperationException($"kit menu: shirt={shirtStep} wrap={wrap} shorts={shortsStep} keeper={keeperStep} kit={kit} clash={clash} closed={closed} {before} -> {s.Pick}");
            string menu = $"{before} -> {s.Pick}";

            byte[] system = KunioSession.Palette!;
            MatchKitChoice.Reset();
            MatchKitChoice.ClearPicks();
            Kunio.Game.Presentation.Modern.MatchKits same = MatchKitChoice.Build(config, KunioSession.Content, KunioSession.Prg!, system);
            (byte, byte, byte) shirt0 = MatchKitChoice.Rgb(same.For(0, false), Kunio.Game.Presentation.Modern.KitRole.Shirt, 0, KunioSession.Prg!, system);
            (byte, byte, byte) shirt1 = MatchKitChoice.Rgb(same.For(1, false), Kunio.Game.Presentation.Modern.KitRole.Shirt, 0, KunioSession.Prg!, system);
            bool sides = !shirt0.Equals(shirt1);
            var other = new Kunio.Game.Core.Flow.MatchConfig(1, 0, team0: 0, team1: 3);
            bool kept;
            if (KunioSession.SpriteImage is { } image)
            {
                // E20.h: the human side wears its pick, the computer side a random one that does not clash.
                var pick = new Kunio.Game.Presentation.Modern.KitPick(0x5B, 0x11);
                MatchKitChoice.Picks[0] = (0, pick);
                MatchKitChoice.Picks[1] = null;
                Kunio.Game.Presentation.Modern.MatchKits apart = MatchKitChoice.Build(other, KunioSession.Content, KunioSession.Prg!, system);
                Kunio.Game.Presentation.Modern.KitPick? cpu = MatchKitChoice.Picks[1]?.Pick;
                kept = SameKit(apart.For(0, false), Kunio.Game.Presentation.Modern.KitPick.ToKit(image, 0x5B))
                    && SameKit(apart.For(0, true), Kunio.Game.Presentation.Modern.KitPick.ToKit(image, 0x11))
                    && cpu is { } c && !Kunio.Game.Presentation.Modern.KitPick.Clashes(image, c, pick)
                    && SameKit(apart.For(1, false), Kunio.Game.Presentation.Modern.KitPick.ToKit(image, c.Field));
            }
            else
            {
                Kunio.Game.Presentation.Modern.MatchKits apart = MatchKitChoice.Build(other, KunioSession.Content, KunioSession.Prg!, system);
                kept = apart.Name(1) == "" && SameKit(apart.For(1, false), MatchKitChoice.KitOf(KunioSession.Content, 3, false, ""));
            }
            if (!up || !players || !stats || !chosen || !original || !sides || !kept)
                throw new InvalidOperationException($"kit: up={up} players={players} stats={stats} chosen={chosen} original={original} sides={sides} kept={kept}");
            GD.Print($"KUNIO SMOKE KIT ok: menu {menu}; same team: {MatchKitChoice.Describe(same, config, KunioSession.Prg!, system)}");
        }
        finally
        {
            _host.RemoveChild(view);
            view.QueueFree();
            KunioSession.Config = saved;
            names.CopyTo(MatchKitChoice.Names, 0);
            picks.CopyTo(MatchKitChoice.Picks, 0);
            Kunio.Client.Ui.Screens.KitView.Save = true;
        }
    }

    private static bool SameKit(Kunio.Game.Presentation.Modern.Kit a, Kunio.Game.Presentation.Modern.Kit b)
    {
        for (int r = 0; r < Kunio.Game.Presentation.Modern.Kit.Roles; r++)
            if (!a[(Kunio.Game.Presentation.Modern.KitRole)r].Equals(b[(Kunio.Game.Presentation.Modern.KitRole)r])) return false;
        return true;
    }

    /// <summary>E14.n: a match of the new menus with a human captain holds at half time; the locker room's line-ups go into it and the second
    /// half plays (the rendered frame source, as the match scene runs it).</summary>
    private static void HalfTimeSmoke()
    {
        var config = new Kunio.Game.Core.Flow.MatchConfig(0, 1, hostTeam: 1, team0: 0, team1: 3);
        var start = Kunio.Game.Core.Flow.MatchStarter.Start(config, KunioSession.Prg!, 0x2468);
        using var match = new Kunio.Client.Video.PpuFrameSource(KunioSession.Prg!, KunioSession.Chr!, start.Ram, Kunio.Game.Core.ClassicViewRule.Wide)
        {
            Rules = new Kunio.Game.Core.Flow.MatchRules(config, Kunio.Client.Ui.Screens.LockerRoomView.Captains(config).Count > 0),
        };
        var pads = new byte[4];
        int steps = 0;
        for (; !match.BreakHeld && steps < 20000; steps++)
        {
            pads[0] = pads[1] = (byte)(steps % 40 == 0 ? PadBits.A : 0);
            match.Step(pads);
            match.DropQueued();
        }
        bool held = match.BreakHeld && match.ReadState() is { Screen: 2, Subscreen: 4, HalfIndex: 1 };
        // Team 1, the host, plays on the left: its captain is on pad 0, side 0; team 0 is the computer's.
        var lineup = new Kunio.Game.Core.Flow.TeamLineup(Kunio.Game.Core.Flow.Formation.F122, new byte[] { 0, 1, 2, 3, 5, 4 },
            config.Lineup(1).Controllers, config.Lineup(1).Captain);
        config = Kunio.Client.Ui.Screens.MatchConfigs.With(config, lineup1: lineup);
        Kunio.Client.Ui.Screens.LockerRoomView.EndBreak(match, config);
        // Read at once: during play the original's team logic switches some teams' formation itself (03:A2xx, $0530 bits 0-1).
        var resumed = match.ReadState();
        bool formation = resumed.Team(0).Formation == Kunio.Game.Core.Flow.Formation.F122 && resumed.Screen == 0 && !match.BreakHeld;
        for (int s = 0; s < 400; s++) { match.Step(pads); match.DropQueued(); }
        var sample = match.ReadState();
        int first = Kunio.Game.Core.Flow.Teams.FirstCharacter(3);
        bool written = formation && sample.RosterIndex(8) == first + 5 && sample.RosterIndex(10) == first + 4;
        if (!held || !written) throw new InvalidOperationException($"half time: held={held} after {steps} steps, written={written}: " +
                $"{(byte)sample.Team(0).Formation:X2} {(byte)sample.Team(1).Formation:X2} {string.Join(" ", Roster(sample))}, {config.Lineup(1).Formation} {string.Join(",", config.Lineup(1).Characters.ToArray())}");
        static string[] Roster(ClassicMatchState image)
        {
            var names = new string[ClassicFieldState.PlayerCount];
            for (int i = 0; i < names.Length; i++) names[i] = image.RosterIndex(i).ToString("X2");
            return names;
        }
        GD.Print($"KUNIO SMOKE HALF TIME ok: held after {steps} steps, second half {sample.Screen:X2}/{sample.Subscreen:X2}");
    }
}
