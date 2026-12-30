using System;
using System.Collections.Generic;
using Godot;
using Kunio.Client.Audio;

namespace Kunio.Client.Net;

// Compare with what can still be heard: keep the early sound at its original
// phase and introduce only the new request at its confirmed console frame.
internal static class ShiftedEffectSmoke
{
    private const byte Kick = 0x29, Pulse = 0x2B, OtherNoise = 0x24, Bounce = 0x3D;
    private const int Earlier = 1, Later = 3, Delivery = 5;

    internal static void Check(Func<SoundMix> create)
    {
        CheckScheduling();
        CheckHistory(create);
        foreach (byte extra in new[] { Pulse, OtherNoise, Bounce })
        {
            Compare(create, extra, true);
            Compare(create, extra, false);
        }
        GD.Print("KUNIO SMOKE SFX shifted pair matched in both orders, shared channels and ambiguous requests preserved");
    }

    private static void CheckScheduling()
    {
        static RollbackEffects Prediction(bool extraFrame = false)
        {
            var schedule = new RollbackEffects();
            schedule.Queued(0, [SoundMix.Running, SoundMix.Request(Kick, false, 0)]);
            schedule.Queued(1, [SoundMix.Running]);
            if (extraFrame) schedule.Queued(1, [SoundMix.Running]);
            schedule.Simulated(0); // the correction removed the kick
            return schedule;
        }
        static void Correct(RollbackEffects schedule, params byte[] ids)
        {
            foreach (byte id in ids) schedule.Request(id, false);
            schedule.Simulated(1);
        }
        static void ExpectQuiet(RollbackEffects schedule, int step, int word = SoundMix.Running)
        {
            var words = new List<int> { word };
            schedule.Queued(step, words);
            if (words.Count != 1) throw new InvalidOperationException("Replayed an uncertain shifted pair.");
        }
        foreach (byte[] ids in new byte[][] { [Kick], [Pulse], [Kick, Kick], [Kick, Pulse, Pulse],
                     [Kick, Pulse, Bounce], [Pulse, Bounce] })
        {
            var blocked = Prediction();
            Correct(blocked, ids);
            blocked.Confirm(2);
            ExpectQuiet(blocked, 2);
        }
        var multi = Prediction(extraFrame: true);
        Correct(multi, Kick, Pulse);
        multi.Confirm(2);
        ExpectQuiet(multi, 2);

        var apart = new RollbackEffects();
        apart.Queued(0, [SoundMix.Running, SoundMix.Request(Kick, false, 0)]);
        apart.Queued(1, [SoundMix.Running]);
        apart.Queued(2, [SoundMix.Running]);
        apart.Simulated(0);
        Correct(apart, Kick);
        apart.Request(Pulse, false);
        apart.Simulated(2);
        apart.Confirm(3);
        ExpectQuiet(apart, 3);

        var paused = Prediction();
        Correct(paused, Kick, Pulse);
        paused.Confirm(2);
        ExpectQuiet(paused, 2, SoundMix.Paused);
        ExpectQuiet(paused, 3);

        // A later rollback can replace the second ID while the earlier
        // (removed) request is already confirmed.
        var delayed = Prediction();
        Correct(delayed, Kick, Bounce);
        delayed.Confirm(1);
        ExpectQuiet(delayed, 2);
        Correct(delayed, Pulse, Kick);
        delayed.Confirm(2);
        var next = new List<int> { SoundMix.Running };
        delayed.Queued(3, next);
        if (next.Count != 2 || next[1] != SoundMix.ResumeEffect(Pulse, 2, independent: true))
            throw new InvalidOperationException("Wrong request after replacing an unconfirmed pair.");
        ExpectQuiet(delayed, 4);
    }

    private static void CheckHistory(Func<SoundMix> create)
    {
        using var mix = create();
        mix.EnableEffectHistory(2);
        var samples = new float[800];
        string? reason = null;
        mix.RecoveryDecision = (_, result) => reason = result;
        mix.Apply(SoundMix.Running);
        mix.Render(samples);
        mix.Apply(SoundMix.Running);
        mix.Apply(SoundMix.ResumeEffect(Pulse, 1, independent: true));
        if (reason != "no-active-history" || mix.ResumedEffects != 0)
            throw new InvalidOperationException("A shifted pair used an idle checkpoint.");
        mix.Apply(SoundMix.Request(Kick, false, 0));
        mix.Render(samples);
        mix.Apply(SoundMix.Running);
        mix.Render(samples);
        mix.Apply(SoundMix.Running);
        mix.Apply(SoundMix.Running); // compacted frames
        reason = null;
        mix.Apply(SoundMix.ResumeEffect(Pulse, 1, independent: true));
        if (reason != "no-active-history" || mix.ResumedEffects != 0)
            throw new InvalidOperationException("A shifted pair survived queue compaction.");
    }

    private static void Compare(Func<SoundMix> create, byte extra, bool first)
    {
        using var early = create();
        using var expected = create();
        using var actual = create();
        using var restarted = create();
        actual.EnableEffectHistory(12);
        string? reason = null;
        actual.RecoveryDecision = (_, result) => reason = result;
        var schedule = new RollbackEffects();
        var baseline = new float[804];
        var reference = new float[804];
        var output = new float[804];
        var duplicate = new float[804];
        int changed = 0, wrong = 0, retriggered = 0;
        for (int step = 0; step < Delivery + 8; step++)
        {
            if (step == Delivery)
            {
                for (int replay = 0; replay < step; replay++)
                {
                    if (replay == Later)
                    {
                        schedule.Request(first ? extra : Kick, false);
                        schedule.Request(first ? Kick : extra, false);
                    }
                    schedule.Simulated(replay);
                }
                schedule.Confirm(step);
            }

            var words = new List<int> { SoundMix.Running };
            if (step == Earlier) words.Add(SoundMix.Request(Kick, false, 0));
            foreach (int word in words)
            {
                early.Apply(word);
                expected.Apply(word);
                restarted.Apply(word);
            }
            if (step == Later)
            {
                expected.Apply(SoundMix.Request(extra, false, 0));
                restarted.Apply(SoundMix.Request(first ? extra : Kick, false, 0));
                restarted.Apply(SoundMix.Request(first ? Kick : extra, false, 0));
            }
            schedule.Queued(step, words);
            if (step == Delivery && (words.Count != 2 || words[1] != SoundMix.ResumeEffect(extra, Delivery - Later, independent: true)))
                throw new InvalidOperationException("The scheduler did not isolate the new effect.");
            foreach (int word in words) actual.Apply(word);
            int size = step % 2 == 0 ? 793 : 804;
            early.Render(baseline.AsSpan(0, size));
            expected.Render(reference.AsSpan(0, size));
            actual.Render(output.AsSpan(0, size));
            restarted.Render(duplicate.AsSpan(0, size));
            if (step < Delivery) continue;
            for (int i = 0; i < size; i++)
            {
                if (baseline[i] != reference[i]) changed++;
                if (output[i] != reference[i]) wrong++;
                if (duplicate[i] != reference[i]) retriggered++;
            }
        }
        bool independent = extra == Pulse;
        if (wrong != 0 || retriggered == 0 || (changed > 0) != independent ||
            actual.ResumedEffects != (independent ? 1 : 0) || reason != (independent ? "restored" : "channel-conflict"))
            throw new InvalidOperationException($"Shifted pair {extra:X2}, first={first}, wrong={wrong}, result={reason}.");
    }
}
