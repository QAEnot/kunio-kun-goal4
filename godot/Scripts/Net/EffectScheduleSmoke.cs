using System;
using System.Collections.Generic;
using Godot;
using Kunio.Client.Audio;

namespace Kunio.Client.Net;

// Exercise both the scheduler and the confirmed-vs-played comparison. The first
// simulation feeds the picture, later ones only replace the predicted requests.
internal static class EffectScheduleSmoke
{
    internal static void Check()
    {
        CheckTriggerOrder();
        CheckPriorRequests();
        var shifted = new Timeline();
        shifted.Draw(0, 0x29);
        shifted.Draw(1);
        shifted.Simulate(0);
        shifted.Simulate(1, 0x3D, 0x29);
        shifted.Confirm(2);
        shifted.Draw(2, recoveries: [SoundMix.ResumeEffect(0x3D, 1, independent: true)]);
        shifted.Expect("1/3D/queued/2,1/29/shifted/0", "audio_effect_net_missing=1");

        var intervening = new Timeline();
        intervening.Draw(0);
        intervening.Draw(1, 0x29);
        intervening.Simulate(0, 0x3D);
        intervening.Confirm(2);
        intervening.Draw(2);
        intervening.Expect("0/3D/request/1/29");

        var repeated = new Timeline();
        repeated.Draw(0);
        repeated.Draw(1);
        repeated.Simulate(0, 0x29);
        repeated.Simulate(1, 0x29);
        repeated.Confirm(2);
        repeated.Draw(2);
        repeated.Expect("0/29/repeated-id/1/29,1/29/repeated-id/1/29");

        // Step 0 retires while the second member is unconfirmed. Replacing the
        // suffix must update the first verdict and remove the superseded ID.
        var group = new Timeline();
        group.Draw(0);
        group.Draw(1);
        group.Simulate(0, 0x29);
        group.Simulate(1, 0x24);
        group.Confirm(1);
        group.Draw(2);
        group.Expect("0/29/waiting/0");
        group.Simulate(1, 0x2B);
        group.Confirm(2);
        group.Draw(3, recoveries: [SoundMix.ResumeEffect(0x29, 3, more: true), SoundMix.ResumeEffect(0x2B, 2)]);
        group.Expect("0/29/queued/3,1/2B/queued/3");

        var gap = new Timeline();
        gap.Draw(0);
        gap.Simulate(0, 0x29);
        gap.Confirm(1);
        gap.Draw(2);
        gap.Expect("0/29/gap/2");
        GD.Print("KUNIO SMOKE SFX scheduler distinguished shifted, intervening, repeated, waiting, replaced and skipped requests");
    }

    private static void CheckTriggerOrder()
    {
        var audio = new AudioRollback();
        const int a = 0x400301, b = 0x40150F, volume = 0x4000FF;
        void Record(int step, int[] words) => audio.Record(new TappedNetMatch.Entry(default, [], default, step, words));
        Record(0, [a, volume, b]);
        Record(0, [a, b]);
        Record(1, [a, b]);
        Record(1, [b, a]);
        Record(2, [a]);
        Record(2, [a, a]);
        Record(3, [b, b]);
        Record(3, [b]);
        Record(4, [a]);
        Record(4, [a + 1]);
        audio.Confirm(2);
        if (audio.StepsCompared != 2 || audio.TriggersDiffer != 1)
            throw new InvalidOperationException("Partial audio confirmation lost trigger order.");
        audio.Confirm(5);
        audio.Confirm(5);
        if (audio.StepsCompared != 5 || audio.StepsDiffer != 5 || audio.TriggersDiffer != 4)
            throw new InvalidOperationException("Audio comparison lost repeated or changed register writes.");
    }

    private static void CheckPriorRequests()
    {
        static void Replay(byte[] requests, bool expectRecovery = false, bool extraFrame = false,
            bool changedPrefix = false, bool control = false)
        {
            var schedule = new RollbackEffects();
            schedule.Queued(0, [SoundMix.Running]);
            schedule.Queued(1, [SoundMix.Running, SoundMix.Request(0x29, false, 0), SoundMix.Request(0x2B, false, 0)]);
            if (extraFrame) schedule.Queued(1, [SoundMix.Running]);
            schedule.Queued(2, [SoundMix.Running]);
            if (changedPrefix) schedule.Request(0x24, false);
            schedule.Simulated(0);
            foreach (byte sound in requests) schedule.Request(sound, false);
            if (control) schedule.Request(4, true);
            schedule.Simulated(1);
            schedule.Request(0x3D, false);
            schedule.Simulated(2);
            schedule.Confirm(3);
            var next = new List<int> { SoundMix.Running };
            schedule.Queued(3, next);
            if (next.Count != (expectRecovery ? 2 : 1) || expectRecovery && next[1] != SoundMix.ResumeEffect(0x3D, 1))
                throw new InvalidOperationException("Incorrect recovery boundary after replaying earlier effects.");
        }

        Replay([0x29, 0x2B], expectRecovery: true);
        Replay([0x2B, 0x29]);
        Replay([0x29]);
        Replay([0x29, 0x2B, 0x2B]);
        Replay([0x29, 0x2B], extraFrame: true);
        Replay([0x29, 0x2B], changedPrefix: true);
        Replay([0x29, 0x2B], control: true);
    }

    private sealed class Timeline
    {
        private readonly AudioRollback _audio = new() { Output = new AudioOutputProbe() };

        internal void Simulate(int step, params byte[] effects)
        {
            foreach (byte effect in effects) _audio.Request(effect, false);
            _audio.Record(new TappedNetMatch.Entry(default, [], default, step, []));
        }

        internal void Confirm(int step) => _audio.Confirm(step);

        internal void Draw(int step, byte? effect = null, int[]? recoveries = null)
        {
            var words = new List<int> { SoundMix.Running };
            if (effect.HasValue)
            {
                Simulate(step, effect.Value);
                words.Add(SoundMix.Request(effect.Value, false, 0));
            }
            else Simulate(step);
            int before = words.Count;
            _audio.Queued(step, words);
            if (words.Count != before + (recoveries?.Length ?? 0))
                throw new InvalidOperationException("Unexpected recovery count." + _audio.Summary);
            if (recoveries != null)
            {
                for (int i = 0; i < recoveries.Length; i++)
                {
                    if (words[i + 1] != recoveries[i]) throw new InvalidOperationException("Wrong scheduled effect.");
                    _audio.Output!.RecoveryDecision(words[i + 1], "test");
                }
            }
            _audio.Output!.Rendered(words, false);
        }

        internal void Expect(string decisions, string? balance = null)
        {
            string summary = _audio.Summary;
            if (!summary.Contains($" audio_effect_schedule={decisions} ") ||
                balance != null && !summary.Contains($" {balance} "))
                throw new InvalidOperationException($"Unexpected schedule, expected {decisions}." + summary);
        }
    }
}
