using System;
using System.Collections.Generic;
using Godot;
using Kunio.Client.Audio;
using Kunio.Game.Audio;

namespace Kunio.Client.Net;

// Compare what reaches the separate effects driver with the same requests delivered on time.
internal static class OverlapEffectSmoke
{
    private const byte Kick = 0x29, Pulse = 0x2B, OtherNoise = 0x24;
    private const int Delivery = 5;

    internal static void Check(Func<SoundMix> create)
    {
        CheckPair(create, Kick, Pulse, 0);
        CheckPair(create, Kick, Pulse, 3);
        CheckPair(create, Pulse, Kick, 3);
        CheckPair(create, Kick, OtherNoise, 0);
        CheckPair(create, OtherNoise, Kick, 3);
        CheckPair(create, Kick, Pulse, Delivery);
        CheckReplacement();
        CheckBusy(create);
        GD.Print("KUNIO SMOKE SFX overlapping requests matched the on-time driver, busy voice preserved");
    }

    private static void CheckPair(Func<SoundMix> create, byte first, byte second, int offset)
    {
        var words = DelayedPair(first, second, offset);
        if (words.Count != 2 || !SoundMix.IsResumeEffect(words[0]) ||
            SoundMix.IsResumeEffect(words[1]) != (offset < Delivery))
            throw new InvalidOperationException("Lost overlapping effect commands.");
        using var expected = create();
        using var single = create();
        using var late = create();
        Advance(expected, single, first, second, offset);
        if (offset == Delivery) expected.Apply(SoundMix.Request(second, false, 0));
        var probe = new AudioOutputProbe();
        late.RecoveryDecision = probe.RecoveryDecision;
        probe.Queued(Delivery, words);
        foreach (int word in words) late.Apply(word);
        probe.Rendered(words, false, resumes: late.ResumedEffects);
        bool changed = false;
        for (int i = 0; i < 10; i++)
        {
            var pair = Render(expected);
            changed |= !pair.AsSpan().SequenceEqual(Render(single));
            if (!pair.AsSpan().SequenceEqual(Render(late)))
                throw new InvalidOperationException($"Wrong recovered effects {first:X2}/{second:X2} offset={offset} frame={i}.");
        }
        // The driver accepts the pulse alongside the kick but rejects a lower-priority noise.
        if (late.ResumedEffects != 1 || (first == Kick && changed != (second == Pulse)))
            throw new InvalidOperationException("Incorrect channel priority after rollback.");
    }

    private static void CheckReplacement()
    {
        var schedule = new RollbackEffects();
        schedule.Queued(0, [SoundMix.Running]);
        schedule.Queued(1, [SoundMix.Running]);
        schedule.Request(Kick, false);
        schedule.Simulated(0);
        schedule.Request(OtherNoise, false);
        schedule.Simulated(1);
        schedule.Confirm(1);
        var words = new List<int>();
        schedule.Queued(2, words);
        if (words.Count != 0) throw new InvalidOperationException("Partial recovery before confirmation.");
        // Another rollback replaces the unconfirmed suffix. The confirmed kick survives.
        schedule.Request(Pulse, false);
        schedule.Simulated(1);
        schedule.Confirm(2);
        schedule.Queued(3, words);
        if (words.Count != 2 || words[0] != SoundMix.ResumeEffect(Kick, 3, more: true) ||
            words[1] != SoundMix.ResumeEffect(Pulse, 2))
            throw new InvalidOperationException("Stale or duplicated request in recovered effects.");
        words.Clear();
        schedule.Queued(4, words);
        if (words.Count != 0) throw new InvalidOperationException("Recovered the same effects twice.");
    }

    private static void CheckBusy(Func<SoundMix> create)
    {
        using var busy = create();
        using var control = create();
        Advance(busy, control, Kick, null, 0);
        string? reason = null;
        busy.RecoveryDecision = (_, result) => reason = result;
        busy.Apply(SoundMix.ResumeEffect(Pulse, 2));
        if (reason != "busy" || busy.ResumedEffects != 0 || !Render(busy).AsSpan().SequenceEqual(Render(control)))
            throw new InvalidOperationException("Late request interrupted a busy effects voice.");
    }

    private static List<int> DelayedPair(byte first, byte second, int offset)
    {
        var schedule = new RollbackEffects();
        for (int step = 0; step < Delivery; step++) schedule.Queued(step, [SoundMix.Running]);
        for (int step = 0; step < Delivery; step++)
        {
            if (step == 0) schedule.Request(first, false);
            if (step == offset) schedule.Request(second, false);
            schedule.Simulated(step);
        }
        schedule.Confirm(Delivery);
        var words = new List<int>();
        if (offset == Delivery) words.Add(SoundMix.Request(second, false, 0));
        schedule.Queued(Delivery, words);
        return words;
    }

    private static void Advance(SoundMix pair, SoundMix single, byte first, byte? second, int offset)
    {
        pair.Apply(SoundMix.Request(first, false, 0));
        single.Apply(SoundMix.Request(first, false, 0));
        var pacer = new AudioPacer(ApuPlayer.MixRate, ApuPlayer.NesFrameRate, ApuPlayer.TargetSamples);
        var samples = new float[800];
        for (int i = 0; i < Delivery; i++)
        {
            if (i == offset && second.HasValue) pair.Apply(SoundMix.Request(second.Value, false, 0));
            int size = pacer.NextFrame(ApuPlayer.TargetSamples);
            pair.Render(samples.AsSpan(0, size));
            single.Render(samples.AsSpan(0, size));
        }
    }

    private static float[] Render(SoundMix mix)
    {
        var samples = new float[800];
        mix.Render(samples);
        return samples;
    }
}
