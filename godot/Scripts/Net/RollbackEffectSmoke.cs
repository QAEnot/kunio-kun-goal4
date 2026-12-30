using System;
using System.Collections.Generic;
using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Boot;
using Kunio.Client.Video;
using Kunio.Game.Audio;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client.Rollback;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;

namespace Kunio.Client.Net;

// Exercise both output paths with the same kickoff. Only the arrival time of player one's B changes.
internal static class RollbackEffectSmoke
{
    private const int Press = 10, Effect = 17, Correction = 22;
    private const byte Kick = 0x29;

    internal static void Check()
    {
        CheckCommandSnapshot();
        CheckScheduling();
        EffectScheduleSmoke.Check();
        CheckMixer();
        OverlapEffectSmoke.Check(EffectsOnly);
        EffectHistorySmoke.Check(EffectsOnly);
        ulong onTime = Run(late: false);
        if (Run(late: true) != onTime) throw new InvalidOperationException("Kickoff rollback changed match state.");
        if (Run(late: true, shifted: true) != Run(late: false, shifted: true))
            throw new InvalidOperationException("Shifted kickoff changed match state.");
        if (AfterRequest(true, out var actual) != AfterRequest(false, out var reference) ||
            !actual.AsSpan().SequenceEqual(reference))
            throw new InvalidOperationException("Rollback after matching requests changed match state or output.");
        GD.Print("KUNIO SMOKE SFX kickoff rollback matched, separate tail recovered once, no duplicate on shifts");
    }

    // A late command rewinds to the original snapshot, but the picture must start after the command.
    private static void CheckCommandSnapshot()
    {
        var config = new MatchConfig(6, 6);
        var tap = new TappedNetMatch(ClassicNetMatch.Create(KunioSession.Prg!, config, 0x2468));
        tap.Sync(0);
        var session = new RollbackSession(tap, human: 0);
        if (!session.TryAdvance()) throw new InvalidOperationException("Command prediction stalled.");
        var prediction = tap.Take(1)[0];
        var reference = ClassicNetMatch.Create(KunioSession.Prg!, config, 0x2468);
        byte[] before = reference.SaveState(), inputs = new byte[12];
        var command = MatchCommands.Music(new ClassicMatchState(before).FieldTune == 6 ? (byte)7 : (byte)6);
        reference.Apply(command);
        byte[] after = reference.SaveState();
        reference.Step(inputs);
        session.OnConfirmed(0, new ConfirmedStep(inputs, [command]));
        var correction = tap.Take(1)[0];
        if (session.Rollbacks != 1 || tap.UnknownLoads != 0 || !prediction.Before.Span.SequenceEqual(before)
            || !correction.Before.Span.SequenceEqual(after) || correction.Step != 0 || tap.Hash() != reference.Hash()
            || !tap.Inner.Match.Apu.Registers.AsSpan().SequenceEqual(reference.Match.Apu.Registers))
            throw new InvalidOperationException("Late command changed rollback state, picture or APU shadow.");
    }

    private static void CheckScheduling()
    {
        int kick = SoundMix.Request(Kick, false, 0);
        static RollbackEffects Prediction(params int[] words)
        {
            var effects = new RollbackEffects();
            effects.Queued(0, new List<int>(words));
            effects.Queued(1, [SoundMix.Running]);
            return effects;
        }
        static void Correct(RollbackEffects effects, int step = 0)
        {
            effects.Request(Kick, false);
            effects.Simulated(step);
        }
        static void ExpectQuiet(RollbackEffects effects, int next, int marker = SoundMix.Running)
        {
            effects.Confirm(next);
            var words = new List<int> { marker };
            effects.Queued(next, words);
            if (words.Count != 1) throw new InvalidOperationException("Replayed an ambiguous rollback effect.");
        }

        var shifted = Prediction(kick);
        shifted.Simulated(0);
        Correct(shifted, 1);
        ExpectQuiet(shifted, 2);
        var duplicate = Prediction(kick, kick);
        Correct(duplicate);
        ExpectQuiet(duplicate, 2);
        var repeated = Prediction();
        repeated.Request(Kick, false);
        Correct(repeated);
        ExpectQuiet(repeated, 2);
        var cancelled = Prediction();
        Correct(cancelled);
        cancelled.Simulated(0);
        ExpectQuiet(cancelled, 2);
        foreach (int control in new[] { SoundMix.Paused, SoundMix.Replay, SoundMix.Request(4, true, 4), kick })
        {
            var blocked = Prediction();
            Correct(blocked);
            ExpectQuiet(blocked, 2, control);
            ExpectQuiet(blocked, 3);
        }
        var skipped = Prediction();
        Correct(skipped);
        ExpectQuiet(skipped, 3);
        var resync = Prediction();
        Correct(resync);
        resync.Reset();
        ExpectQuiet(resync, 2);

        // Count actual queued frames, including a second frame on step 1. Wait for confirmation.
        var delayed = Prediction();
        delayed.Queued(1, []);
        Correct(delayed);
        var next = new List<int>();
        delayed.Queued(2, next);
        if (next.Count != 0) throw new InvalidOperationException("Unconfirmed sound escaped.");
        delayed.Confirm(3);
        delayed.Queued(3, next);
        if (next.Count != 1 || next[0] != SoundMix.ResumeEffect(Kick, 4))
            throw new InvalidOperationException("Wrong age for late effect.");
        ExpectQuiet(delayed, 4);
    }

    private static void CheckMixer()
    {
        int resume = SoundMix.ResumeEffect(Kick, Correction - Effect);
        using var combined = new SoundMix(KunioSession.Prg!, KunioSession.SoundImage, _ => 0);
        using var late = EffectsOnly();
        using var reference = EffectsOnly();
        combined.Apply(resume);
        late.Apply(SoundMix.Paused);
        late.Apply(resume);
        if (!combined.UsesCombinedApu || combined.ResumedEffects != 0 || late.ResumedEffects != 0 ||
            SoundMix.IsRequest(resume)) throw new InvalidOperationException("Unexpected late effect route.");
        late.Apply(SoundMix.Running);
        late.Apply(resume);
        late.Apply(resume); // the separate voice is busy

        reference.Apply(SoundMix.Request(Kick, false, 0));
        var pacer = new AudioPacer(ApuPlayer.MixRate, ApuPlayer.NesFrameRate, ApuPlayer.TargetSamples);
        var expected = new float[800];
        for (int i = Effect; i < Correction; i++)
            reference.Render(expected.AsSpan(0, pacer.NextFrame(ApuPlayer.TargetSamples)));
        var actual = new float[800];
        reference.Render(expected);
        late.Render(actual);
        if (late.ResumedEffects != 1 || !expected.AsSpan().SequenceEqual(actual))
            throw new InvalidOperationException("The recovered effect did not continue at the expected frame.");
        using var expired = EffectsOnly();
        expired.Apply(SoundMix.ResumeEffect(Kick, byte.MaxValue));
        if (expired.ResumedEffects != 0) throw new InvalidOperationException("Expired effect restarted.");
    }

    private static SoundMix EffectsOnly()
    {
        var levels = Soundtrack.Preferences;
        var saved = (levels.Music, levels.Effects);
        try
        {
            (levels.Music, levels.Effects) = (0, 100);
            return new SoundMix(KunioSession.Prg!, KunioSession.SoundImage, _ => 0);
        }
        finally { (levels.Music, levels.Effects) = saved; }
    }

    // The historical audio events below are tied to the four-pad CPU fixture.
    private static TappedNetMatch AudioFixture(ClassicPrgRom rom, MatchConfig config)
    {
        var start = MatchStarter.Start(config, rom, 25376);
        var match = start.Match(rom, MatchRules.ForCpuReplay(config));
        match.ViewRule = config.ViewRule;
        return new TappedNetMatch(new ClassicNetMatch(match, config, start.PadHumans));
    }

    // Both runs play $3B and $36 at step 484. Confirming eight inputs together
    // adds $33 at 487 after the client has already played its prediction.
    private static ulong AfterRequest(bool late, out float[] samples)
    {
        const int change = 483, delivery = change + 8;
        var rom = KunioSession.Prg!;
        var config = new MatchConfig(simulationFps: 60);
        var tap = AudioFixture(rom, config);
        tap.Sync(0);
        var session = new RollbackSession(tap, human: 0, window: 12);
        static ConfirmedStep Input(int step)
        {
            ReadOnlySpan<byte> cycle = [1, 2, 8, 4, 0x81, 0x42, 0, 9];
            var pads = new byte[12];
            pads[0] = cycle[step / 23 % cycle.Length];
            pads[1] = cycle[(step / 23 + 7) % cycle.Length];
            return new ConfirmedStep(pads);
        }
        for (int step = 0; step < change; step++)
        {
            session.OnConfirmed(step, Input(step));
            if (!session.TryAdvance()) throw new InvalidOperationException("Prediction setup stalled.");
        }
        tap.DiscardRecorded();
        var probe = new AudioOutputProbe();
        var audio = new AudioRollback { Output = probe };
        tap.Audio = audio;
        using var field = new PpuFrameSource(rom, KunioSession.Chr!, tap.Inner.Match.Ram.ToArray())
            { Rules = MatchRules.ForCpuReplay(config) };
        field.ObserveAudio();
        field.AudioQueued = audio.Queued;
        field.SetApuRegisters(tap.Inner.Match.Apu.Registers);
        using var mix = EffectsOnly();
        mix.EnableEffectHistory(session.Window);
        mix.RecoveryDecision = probe.RecoveryDecision;
        var commands = new List<int>();
        samples = new float[800 * (delivery - change + 1)];
        for (int step = change; step <= delivery; step++)
        {
            if (late && step == delivery)
            {
                var batch = new ConfirmedStep[delivery - change];
                for (int i = 0; i < batch.Length; i++) batch[i] = Input(change + i);
                session.OnConfirmed(new Confirmed(change, batch));
            }
            if (!late || step == delivery) session.OnConfirmed(step, Input(step));
            if (!session.TryAdvance()) throw new InvalidOperationException("Effect prediction stalled.");
            Draw(tap, field, audio, session.ConfirmedSteps, step);
            while (field.ConsumeFrame(commands))
            {
                foreach (int word in commands) if (word < 0) mix.Apply(word);
                mix.Render(samples.AsSpan((step - change) * 800, 800));
                probe.Rendered(commands, mix.UsesCombinedApu, mix.MatchPaused, mix.ResumedEffects);
            }
        }
        string expected = late ? $"487/33/queued/{delivery}" : "none";
        if (session.Rollbacks != (late ? 1 : 0) || mix.ResumedEffects != session.Rollbacks ||
            !probe.Summary.Contains($" audio_effect_schedule={expected} "))
            throw new InvalidOperationException("Unexpected decision after an unchanged request." + probe.Summary);
        if (late) GD.Print($"KUNIO SMOKE SFX after unchanged requests {expected}, one voice restored");
        return tap.Hash();
    }

    private static int Draw(TappedNetMatch tap, PpuFrameSource field, AudioRollback rollback, int confirmed, int step)
    {
        int corrected = 0;
        rollback.Confirm(confirmed);
        foreach (var e in tap.Take(int.MaxValue))
        {
            field.LoadSnapshot(e.Before.Span, e.Step);
            if (e.Step < step) field.StepQuietly(e.Inputs.AsSpan(0, 4));
            else
            {
                corrected = rollback.Correct(field, e.ApuBefore.Span);
                field.Step(e.Inputs.AsSpan(0, 4), step, 0);
            }
        }
        return corrected;
    }

    private static ulong Run(bool late, bool shifted = false)
    {
        var rom = KunioSession.Prg!;
        var config = new MatchConfig(simulationFps: 60);
        var tap = AudioFixture(rom, config);
        tap.Sync(0);
        // Keep the entire prediction in the session until we deliver the missing input.
        var session = new RollbackSession(tap, human: shifted ? 1 : 2, window: Correction - Press);
        var probe = new AudioOutputProbe();
        var rollback = new AudioRollback { Output = probe };
        tap.Audio = rollback;
        using var field = new PpuFrameSource(rom, KunioSession.Chr!, tap.Inner.Match.Ram.ToArray())
            { Rules = MatchRules.ForCpuReplay(config) };
        field.ObserveAudio();
        field.AudioQueued = rollback.Queued;
        field.SetApuRegisters(tap.Inner.Match.Apu.Registers);
        using var split = EffectsOnly();
        split.EnableEffectHistory(session.Window);
        split.RecoveryDecision = probe.RecoveryDecision;
        var noise = new ApuSynth(ApuPlayer.MixRate);
        var commands = new List<int>();
        var samples = new float[800];
        int requests = 0, corrected = 0, checkedFrames = 0;
        var neutral = new ConfirmedStep(new byte[12]);
        var pads = new byte[12];
        pads[0] = 0x40;
        var kick = new ConfirmedStep(pads);
        int actualPress = shifted ? Press + 1 : Press;

        for (int step = 0; step <= Correction; step++)
        {
            // In the shifted case the prediction already kicked one step early.
            if (shifted && late && step == Press) session.AddLocalInput(0x40);
            if (late && step == Correction) session.OnConfirmed(Press, shifted ? neutral : kick);
            if (!late || step != Press) session.OnConfirmed(step, step == actualPress ? kick : neutral);
            if (!session.TryAdvance()) throw new InvalidOperationException("Kickoff prediction stalled.");
            corrected = Draw(tap, field, rollback, session.ConfirmedSteps, step);
            if (step == Correction && !field.ApuRegisters.SequenceEqual(tap.Inner.Match.Apu.Registers))
                throw new InvalidOperationException("The corrected hardware register shadow diverged at kickoff.");
            while (field.ConsumeFrame(commands))
            {
                foreach (int word in commands)
                {
                    if (word < 0)
                    {
                        if (SoundMix.IsRequest(word) && (word & 511) == Kick) requests++;
                        split.Apply(word);
                    }
                    // Isolate the kick's noise channel from the other channels of the hardware mix.
                    else if ((word >> 8) is >= 0x400C and <= 0x400F) noise.Write(word >> 8, (byte)word);
                    else if ((word >> 8) == 0x4015) noise.Write(0x4015, (byte)(word & 8));
                }
                noise.Render(samples);
                bool signal = Array.Exists(samples, v => Math.Abs(v) > 0.001f);
                split.Render(samples);
                probe.Rendered(commands, split.UsesCombinedApu, split.MatchPaused, split.ResumedEffects);
                if (shifted) continue;
                bool separate = Array.Exists(samples, v => Math.Abs(v) > 0.001f);
                if (step < Effect) continue;
                checkedFrames++;
                if (separate != (!late || step == Correction) || split.UsesCombinedApu ||
                    (late && step == Correction - 1 && signal) || (step == Correction && !signal))
                    throw new InvalidOperationException($"Kickoff sound step={step} late={late} noise={signal} split={separate}");
            }
        }
        if (shifted)
        {
            string expected = late ? $"{Effect + 1}/{Kick:X2}/request/{Effect}/{Kick:X2}" : "none";
            if (requests != 1 || split.ResumedEffects != 0 || session.Rollbacks != (late ? 1 : 0) ||
                !probe.Summary.Contains($" audio_effect_schedule={expected} ") ||
                !probe.Summary.Contains(" audio_effect_net_missing=0 "))
                throw new InvalidOperationException("Wrong decision for a shifted kick." + probe.Summary);
            return tap.Hash();
        }
        if (checkedFrames != Correction - Effect + 1 || requests != (late ? 0 : 1) ||
            session.Rollbacks != (late ? 1 : 0) || split.ResumedEffects != session.Rollbacks || (corrected > 0) != late)
            throw new InvalidOperationException($"Kickoff sound late={late} requests={requests} corrected={corrected}");
        return tap.Hash();
    }
}
