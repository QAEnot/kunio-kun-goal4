using Kunio.Game.Core;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Kunio.Client.Input;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Screens = Kunio.Client.Ui.Screens;

namespace Kunio.Client.Boot;

internal sealed partial class ClientSmoke
{
    // Unlike --smoke-pack this exercises the real cold boot, including the asynchronous pack load.
    internal async void CheckMenuAudio(BootMenuScreen menu)
    {
        var tree = _host.GetTree();
        try
        {
            async Task Wait(Func<bool> ready, string phase)
            {
                ulong end = Time.GetTicksMsec() + 30000;
                do
                {
                    await _host.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                    if (Time.GetTicksMsec() > end) throw new InvalidOperationException($"timeout at {phase}");
                } while (!ready());
            }
            await Wait(() => !_host.Loading, "pack");
            if (KunioSession.Prg == null) throw new InvalidOperationException("No pack loaded");
            if (_host.Intro is { } intro)
            {
                if (tree.Root.GetNodeOrNull<Audio.MenuMusic>("MenuMusic") != null)
                    throw new InvalidOperationException("Menu audio started under the silent logo");
                await Wait(() => intro.Screen is Ui.Screens.IntroScreen { Frame: >= 210 }, "story");
            }
            var player = tree.Root.GetNodeOrNull<Audio.MenuMusic>("MenuMusic");
            if (player?.Mixer == null) throw new InvalidOperationException("Cold boot has no active menu mixer");
            await Wait(() => player.Frames >= 60, "title audio");
            if (player.ActiveTune != Audio.MenuMusic.Title || player.GetNode<Audio.ApuPlayer>("Audio").Peak <= 0.001f)
                throw new InvalidOperationException($"Silent or unexpected title cue {player.Current}");
            bool desktop = DisplayServer.GetName() != "headless";
            float PeakDb() => AudioServer.GetBusPeakVolumeLeftDb(0, 0);
            if (desktop) await Wait(() => PeakDb() > -70, "title output");
            float titleDb = desktop ? PeakDb() : -100;
            if (_host.Intro is { } story)
            {
                story.Screen.Update([PadBits.Start, 0, 0, 0]);
                story.Screen.Update(new byte[4]);
                await Wait(() => _host.Intro == null, "title");
            }
            void Tap(byte button, byte expected)
            {
                menu.Update([button, 0, 0, 0]);
                menu.Update(new byte[4]);
                if (player.Current != expected || player != Audio.MenuMusic.Get(_host))
                    throw new InvalidOperationException($"Menu cue {player.Current}, expected {expected}");
            }
            if (player.Current != Audio.MenuMusic.Title) throw new InvalidOperationException("Title handoff");
            Tap(PadBits.A, Audio.MenuMusic.Menu);
            long start = player.Frames;
            await Wait(() => player.Frames >= start + 90, "game menu");
            if (player.ActiveTune != Audio.MenuMusic.Menu) throw new InvalidOperationException("Menu driver is silent");
            if (desktop) await Wait(() => PeakDb() > -70, "game menu output");
            if (desktop) GD.Print($"KUNIO SMOKE MENU BUS title={titleDb:F1} game={PeakDb():F1} dB");
            Tap(PadBits.B, Audio.MenuMusic.Title);
            Audio.MenuMusic.Want(_host, Audio.MenuMusic.Results);
            await Wait(() => player.ActiveTune == 9, "scoreboard");
            GD.Print($"KUNIO SMOKE MENU AUDIO ok, title/game/title/score, frames={player.Frames}, peak={player.GetNode<Audio.ApuPlayer>("Audio").Peak}");
            tree.Quit();
        }
        catch (Exception ex) { GD.PrintErr($"KUNIO SMOKE MENU AUDIO FAILED {ex}"); tree.Quit(1); }
    }

    /// <summary>E14.h.5: the locker room's music list: the cursor plays its row, A takes it as the match's tune; the T358 rows need the
    /// pack's sound image; the preview runs the driver with it.</summary>
    private void MusicSmoke()
    {
        NetworkFieldMusicSmoke();
        string track = Ui.Screens.LockerRoomView.Track;
        byte saved = Kunio.Client.Ui.Screens.LockerRoomView.Music;
        Kunio.Client.Ui.Screens.LockerRoomView.Music = 0;
        Kunio.Client.Ui.Screens.MusicView.Pad = 0;
        var view = GD.Load<PackedScene>(Kunio.Client.Ui.Screens.MusicView.ScenePath).Instantiate<Kunio.Client.Ui.Screens.MusicView>();
        view.ReadPads = false;
        _host.AddChild(view);
        try
        {
            var s = (Kunio.Client.Ui.Screens.MusicScreen)view.Screen;
            var pads = new byte[4];
            var played = new System.Collections.Generic.List<byte>();
            s.Preview += song => played.Add(song?.Tune ?? 2);
            void Tap(int pad, byte bits) { pads[pad] = bits; s.Update(pads); pads[pad] = 0; s.Update(pads); }
            bool t358 = KunioSession.SoundImage != null;
            bool first = s.Row == 0;                                            // E18.n: Рандом, as the hack's $05CA
            Tap(1, PadBits.Down);                                               // not the captain
            Tap(0, PadBits.Right); // original category
            Tap(0, PadBits.Down);
            Tap(0, PadBits.Down);
            Tap(0, PadBits.Up);
            bool moves = played.SequenceEqual(new byte[] { 4, 6, 3, 6 });
            long before = view.Player.Frames;
            for (int i = 0; i < 30; i++) view.Player._Process(1 / 60.0);
            bool preview = view.Player.Frames - before >= 25 && view.Player.Current == played[^1];
            view.Redraw();
            string? shots = System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS");
            if (shots != null) { Directory.CreateDirectory(shots); view.SavePng(Path.Combine(shots, "e14h5-music.png")); }
            int chosen = -1;
            s.Chosen += song => chosen = song.Tune;
            Tap(0, PadBits.A);
            if (!first || !moves || !preview || chosen != 6)
                throw new InvalidOperationException($"music: first={first} moves={moves} ({string.Join(",", played)}) preview={preview} chosen={chosen}");
            GD.Print($"KUNIO SMOKE MUSIC ok (T358 tunes {(t358 ? "available" : "not in the pack")})");
        }
        finally
        {
            _host.RemoveChild(view);
            view.QueueFree();
            Kunio.Client.Ui.Screens.LockerRoomView.Music = saved;
            Ui.Screens.LockerRoomView.Track = track;
        }
    }

    // E42.c.1: actually step through the online kickoff. A menu preview alone missed the crash.
    private static void NetworkFieldMusicSmoke()
    {
        var config = new MatchConfig(1, 0);
        var start = MatchStarter.Start(config, KunioSession.Prg!, 25376);
        var state = start.Ram.ToArray();
        foreach (byte tune in T358Music.List.Skip(1))
        {
            new ClassicMatchEditor(state).SetFieldTune(tune);
            CheckFieldTune(config, state, tune);
        }
        GD.Print("KUNIO SMOKE NET MUSIC all field tunes ok");
    }

    private static void CheckFieldTune(MatchConfig config, byte[] state, byte tune)
    {
        using var field = new Video.PpuFrameSource(KunioSession.Prg!, KunioSession.Chr!, state)
            { Rules = MatchRules.ForNetplay(config) };
        field.ObserveAudio();
        field.Step(new byte[4]);
        var commands = new List<int>();
        field.DropQueued(commands);
        int request = Audio.SoundMix.Request(tune > 0x50 ? (byte)4 : tune, true, tune);
        if (!commands.Contains(request)) throw new InvalidOperationException($"Missing network field music {tune}");
        using var fallback = new Audio.SoundMix(KunioSession.Prg!, null, _ => 0);
        fallback.Apply(request);
        if (tune <= 0x50 || KunioSession.SoundImage is not { } image) return;
        using var local = new Audio.SoundMix(KunioSession.Prg!, image, _ => 0);
        local.Apply(request);
        var samples = new float[800];
        for (int i = 0; i < 30; i++)
        {
            local.Render(samples);
            if (samples.Any(sample => Math.Abs(sample) > 0.001f)) return;
        }
        throw new InvalidOperationException($"Silent extended network field music {tune}");
    }
}
