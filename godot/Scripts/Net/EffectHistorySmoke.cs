using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;
using Kunio.Client.Audio;

namespace Kunio.Client.Net;

// Deliver a late effect while a previous request is still playing. Only the late
// mixer uses checkpoints. The reference receives the same inputs on time.
internal static class EffectHistorySmoke
{
    private const byte Kick = 0x29, Pulse = 0x2B, OtherNoise = 0x24;
    private static readonly int[] Lengths = [793, 804, 787, 799];

    internal static void Check(Func<SoundMix> create)
    {
        CheckScheduled(create);
        CheckSeparateHits(create);
        GuardSeparateHits(create);
        ShiftedEffectSmoke.Check(create);
        RequestBoundarySmoke.Check(create);
        foreach (int lead in new[] { 1, 3, 7 }) Compare(create, lead, Kick, Pulse);
        Compare(create, 3, Kick, OtherNoise);
        Compare(create, 7, Pulse, Kick); // first voice ends during the correction
        Compare(create, 1, Kick, OtherNoise, age: 12, addPulse: true);
        Guard(create, SoundMix.Running); // two markers, one output block
        Guard(create, SoundMix.Replay);
        Guard(create, SoundMix.Request(OtherNoise, false, 0));
        Guard(create, null); // outside the ring
        GD.Print("KUNIO SMOKE SFX active voice matched on-time playback across variable frames and ring wrap");
        if (System.Environment.GetEnvironmentVariable("KUNIO_SMOKE_EFFECT_COST") == "1") Measure(create);
    }

    // Two confirmed contacts, separated by a quiet step. Neither request was predicted.
    private static void CheckSeparateHits(Func<SoundMix> create)
    {
        bool ok = true;
        foreach (int frames in new[] { 1, 2, 3 })
        {
            using var onTime = create();
            using var late = create();
            using var single = create();
            late.EnableEffectHistory(3 * frames);
            var schedule = new RollbackEffects(frames);
            var reference = new float[804];
            var actual = new float[804];
            var once = new float[804];
            int wrong = 0, distinct = 0, commands = 0;
            int request = SoundMix.Request(Kick, false, 0);
            for (int i = 0; i < frames * 3 + 8; i++)
            {
                if (i == frames * 3)
                {
                    schedule.Request(Kick, false);
                    schedule.Simulated(0);
                    schedule.Simulated(1);
                    schedule.Request(Kick, false);
                    schedule.Simulated(2);
                    schedule.Confirm(3);
                }
                var words = new List<int> { SoundMix.Running };
                schedule.Queued(i / frames, words);
                commands += words.Count - 1;
                foreach (int word in words) late.Apply(word);
                onTime.Apply(SoundMix.Running);
                single.Apply(SoundMix.Running);
                if (i == 0 || i == 2 * frames) onTime.Apply(request);
                if (i == 0) single.Apply(request);
                int length = Lengths[i % Lengths.Length];
                late.Render(actual.AsSpan(0, length));
                onTime.Render(reference.AsSpan(0, length));
                single.Render(once.AsSpan(0, length));
                if (i < frames * 3) continue;
                for (int n = 0; n < length; n++)
                {
                    if (actual[n] != reference[n]) wrong++;
                    if (once[n] != reference[n]) distinct++;
                }
            }
            GD.Print($"KUNIO SMOKE SFX separate frames={frames} commands={commands} wrong={wrong} distinct={distinct} resumed={late.ResumedEffects}");
            ok &= commands == 2 && late.ResumedEffects == 1 && wrong == 0 && distinct > 0;
        }
        if (!ok) throw new InvalidOperationException("Two confirmed hits did not match the on-time mix.");
    }

    private static void GuardSeparateHits(Func<SoundMix> create)
    {
        static RollbackEffects Pair(int middle = 2, bool replayMiddle = true)
        {
            var schedule = new RollbackEffects(2);
            for (int step = 0; step < 3; step++)
                for (int i = 0; i < (step == 1 ? middle : 2); i++)
                    schedule.Queued(step, [SoundMix.Running]);
            schedule.Request(Kick, false);
            schedule.Simulated(0);
            if (replayMiddle) schedule.Simulated(1);
            schedule.Request(Kick, false);
            schedule.Simulated(2);
            return schedule;
        }
        foreach (var blocked in new[] { Pair(1), Pair(3), Pair(replayMiddle: false) })
        {
            blocked.Confirm(3);
            var words = new List<int> { SoundMix.Running };
            blocked.Queued(3, words);
            if (words.Count != 1) throw new InvalidOperationException("Recovered hits with an uncertain gap.");
        }

        // A live request or an unconfirmed second hit can still change this decision.
        var live = Pair();
        live.Confirm(3);
        var now = new List<int> { SoundMix.Running, SoundMix.Request(Kick, false, 0) };
        live.Queued(3, now);
        if (now.Count != 2) throw new InvalidOperationException("Repeated a live hit.");
        var replaced = Pair();
        replaced.Confirm(2);
        var pending = new List<int> { SoundMix.Running };
        replaced.Queued(3, pending);
        if (pending.Count != 1) throw new InvalidOperationException("Recovered a partial pair.");
        replaced.Simulated(2);
        replaced.Confirm(3);
        replaced.Queued(3, pending);
        replaced.Queued(4, pending);
        if (pending.Count != 2 || pending[1] != SoundMix.ResumeEffect(Kick, 8))
            throw new InvalidOperationException("A withdrawn hit survived resimulation.");

        using var evicted = create();
        evicted.EnableEffectHistory(5);
        var samples = new float[800];
        for (int i = 0; i < 6; i++)
        {
            evicted.Apply(SoundMix.Running);
            evicted.Render(samples);
        }
        evicted.Apply(SoundMix.Running);
        evicted.Apply(SoundMix.ResumeEffect(Kick, 6, more: true));
        evicted.Apply(SoundMix.ResumeEffect(Kick, 2));
        if (evicted.ResumedEffects != 0) throw new InvalidOperationException("Recovered hits without exact history.");
    }

    private static void CheckScheduled(Func<SoundMix> create)
    {
        // The rollback starts before an unchanged kick. A new pulse appears
        // after that kick, entirely inside the saved request-free interval.
        using var onTime = create();
        using var late = create();
        late.EnableEffectHistory(4);
        var schedule = new RollbackEffects();
        var reference = new float[800];
        var actual = new float[800];
        for (int step = 0; step <= 5; step++)
        {
            if (step == 5)
            {
                for (int replay = 0; replay < step; replay++)
                {
                    if (replay == 1) schedule.Request(Kick, false);
                    if (replay == 3) schedule.Request(Pulse, false);
                    schedule.Simulated(replay);
                }
                schedule.Confirm(step);
            }
            var words = new List<int> { SoundMix.Running };
            if (step == 1) words.Add(SoundMix.Request(Kick, false, 0));
            foreach (int word in words) onTime.Apply(word);
            if (step == 3) onTime.Apply(SoundMix.Request(Pulse, false, 0));
            schedule.Queued(step, words);
            foreach (int word in words) late.Apply(word);
            onTime.Render(reference);
            late.Render(actual);
        }
        if (late.ResumedEffects != 1 || !reference.AsSpan().SequenceEqual(actual))
            throw new InvalidOperationException("Lost the new pulse after replaying an unchanged kick.");
        GD.Print("KUNIO SMOKE SFX late pulse after unchanged kick matched all 800 samples");
    }

    private static void Compare(Func<SoundMix> create, int lead, byte first, byte missing,
        byte age = 4, bool addPulse = false)
    {
        using var expected = create();
        using var late = create();
        using var single = create();
        late.EnableEffectHistory(age);
        string? reason = null;
        late.RecoveryDecision = (_, result) => reason = result;
        var reference = new float[804];
        var actual = new float[804];
        var baseline = new float[804];
        int source = lead + 7, delivery = source + age;
        bool changed = false;
        for (int i = 0; i < delivery + 10; i++)
        {
            expected.Apply(SoundMix.Running);
            single.Apply(SoundMix.Running);
            late.Apply(SoundMix.Running);
            if (i == lead)
            {
                int request = SoundMix.Request(first, false, 0);
                expected.Apply(request);
                single.Apply(request);
                late.Apply(request);
            }
            if (i == source) expected.Apply(SoundMix.Request(missing, false, 0));
            if (addPulse && i == delivery - 2) expected.Apply(SoundMix.Request(Pulse, false, 0));
            if (i == delivery)
            {
                late.Apply(SoundMix.ResumeEffect(missing, age, more: addPulse));
                if (addPulse) late.Apply(SoundMix.ResumeEffect(Pulse, 2));
                if (reason != "restored") throw new InvalidOperationException($"Expected checkpoint, got {reason}.");
                late.Apply(SoundMix.ResumeEffect(missing, age)); // a checkpoint can only be consumed once
            }
            int size = Lengths[i % Lengths.Length];
            expected.Render(reference.AsSpan(0, size));
            single.Render(baseline.AsSpan(0, size));
            late.Render(actual.AsSpan(0, size));
            if (i < delivery) continue;
            changed |= !reference.AsSpan(0, size).SequenceEqual(baseline.AsSpan(0, size));
            if (!reference.AsSpan(0, size).SequenceEqual(actual.AsSpan(0, size)))
                throw new InvalidOperationException($"Wrong restored output {first:X2}/{missing:X2} lead={lead} frame={i}.");
        }
        if (late.ResumedEffects != 1 || changed != (missing != OtherNoise || addPulse))
            throw new InvalidOperationException("Checkpoint replay duplicated a request or changed driver priority.");
    }

    private static void Guard(Func<SoundMix> create, int? barrier)
    {
        using var late = create();
        using var control = create();
        late.EnableEffectHistory(2);
        var samples = new float[800];
        foreach (var mix in new[] { late, control })
        {
            mix.Apply(SoundMix.Running);
            mix.Apply(SoundMix.Request(Kick, false, 0));
            mix.Render(samples);
            for (int i = 0; i < 3; i++)
            {
                bool replay = i == 2 && barrier == SoundMix.Replay;
                mix.Apply(replay ? SoundMix.Replay : SoundMix.Running);
                if (!replay && i == 2 && barrier.HasValue) mix.Apply(barrier.Value);
                mix.Render(samples);
            }
            mix.Apply(SoundMix.Running);
        }
        late.Apply(SoundMix.ResumeEffect(Pulse, (byte)(barrier.HasValue ? 2 : 3)));
        var baseline = new float[800];
        control.Render(baseline);
        late.Render(samples);
        if (late.ResumedEffects != 0 || !baseline.AsSpan().SequenceEqual(samples))
            throw new InvalidOperationException($"Used an invalid effect checkpoint at {barrier}.");
    }

    private static void Measure(Func<SoundMix> create)
    {
        foreach (byte frames in new byte[] { 3, 12, 20, 36 })
        {
            using var mix = create();
            var samples = new float[800];
            long before = GC.GetAllocatedBytesForCurrentThread();
            mix.EnableEffectHistory(frames);
            for (int i = 0; i < frames; i++)
            {
                mix.Apply(SoundMix.Running);
                mix.Render(samples);
            }
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            var times = new double[11];
            long steady = 0;
            for (int trial = -1; trial < times.Length; trial++)
            {
                mix.Apply(SoundMix.Running);
                mix.Apply(SoundMix.Request(Kick, false, 0));
                mix.Render(samples);
                before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < frames; i++)
                {
                    mix.Apply(SoundMix.Running);
                    mix.Render(samples);
                }
                mix.Apply(SoundMix.Running);
                long start = Stopwatch.GetTimestamp();
                mix.Apply(SoundMix.ResumeEffect(Pulse, frames));
                double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                if (trial >= 0)
                {
                    steady += GC.GetAllocatedBytesForCurrentThread() - before;
                    times[trial] = ms;
                }
                mix.Render(samples);
            }
            if (mix.ResumedEffects != times.Length + 1) throw new InvalidOperationException("Missing timed correction.");
            Array.Sort(times);
            GD.Print($"KUNIO SMOKE SFX age={frames} bytes={bytes} steady_bytes={steady} median_ms={times[5]:F3} max_ms={times[^1]:F3}");
        }
    }
}
