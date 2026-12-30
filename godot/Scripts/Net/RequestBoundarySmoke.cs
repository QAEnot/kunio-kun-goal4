using System;
using System.Collections.Generic;
using Godot;
using Kunio.Client.Audio;

namespace Kunio.Client.Net;

// Compare a correction with on-time playback, the original prediction and
// a late restart. Only samples after delivery are still under our control.
internal static class RequestBoundarySmoke
{
    private const byte Original = 0x3B;
    private const int At = 2, Delivery = 4;

    internal static void Check(Func<SoundMix> create)
    {
        Guards(create);
        MultiFrameGuards(create);
        foreach (int frames in new[] { 1, 2, 3 })
        {
            Compare(create, 0x2B, At - 1, true, frames);
            Compare(create, 0x36, At, true, frames);
            Compare(create, 0x36, At, false, frames);
        }
    }

    private static void Guards(Func<SoundMix> create)
    {
        int prior = SoundMix.Request(Original, false, 0);
        static void Quiet(RollbackEffects schedule, int step, int marker = SoundMix.Running)
        {
            var words = new List<int> { marker };
            schedule.Queued(step, words);
            if (words.Count != 1) throw new InvalidOperationException("Unexpected boundary recovery.");
        }
        RollbackEffects Prediction(bool multiple = false)
        {
            var schedule = new RollbackEffects();
            Quiet(schedule, 0);
            if (multiple) Quiet(schedule, 0);
            schedule.Queued(1, [SoundMix.Running, prior]);
            schedule.Request(0x2B, false);
            schedule.Simulated(0);
            schedule.Request(Original, false);
            schedule.Simulated(1);
            schedule.Confirm(1);
            Quiet(schedule, 2);
            return schedule;
        }
        var multi = Prediction(true);
        multi.Confirm(3);
        Quiet(multi, 3);
        var changed = Prediction();
        changed.Request(0x29, false);
        changed.Simulated(1);
        changed.Confirm(3);
        Quiet(changed, 3);
        var paused = Prediction();
        paused.Confirm(3);
        Quiet(paused, 3, SoundMix.Paused);
        Quiet(paused, 4);

        var delayed = Prediction();
        delayed.Confirm(3);
        var next = new List<int> { SoundMix.Running };
        delayed.Queued(3, next);
        int recovery = SoundMix.ResumeAtRequest(0x2B, 3, Original, 1, true);
        if (next.Count != 2 || next[1] != recovery) throw new InvalidOperationException("Premature or lost recovery.");
        Quiet(delayed, 4);

        foreach (int barrier in new[] { SoundMix.Running, SoundMix.Paused, SoundMix.Replay,
                     SoundMix.Request(0x29, false, 0), SoundMix.Request(4, true, 4), prior })
        {
            using var mix = create();
            mix.EnableEffectHistory(3);
            var samples = new float[800];
            mix.Apply(SoundMix.Running);
            mix.Render(samples);
            mix.Apply(SoundMix.Running);
            mix.Apply(barrier);
            if (barrier == prior) mix.Apply(prior);
            mix.Render(samples);
            mix.Apply(SoundMix.Running);
            mix.Render(samples);
            mix.Apply(SoundMix.Running);
            mix.Apply(recovery);
            if (mix.ResumedEffects != 0) throw new InvalidOperationException("Used a mismatched request history.");
        }
    }

    private static void MultiFrameGuards(Func<SoundMix> create)
    {
        int prior = SoundMix.Request(Original, false, 0);
        const byte extra = 0x2B;
        // A two-frame step, an original request on the next step, then a late correction.
        static void Quiet(RollbackEffects schedule, int step)
        {
            var words = new List<int> { SoundMix.Running };
            schedule.Queued(step, words);
            if (words.Count != 1) throw new InvalidOperationException("Recovered before the full boundary was confirmed.");
        }
        RollbackEffects Prediction(int before = 2, int during = 2, bool interrupted = false)
        {
            var schedule = new RollbackEffects(2);
            for (int i = 0; i < before; i++) Quiet(schedule, 0);
            schedule.Queued(1, [SoundMix.Running, prior]);
            if (interrupted) schedule.Queued(1, [SoundMix.Running, SoundMix.Request(0x29, false, 0)]);
            else for (int i = 1; i < during; i++) Quiet(schedule, 1);
            schedule.Request(extra, false);
            schedule.Simulated(0);
            schedule.Request(Original, false);
            schedule.Simulated(1);
            schedule.Confirm(1);
            Quiet(schedule, 2);
            return schedule;
        }
        foreach (var blocked in new[] { Prediction(before: 1), Prediction(during: 1), Prediction(during: 3),
                                         Prediction(interrupted: true) })
        {
            Quiet(blocked, 2);
            blocked.Confirm(3);
            Quiet(blocked, 3);
        }
        var shortWait = Prediction();
        shortWait.Confirm(3);
        Quiet(shortWait, 3);
        var delayed = Prediction();
        Quiet(delayed, 2);
        delayed.Confirm(3);
        var next = new List<int> { SoundMix.Running };
        delayed.Queued(3, next);
        if (next.Count != 2 || next[1] != SoundMix.ResumeAtRequest(extra, 6, Original, 2, true))
            throw new InvalidOperationException("Lost the exact spacing under partial confirmation.");
        Quiet(delayed, 3);
        Quiet(delayed, 4);

        // Validate the mixer's own frame history independently of the scheduler.
        foreach (int capacity in new[] { 5, 6 })
        {
            using var mix = create();
            mix.EnableEffectHistory(capacity);
            var samples = new float[800];
            for (int frame = 0; frame < 6; frame++)
            {
                mix.Apply(SoundMix.Running);
                if (frame == 1 && capacity == 6) mix.Apply(SoundMix.Request(0x29, false, 0));
                if (frame == 2) mix.Apply(prior);
                mix.Render(samples);
            }
            mix.Apply(SoundMix.Running);
            mix.Apply(next[1]);
            if (mix.ResumedEffects != 0) throw new InvalidOperationException("Used evicted or interrupted frame history.");
        }
    }

    private static void Compare(Func<SoundMix> create, byte extra, int addedAt, bool first, int frames)
    {
        using var onTime = create();
        using var original = create();
        using var actual = create();
        using var restart = create();
        actual.EnableEffectHistory(12);
        string? reason = null;
        actual.RecoveryDecision = (_, result) => reason = result;
        var schedule = new RollbackEffects(frames);
        var reference = new float[804];
        var baseline = new float[804];
        var output = new float[804];
        var repeated = new float[804];
        int changed = 0, wrong = 0, retriggered = 0;
        byte[] Requests(int step)
        {
            if (step == At && step == addedAt) return first ? [extra, Original] : [Original, extra];
            if (step == addedAt) return [extra];
            return step == At ? [Original] : [];
        }
        for (int frame = 0; frame < Delivery * frames + 8; frame++)
        {
            int step = frame / frames;
            bool start = frame % frames == 0;
            if (start && step == Delivery)
            {
                for (int replay = 0; replay < step; replay++)
                {
                    foreach (byte id in Requests(replay)) schedule.Request(id, false);
                    schedule.Simulated(replay);
                }
                schedule.Confirm(step);
            }

            var words = new List<int> { SoundMix.Running };
            if (start && step == At) words.Add(SoundMix.Request(Original, false, 0));
            foreach (int word in words)
            {
                original.Apply(word);
                restart.Apply(word);
            }
            onTime.Apply(SoundMix.Running);
            if (start) foreach (byte id in Requests(step)) onTime.Apply(SoundMix.Request(id, false, 0));
            if (start && step == Delivery) restart.Apply(SoundMix.Request(extra, false, 0));
            schedule.Queued(step, words);
            foreach (int word in words) actual.Apply(word);
            int size = frame % 2 == 0 ? 793 : 804;
            original.Render(baseline.AsSpan(0, size));
            onTime.Render(reference.AsSpan(0, size));
            actual.Render(output.AsSpan(0, size));
            restart.Render(repeated.AsSpan(0, size));
            if (step < Delivery) continue;
            for (int i = 0; i < size; i++)
            {
                if (baseline[i] != reference[i]) changed++;
                if (output[i] != reference[i]) wrong++;
                if (repeated[i] != reference[i]) retriggered++;
            }
        }
        GD.Print($"KUNIO SMOKE SFX boundary extra={extra:X2} at={addedAt} first={first} frames={frames} changed={changed} wrong={wrong} restart={retriggered} result={reason}");
        if (changed == 0 || retriggered == 0 || wrong != 0 || actual.ResumedEffects != 1 || reason != "restored")
            throw new InvalidOperationException("Recovery across an existing effect did not match on-time playback.");
    }
}
