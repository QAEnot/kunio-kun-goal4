using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Video;
using Kunio.Game.Audio;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Audio;

internal static class StadiumSoundSmoke
{
    internal static void Check()
    {
        static StadiumSynth.Reaction? Cue(params MatchFact[] facts) => PpuFrameSource.CrowdCue(facts);
        if (Cue(new MatchFact(MatchAction.Pass, 2), new MatchFact(MatchAction.Contact, 1)) != null ||
            Cue(new MatchFact(MatchAction.Shot, 2)) != StadiumSynth.Reaction.Shot ||
            Cue(new MatchFact(MatchAction.Contact, 1, threatensGoal: true)) != StadiumSynth.Reaction.Save ||
            Cue(new MatchFact(MatchAction.Frame, 2)) != StadiumSynth.Reaction.Post ||
            Cue(new MatchFact(MatchAction.Shot, 2), new MatchFact(MatchAction.Goal, 2), new MatchFact(MatchAction.Frame, 2))
                != StadiumSynth.Reaction.Goal) throw new InvalidOperationException("Stadium cue priority");

        var config = new MatchConfig(1, 0);
        var rom = KunioSession.Prg!;
        using var field = new PpuFrameSource(rom, KunioSession.Chr!, MatchStarter.Start(config, rom, 0x2468).Ram.ToArray())
            { Rules = new MatchRules(config), Sound = KunioSession.SoundImage };
        using var mix = new SoundMix(rom, KunioSession.SoundImage, _ => 0);
        var drum = new StadiumObject(StadiumObjectKind.Drum, true, 0, 0, 32, 32, 2, 3) { Effect = new() };
        field.UseDesign(new StadiumFile { Objects = [drum], Ambience = new(true, 0, 0, 60) });
        field.ObserveAudio(mix);
        var commands = new List<int>();
        var pads = new byte[4];
        for (int i = 0; i < 10; i++) { field.Step(pads); field.DropQueued(commands); }
        if (!commands.Contains(SoundMix.Strike)) throw new InvalidOperationException("No drum hits queued");
        commands.Clear();
        field.StepQuietly(pads);
        field.DropQueued(commands);
        if (commands.Count != 0) throw new InvalidOperationException("Crowd leaked into quiet replay");

        var pcm = new float[800];
        mix.Apply(SoundMix.Strike);
        mix.Render(pcm);
        if (!pcm.Any(v => Math.Abs(v) > 0.001f)) throw new InvalidOperationException("Missing drum audio");
        Array.Fill(pcm, 0.5f); // a stale APU note when rollback skipped the stop request
        mix.Apply(SoundMix.Paused);
        mix.Render(pcm);
        if (pcm.Any(v => v != 0)) throw new InvalidOperationException("Paused stadium");
        mix.Apply(SoundMix.Running);
        mix.Render(pcm);
        if (!pcm.Any(v => Math.Abs(v) > 0.001f)) throw new InvalidOperationException("Stadium did not resume");
        Array.Clear(pcm);
        int volume = Soundtrack.Preferences.Stands;
        try
        {
            Soundtrack.Preferences.Stands = 0;
            mix.Render(pcm);
            if (pcm.Any(v => v != 0)) throw new InvalidOperationException("Muted stadium");
        }
        finally { Soundtrack.Preferences.Stands = volume; }
        // A remote Start was replayed quietly. The next displayed step must carry
        // pause state without any crowd, music request or repeated Start press.
        using var remote = new PpuFrameSource(rom, KunioSession.Chr!, MatchStarter.Start(config, rom, 0x2468).Ram.ToArray())
            { Rules = MatchRules.ForNetplay(config) };
        remote.ObserveAudio(mix);
        for (int i = 0; i < 160 && new ClassicMatchState(remote.Ram).Subscreen != 2; i++)
        {
            pads[0] = (byte)(i % 2 == 0 ? 0x80 : 0);
            remote.StepQuietly(pads);
        }
        pads[0] = 0x10;
        remote.StepQuietly(pads);
        pads[0] = 0;
        remote.Step(pads);
        remote.DropQueued(commands);
        if (!commands.Contains(SoundMix.Paused)) throw new InvalidOperationException("Lost remote pause");
        foreach (int word in commands) if (word < 0) mix.Apply(word);
        Array.Fill(pcm, 0.5f);
        mix.Render(pcm);
        if (pcm.Any(v => v != 0)) throw new InvalidOperationException("Remote pause note");
        mix.Apply(SoundMix.Request(0x2D, false, 0));
        bool whistle = false;
        for (int i = 0; i < 120; i++)
        {
            mix.Render(pcm);
            whistle |= pcm.Any(v => Math.Abs(v) > 0.001f);
        }
        if (pcm.Any(v => v != 0) || !whistle && Soundtrack.Preferences.Effects > 0)
            throw new InvalidOperationException("Pause whistle must play and end");
        GD.Print("KUNIO SMOKE AMBIENCE event priority, match percussion, pause, volume and quiet resimulation OK");
    }
}
