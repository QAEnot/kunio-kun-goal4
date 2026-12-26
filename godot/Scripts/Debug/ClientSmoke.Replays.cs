using System;
using System.Linq;
using Godot;
using Kunio.Client.Input;
using Kunio.Client.Loop;
using Kunio.Client.Settings;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Statistics;
using Kunio.Game.Core.Flow;
using Screens = Kunio.Client.Ui.Screens;

namespace Kunio.Client.Boot;

internal sealed partial class ClientSmoke
{
    // Only the smoke waits for preparation. Replaying a fixed kickoff alongside it must give the same RAM.
    private void KickoffSmoke()
    {
        var config = new MatchConfig(1, 0);
        var rom = KunioSession.Prg!;
        byte[] chr = KunioSession.Chr!;
        var start = MatchStarter.Start(config, rom, 0x2468);
        byte[] state = start.Ram.ToArray();
        const Kunio.Game.Core.ClassicViewRule view = Kunio.Game.Core.ClassicViewRule.Classic;
        using var match = new Video.PpuFrameSource(rom, chr, state, view) { Rules = new MatchRules(config, true) };
        var warmup = new KickoffWarmup();
        warmup.Start(rom, chr, state, view, config, null, null, new ClientSettings());
        var pads = new byte[4];
        for (int i = 0; i < KickoffWarmup.Steps; i++) { match.Step(pads); match.DropQueued(); }
        if (!System.Threading.SpinWait.SpinUntil(() => warmup.Finished, 15000) || !warmup.Succeeded)
            throw new InvalidOperationException($"Kickoff warm-up failed: {warmup.Result}");
        using var replay = new Video.PpuFrameSource(rom, chr, start.Ram, view) { Rules = new MatchRules(config, true) };
        for (int i = 0; i < KickoffWarmup.Steps; i++) { replay.Step(pads); replay.DropQueued(); }
        if (!start.Ram.SequenceEqual(state) || !match.Ram.SequenceEqual(replay.Ram))
            throw new InvalidOperationException("Warm-up changed kickoff RAM");
        var skipped = new KickoffWarmup();
        skipped.Cancel();
        skipped.Start(rom, chr, state, view, config, null, null, new ClientSettings());
        if (!System.Threading.SpinWait.SpinUntil(() => skipped.Finished, 5000) || skipped.Succeeded)
            throw new InvalidOperationException("Kickoff warm-up failed to cancel");
        GD.Print("KUNIO SMOKE KICKOFF ok");

        foreach (int fps in Ui.Screens.SettingsMenuScreen.SimulationRates)
        {
            var selected = Ui.Screens.MatchConfigs.With(config, simulationFps: fps);
            var room = new Ui.Screens.RoomSettingsScreen(ClientText.For(new ClientSettings()), selected);
            if (room.ToConfig().SimulationFps != fps) throw new InvalidOperationException("Room lost the simulation rate");
            using var field = new Video.PpuFrameSource(rom, chr, start.Ram, view) { Rules = new MatchRules(selected) };
            field.Step(pads); // Field setup includes extra PPU waits.
            field.DropQueued();
            field.Step(pads);
            if (field.Queued * fps != 60) throw new InvalidOperationException($"Unexpected frames per step at {fps} FPS: {field.Queued}");
        }
        GD.Print("KUNIO SMOKE MATCH FPS 20/30/60 ok");
        if (System.Environment.GetEnvironmentVariable("KUNIO_REPLAY_TEST") == "1") GoalReplaySmoke();
    }

    private void GoalReplaySmoke()
    {
        var rom = KunioSession.Prg!;
        var config = new MatchConfig(0, 0, halfSeconds: 600, simulationFps: 60, viewRule: Kunio.Game.Core.ClassicViewRule.Classic);
        var start = MatchStarter.Start(config, rom, 2);
        var game = start.Match(rom, MatchRules.ForNetplay(config));
        game.Facts = new();
        using var display = new Video.PpuFrameSource(rom, KunioSession.Chr!, start.Ram, config.ViewRule)
            { Rules = game.Rules, Teams = start.Teams };
        var pads = new byte[12];
        var history = new ulong[GoalReplay.Capacity];
        var rgbHistory = new ulong[history.Length];
        var palette = new Video.NesPalette(KunioSession.Palette!);
        var local = Video.HighlightSession.Local;
        if (local.Start(display, palette, 1, enabled: false) != null)
            throw new InvalidOperationException("Disabled highlights still recording");
        var clips = local.Start(display, palette, 1, enabled: true)!;
        byte[] pixels = [], rgb = new byte[display.Width * display.Height * 3];
        byte[] colours = new byte[Video.PpuFrameSource.ExtraColours];
        int frames = 0, played = 0, expected = 0;
        bool scored = false;
        for (int step = 0; step < 10000; step++)
        {
            bool pitch = !scored && game.Ram[0x59] is 1 or 2 or 6;
            bool playing = game.Replay.Playing && played < expected;
            display.LoadSnapshot(game.SaveState(), step);
            game.Step(pads);
            display.Step(pads);
            if (playing && !game.Ram.SequenceEqual(display.Ram)) throw new InvalidOperationException($"Replay RAM mismatch at {step}");
            while (display.TryTake(ref pixels, null, colours))
            {
                if (pitch)
                {
                    palette.ToRgb(pixels, rgb, display.HasExtraColours ? colours : null);
                    rgbHistory[frames % history.Length] = Kunio.Game.Core.ClassicMatch.Hash(rgb);
                    history[frames++ % history.Length] = Kunio.Game.Core.ClassicMatch.Hash(pixels);
                }
                else if (playing)
                {
                    int index = (frames - game.Replay.Length + played / GoalReplay.Slowdown) % history.Length;
                    if (Kunio.Game.Core.ClassicMatch.Hash(pixels) != history[index])
                        throw new InvalidOperationException($"Replay frame {played} differs from play at {index}");
                    played++;
                }
            }
            if (game.Facts.Any(f => f.Action == Kunio.Game.Core.MatchAction.Goal))
            {
                scored = true;
                expected = game.Replay.Length * GoalReplay.Slowdown;
            }
            if (played > 0 && !game.Replay.Playing && game.Ram[0x59] == 1) break;
        }
        if (played == 0 || played != expected || game.Ram[0x59] != 1)
            throw new InvalidOperationException($"Replay incomplete {played}/{expected}");
        GD.Print($"KUNIO SMOKE REPLAY {played} frames match play through goal, kickoff resumed");
        if (clips.Count != 1 || clips[0].Frames != expected / GoalReplay.Slowdown || clips[0].Shootout)
            throw new InvalidOperationException($"Missing regulation clip {clips.Error}");
        for (int i = 0; i < clips[0].Frames; i++)
        {
            var p = clips.Read(0, i, rgb);
            if (Kunio.Game.Core.ClassicMatch.Hash(p.Rgb) != rgbHistory[(frames - clips[0].Frames + i) % history.Length])
                throw new InvalidOperationException($"Highlight differs at frame {i}");
        }
        ShootoutHighlight(clips, palette);
        HighlightControls();
        GD.Print($"KUNIO SMOKE REPLAY highlights: {clips[0].Frames} RGB frames, corrected shootout {clips[1].Frames}, controls ok");
        local.Clear();
        if (local.Available != null) throw new InvalidOperationException("Goals survived series reset");
    }

    private static void ShootoutHighlight(SeriesHighlights clips, Video.NesPalette palette)
    {
        var rom = KunioSession.Prg!;
        var config = new MatchConfig(0, 0, overtime: false, halfSeconds: 60, goalReplays: false);
        byte[] pads = new byte[12];
        for (ushort seed = 1; seed <= 12; seed++)
        {
            var start = MatchStarter.Start(config, rom, seed);
            var game = start.Match(rom, MatchRules.ForNetplay(config));
            for (int i = 0; !game.Over && (game.Ram[0x57] & 0x20) == 0 && i < 20000; i++) game.Step(pads);
            if (game.Over || (game.Ram[0x57] & 0x20) == 0) continue;
            game.Facts = new();
            using var display = new Video.PpuFrameSource(rom, KunioSession.Chr!, game.Ram, config.ViewRule)
                { Rules = game.Rules, Teams = start.Teams };
            display.RecordGoals(clips, palette, 2, 36);
            int frames = 0;
            for (int i = 0; i < 5000 && !game.Over; i++)
            {
                byte[] before = game.SaveState();
                if (game.Ram[0x59] == 0) frames = 0;
                bool pitch = game.Ram[0x59] is 1 or 2 or 6;
                game.Step(pads);
                display.LoadSnapshot(before, i);
                display.Step(pads, i, 0);
                if (pitch) frames += display.Queued;
                display.DropQueued();
                if (!game.Facts.Any(f => f.Action == Kunio.Game.Core.MatchAction.Goal)) continue;
                display.ConfirmGoals(i);
                if (clips.Count != 1) throw new InvalidOperationException("Speculative shootout goal recorded");
                display.LoadSnapshot(before, i);
                display.StepQuietly(pads);
                display.ConfirmGoals(i + 1);
                if (clips.Count != 2 || !clips[1].Shootout || clips[1].Game != 2 ||
                    clips[1].Frames != Math.Min(frames, GoalReplay.Capacity) || display.Queued != 0)
                    throw new InvalidOperationException($"Incorrect shootout recording: {clips.Count} clips, {frames} source frames");
                return;
            }
        }
        throw new InvalidOperationException("No shootout goal reached");
    }

    private void HighlightControls()
    {
        var previous = Screens.TeamSelectView.Series;
        var last = Screens.ResultsView.Last;
        var series = Screens.TeamSelectView.Series = new Series(7);
        series.SetPick(0, 0);
        series.SetPick(1, 1);
        series.FinishGame(0);
        Screens.ResultsView.Last = (new MatchConfig(winTarget: 1), [1, 0], 0);
        var view = new Screens.ResultsView { ReadPads = false };
        _host.AddChild(view);
        try
        {
            view.ReadPads = true;
            if (!view.Screen.Pointer(120, 185, click: true)) throw new InvalidOperationException("No highlights link");
            var player = view.GetChildren().OfType<Screens.HighlightView>().Single();
            player._Process(0);
            player.Screen.Command(PadBits.A);
            player._Process(20);
            if (view.ReadPads || !player.Screen.Pointer(72, 210, click: true))
                throw new InvalidOperationException("Highlight pause or navigation failed");
            player._Process(0);
            player.Screen.Command(PadBits.B);
            if (!view.ReadPads) throw new InvalidOperationException("Highlight did not return to results");
            view.Screen.Command(PadBits.B);
            var next = (Screens.HighlightView)view.GetChild(-1);
            next._Process(0);
            next._Process(21);
            if (!view.ReadPads) throw new InvalidOperationException("Highlight did not finish automatically");
        }
        finally
        {
            _host.RemoveChild(view);
            view.QueueFree();
            Screens.TeamSelectView.Series = previous;
            Screens.ResultsView.Last = last;
        }
    }
}
