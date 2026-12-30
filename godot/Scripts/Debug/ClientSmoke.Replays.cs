using Kunio.Game.Core;
using System;
using System.Linq;
using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Input;
using Kunio.Client.Loop;
using Kunio.Client.Settings;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Statistics;
using Kunio.Game.Core.Flow;
using MatchAction = Kunio.Game.Core.MatchAction;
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

        // The simulation still has to read all rates from older matches.
        foreach (int fps in new[] { 20, 30, 60 })
        {
            var selected = Ui.Screens.MatchConfigs.With(config, simulationFps: fps);
            foreach (string language in new[] { "ru", "en" })
            {
                var text = ClientText.For(new ClientSettings { Language = language });
                var room = new Screens.RoomSettingsScreen(text, selected);
                if (room.ToConfig().SimulationFps != fps || room.RateRow.X + room.RateRow.Width > 256)
                    throw new InvalidOperationException($"Room lost or clipped the rate {fps} in {language}");
                room.RateRow.Step(1);
                if (room.RateRow.Values.Count != 2 || room.ToConfig().SimulationFps != (fps == 20 ? 30 : 20))
                    throw new InvalidOperationException("Room offered a legacy speed.");
                room.RateRow.Step(-1);
                if (room.ToConfig().SimulationFps != (fps == 20 ? 20 : 30))
                    throw new InvalidOperationException("Room did not cycle between the two playable speeds.");
            }
            using var field = new Video.PpuFrameSource(rom, chr, start.Ram, view) { Rules = new MatchRules(selected) };
            field.Step(pads); // Field setup includes extra PPU waits.
            field.DropQueued();
            field.Step(pads);
            if (field.Queued * fps != 60) throw new InvalidOperationException($"Unexpected frames per step at {fps} FPS: {field.Queued}");
        }
        GD.Print("KUNIO SMOKE MATCH FPS 20/30/60 ok");
        if (System.Environment.GetEnvironmentVariable("KUNIO_ROLLBACK_PROFILE") == "1")
            Kunio.Client.Debug.RollbackProfile.Run(rom, chr);
        if (System.Environment.GetEnvironmentVariable("KUNIO_REPLAY_TEST") == "1")
        {
            ReplayLevels(0x0C);
            ReplayLevels(MenuMusic.Results);
            GD.Print("KUNIO SMOKE REPLAY goal and highlight levels 25%, restored to 100%");
            GoalReplaySmoke(5, 4);
            GoalReplaySmoke(2, 3);
            GoalReplaySmoke(GoalReplay.LastShot, 2);
            GoalReplaySmoke(GoalReplay.LastShot, 1, fps: 20, seed: 7, highlights: false);
        }
    }

    private static void ReplayLevels(byte cue)
    {
        var rom = KunioSession.Prg!;
        using var normal = new SoundMix(rom, KunioSession.SoundImage, _ => 0);
        using var quiet = new SoundMix(rom, KunioSession.SoundImage, _ => 0);
        int request = SoundMix.Request(cue, true, 0, goalReplays: true);
        normal.Apply(request);
        quiet.Apply(request);
        var a = new float[800];
        var b = new float[800];
        bool audible = false;
        for (int frame = 0; frame < 60; frame++)
        {
            quiet.BackgroundMusic = frame < 40;
            normal.Render(a);
            quiet.Render(b);
            if (frame < 12 || frame >= 40 && frame < 52) continue;
            float expected = frame < 40 ? SoundMix.BackgroundLevel : 1;
            for (int i = 0; i < a.Length; i++)
            {
                if (frame < 40 && Math.Abs(a[i]) > 0.00001f) audible = true;
                if (Math.Abs(b[i] - a[i] * expected) > 0.00001f)
                    throw new InvalidOperationException($"Unexpected replay mix at cue {cue}, frame {frame}");
            }
        }
        if (!audible && Soundtrack.Preferences.Music > 0) throw new InvalidOperationException($"Silent replay cue {cue}");
    }

    private void GoalReplaySmoke(int seconds, int slowdown, int fps = 60, ushort seed = 2, bool highlights = true)
    {
        bool lastShot = seconds == GoalReplay.LastShot;
        var rom = KunioSession.Prg!;
        var config = new MatchConfig(0, 0, halfSeconds: 600, simulationFps: fps, viewRule: Kunio.Game.Core.ClassicViewRule.Classic,
            replaySeconds: seconds, replaySlowdown: slowdown);
        var start = MatchStarter.Start(config, rom, seed);
        var game = start.Match(rom, highlights ? MatchRules.ForCpuReplay(config) : new MatchRules(config));
        var image = new ClassicMatchState(game.Ram);
        game.Facts = new();
        using var display = new Video.PpuFrameSource(rom, KunioSession.Chr!, start.Ram, config.ViewRule)
            { Rules = game.Rules, Teams = start.Teams };
        var pads = new byte[12];
        var history = new System.Collections.Generic.List<ulong>();
        var writes = new System.Collections.Generic.List<int>();
        using var mix = new SoundMix(rom, KunioSession.SoundImage, _ => 0);
        display.ObserveAudio(mix);
        var samples = new float[800];
        var rgbHistory = new ulong[GoalReplay.Capacity];
        var palette = new Video.NesPalette(KunioSession.Palette!);
        var local = Video.HighlightSession.Local;
        if (local.Start(display, palette, 1, enabled: false) != null)
            throw new InvalidOperationException("Disabled highlights still recording");
        var clips = local.Start(display, palette, 1, enabled: highlights, rollbackFrames: lastShot ? 36 : 0);
        byte[] pixels = [], rgb = new byte[display.Width * display.Height * 3];
        byte[] colours = new byte[Video.PpuFrameSource.ExtraColours];
        int frames = 0, played = 0, expected = 0, kick = -1;
        bool scored = false;
        for (int step = 0; step < 10000; step++)
        {
            bool pitch = !scored && image.Subscreen is 1 or 2 or 6;
            bool playing = game.Replay.Playing && played < expected;
            bool celebration = scored && image.Subscreen == 3;
            byte[] before = game.SaveState();
            display.LoadSnapshot(before, step);
            game.Step(pads);
            if (pitch && game.Facts.Any(f => f.Action is MatchAction.Shot or MatchAction.PassShot or MatchAction.Pass))
            {
                kick = frames;
                if (lastShot && highlights)
                {
                    // Replace a predicted kick before sampling the corrected picture.
                    display.StepQuietly(pads);
                    display.LoadSnapshot(before, step);
                }
            }
            display.Step(pads);
            if (playing && !game.Ram.SequenceEqual(display.Ram)) throw new InvalidOperationException($"Replay RAM mismatch at {step}");
            while (display.TryTake(ref pixels, writes, colours))
            {
                foreach (int word in writes)
                    if (word < 0) mix.Apply(word);
                mix.Render(samples);
                if (mix.BackgroundMusic != playing || playing && played >= 12 && mix.MusicLevel != SoundMix.BackgroundLevel)
                    throw new InvalidOperationException($"Unexpected replay music level at {step}/{played}");
                if (pitch)
                {
                    palette.ToRgb(pixels, rgb, display.HasExtraColours ? colours : null);
                    rgbHistory[frames++ % rgbHistory.Length] = Kunio.Game.Core.ClassicMatch.Hash(rgb);
                    history.Add(Kunio.Game.Core.ClassicMatch.Hash(pixels));
                }
                else if (lastShot && celebration && (image.FadeFlags & 0x40) == 0)
                    history.Add(Kunio.Game.Core.ClassicMatch.Hash(pixels));
                else if (playing)
                {
                    int index = (lastShot ? Math.Max(0, kick - 60) : frames - seconds * 60) + played / slowdown;
                    if (Kunio.Game.Core.ClassicMatch.Hash(pixels) != history[index])
                        throw new InvalidOperationException($"Replay frame {played} differs from play at {index}");
                    played++;
                }
            }
            if (game.Facts.Any(f => f.Action == MatchAction.Goal))
            {
                scored = true;
                if (lastShot && highlights)
                {
                    // Replace a predicted goal. Both archives must keep the corrected pictures.
                    display.LoadSnapshot(before, step);
                    display.StepQuietly(pads);
                }
            }
            if (lastShot && highlights) display.ConfirmGoals(step);
            if (!playing && game.Replay.Playing)
            {
                if (lastShot && kick < 0) throw new InvalidOperationException("Missing scoring kick");
                expected = (lastShot ? history.Count - Math.Max(0, kick - 60) : seconds * 60) * slowdown;
            }
            if (played > 0 && !game.Replay.Playing && image.Subscreen == 1) break;
        }
        if (played == 0 || played != expected || image.Subscreen != 1)
            throw new InvalidOperationException($"Replay incomplete {played}/{expected}");
        for (int i = 0; i < 12; i++) mix.Render(samples);
        if (mix.MusicLevel != 1) throw new InvalidOperationException("Kickoff music still attenuated");
        GD.Print($"KUNIO SMOKE REPLAY {played} frames match play, last shot={lastShot}, kick at {kick}, kickoff resumed");
        if (!highlights)
        {
            if (clips != null || kick < 60 || history.Count - (kick - 60) <= GoalReplay.Capacity)
                throw new InvalidOperationException("Expected a standalone replay longer than five seconds with a full lead-in");
            return;
        }
        if (clips == null || clips.Count != 1 || clips[0].Frames != GoalReplay.Capacity || clips[0].Shootout)
            throw new InvalidOperationException($"Missing regulation clip {clips?.Error}");
        for (int i = 0; i < clips[0].Frames; i++)
        {
            var p = clips.Read(0, i, rgb);
            if (Kunio.Game.Core.ClassicMatch.Hash(p.Rgb) != rgbHistory[(frames - clips[0].Frames + i) % rgbHistory.Length])
                throw new InvalidOperationException($"Highlight differs at frame {i}");
        }
        if (seconds != 2)
        {
            local.Clear();
            return;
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
            var game = start.Match(rom, MatchRules.ForCpuReplay(config));
            var image = new ClassicMatchState(game.Ram);
            for (int i = 0; !game.Over && !image.Shootout && i < 20000; i++) game.Step(pads);
            if (game.Over || !image.Shootout) continue;
            game.Facts = new();
            using var display = new Video.PpuFrameSource(rom, KunioSession.Chr!, game.Ram, config.ViewRule)
                { Rules = game.Rules, Teams = start.Teams };
            display.RecordGoals(clips, palette, 2, 36);
            int frames = 0;
            for (int i = 0; i < 5000 && !game.Over; i++)
            {
                byte[] before = game.SaveState();
                if (image.Subscreen == 0) frames = 0;
                bool pitch = image.Subscreen is 1 or 2 or 6;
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
            var mixer = MenuMusic.Get(view).Mixer;
            if (mixer?.BackgroundMusic != true) throw new InvalidOperationException("Highlights music at full volume");
            player._Process(0);
            player.Screen.Command(PadBits.A);
            player._Process(20);
            if (view.ReadPads || !player.Screen.Pointer(72, 210, click: true))
                throw new InvalidOperationException("Highlight pause or navigation failed");
            player._Process(0);
            player.Screen.Command(PadBits.B);
            if (!view.ReadPads || mixer.BackgroundMusic) throw new InvalidOperationException("Highlight did not return to results");
            view.Screen.Command(PadBits.B);
            var next = (Screens.HighlightView)view.GetChild(-1);
            next._Process(0);
            next._Process(21);
            if (!view.ReadPads || mixer.BackgroundMusic) throw new InvalidOperationException("Highlight did not finish automatically");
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
