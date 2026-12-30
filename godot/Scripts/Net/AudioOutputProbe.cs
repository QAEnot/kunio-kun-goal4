using System;
using System.Collections.Generic;
using System.Linq;
using Kunio.Client.Audio;

namespace Kunio.Client.Net;

/// <summary>Network smoke only. Compare the final simulation with what actually reached PushFrame.
/// A trimmed picture can move its words to another frame, so keep their original step separately.</summary>
internal sealed class AudioOutputProbe
{
    private sealed class Step
    {
        public int[]? FirstRequests;
        public int[] Requests = [];
        public int[]? FirstWrites, ConfirmedWrites;
        public readonly List<int> PlayedRequests = new(), PlayedWrites = new();
        public bool Combined, Rendered, UsedHardware, UsedSeparate;
        public RollbackEffects.Decision? Schedule;
    }

    private readonly Dictionary<int, Step> _steps = new();
    private readonly Queue<(int Step, int Word)> _queue = new();
    private readonly List<int> _pending = new();
    private int _lastRendered = -1;
    private int _combinedFrames, _frames;
    private int _compared, _changed, _first, _final, _combined;
    private int _requestChanges, _different, _predicted, _extra, _missing, _music, _undrawn;
    private int _skippedEffects, _predictedEffects;
    private string? _firstMissing;
    private int _resumeCommands, _resumes;
    private readonly Queue<(int Word, string Reason)> _decisions = new();
    private readonly List<string> _recovery = new();
    private readonly List<(int Source, int Sound, Step Item)> _schedule = new();
    private readonly int[] _effectBalance = new int[128];
    private readonly int[] _musicBalance = new int[256];

    private Step At(int step)
    {
        if (!_steps.TryGetValue(step, out var item)) _steps[step] = item = new Step();
        return item;
    }

    public void Request(byte sound, bool music) => _pending.Add(sound | (music ? 256 : 0));
    public void ResetPending() => _pending.Clear();

    public void Simulated(int step)
    {
        if (step >= 0)
        {
            var item = At(step);
            item.Requests = _pending.ToArray();
            item.FirstRequests ??= item.Requests;
        }
        ResetPending();
    }

    public void Confirmed(int step, int[] first, int[] last)
    {
        var item = At(step);
        item.FirstWrites = first;
        item.ConfirmedWrites = last;
    }

    public void Queued(long step, List<int> words)
    {
        foreach (int word in words) _queue.Enqueue((checked((int)step), word));
    }

    internal void RecoveryDecision(int word, string reason) => _decisions.Enqueue((word, reason));

    internal void Decided(int step, RollbackEffects.Decision decision)
    {
        // A rollback can revisit an already excluded step and invalidate later
        // quiet steps. Preserve the request or control that caused that exclusion.
        if (decision.Reason == "no-history" && _steps.GetValueOrDefault(decision.At)?.Schedule is { } cause)
            decision = cause;
        if (_steps.TryGetValue(step, out var item)) item.Schedule = decision;
        else
        {
            // A confirmed step can retire while a later request in its group
            // still awaits confirmation. Update the sample without reopening it.
            foreach (var sample in _schedule)
                if (sample.Source == step && sample.Item.Schedule?.Reason == "waiting")
                    sample.Item.Schedule = decision;
        }
    }

    private string ScheduleSummary()
    {
        if (_schedule.Count == 0) return "none";
        return string.Join(",", _schedule.Select(sample =>
        {
            string source = $"{sample.Source}/{sample.Sound:X2}";
            if (sample.Item.Schedule is not { } decision) return source + "/unobserved";
            if (decision.ShiftedFrom is int from)
                return sample.Sound == decision.Sound ? $"{source}/shifted/{from}" : $"{source}/queued/{decision.At}";
            string id = decision.Sound.HasValue ? $"/{decision.Sound:X2}" : "";
            return $"{source}/{decision.Reason}/{decision.At}{id}";
        }));
    }

    public void Rendered(List<int> words, bool combined, bool paused = false, int resumes = 0)
    {
        _resumes = resumes;
        _frames++;
        if (combined) _combinedFrames++;
        foreach (int word in words)
        {
            if (!_queue.TryDequeue(out var queued) || queued.Word != word)
                throw new InvalidOperationException("Network frame compaction changed audio word order.");
            _lastRendered = queued.Step;
            var item = At(queued.Step);
            item.Rendered = true;
            item.UsedHardware |= combined;
            item.UsedSeparate |= !combined && !paused;
            if (SoundMix.IsResumeEffect(word))
            {
                if (!_decisions.TryDequeue(out var decision) || decision.Word != word)
                    throw new InvalidOperationException("Missing or reordered effect recovery decision.");
                _resumeCommands++;
                if (_recovery.Count < 8)
                    _recovery.Add($"{queued.Step}/{(byte)word:X2}/{(byte)(word >> 8)}/{decision.Reason}");
            }
            else if (SoundMix.IsRequest(word)) item.PlayedRequests.Add(word & 511);
            else if (word >= 0)
            {
                item.PlayedWrites.Add(word);
                item.Combined |= combined;
            }
        }
        Retire();
    }

    // Either confirmation or playback can arrive first. Exclude the last step until all
    // of its frames have been consumed. Keep only the outstanding window of observations.
    private void Retire()
    {
        foreach (var (step, item) in _steps)
        {
            if (step >= _lastRendered || item.ConfirmedWrites == null || item.FirstRequests == null) continue;
            _steps.Remove(step);
            _compared++;
            if (!item.FirstWrites!.AsSpan().SequenceEqual(item.ConfirmedWrites))
            {
                _changed++;
                if (item.Rendered && item.PlayedWrites.SequenceEqual(item.FirstWrites!)) _first++;
                if (item.Rendered && item.PlayedWrites.SequenceEqual(item.ConfirmedWrites)) _final++;
                if (item.Combined) _combined++;
            }
            if (!item.Requests.AsSpan().SequenceEqual(item.FirstRequests)) _requestChanges++;
            if (item.PlayedRequests.SequenceEqual(item.Requests)) continue;
            _different++;
            bool predicted = item.Rendered && item.PlayedRequests.SequenceEqual(item.FirstRequests);
            if (predicted) _predicted++;
            if (!item.Rendered) _undrawn++;
            if (!item.PlayedRequests.Where(IsMusic).SequenceEqual(item.Requests.Where(IsMusic)))
            {
                _music++;
                foreach (int id in item.PlayedRequests.Where(IsMusic)) _musicBalance[id & 255]++;
                foreach (int id in item.Requests.Where(IsMusic)) _musicBalance[id & 255]--;
            }
            // A one-step shift counts on both steps but cancels out in the per-effect balance.
            var expected = item.Requests.Where(IsEffect).ToList();
            foreach (int id in item.PlayedRequests)
            {
                if (!IsEffect(id) || expected.Remove(id)) continue;
                _extra++;
                _effectBalance[id]++;
            }
            _missing += expected.Count;
            if (!item.Rendered) _skippedEffects += expected.Count;
            if (predicted)
            {
                _predictedEffects += expected.Count;
                foreach (int id in expected)
                    if (_schedule.Count < 8) _schedule.Add((step, id, item));
            }
            if (predicted && expected.Count != 0 && _firstMissing == null)
            {
                string path = item.UsedHardware ? (item.UsedSeparate ? "mixed" : "combined")
                    : item.UsedSeparate ? "separate" : "paused";
                _firstMissing = $"step-{step}/id-{expected[0]:X2}/{path}";
            }
            foreach (int id in expected) _effectBalance[id]--;
        }
    }

    public string Summary =>
        $" audio_output_compared={_compared} audio_changed={_changed} audio_sent_first={_first} audio_sent_final={_final}" +
        $" audio_changed_combined={_combined} audio_combined_frames={_combinedFrames}/{_frames}" +
        $" audio_request_changes={_requestChanges} audio_request_mismatch={_different} audio_request_predicted={_predicted}" +
        $" audio_undrawn_mismatch={_undrawn}" +
        $" audio_effect_extra={_extra} audio_effect_missing={_missing} audio_music_mismatch={_music}" +
        $" audio_missing_undrawn={_skippedEffects} audio_missing_predicted={_predictedEffects}" +
        $" audio_first_missing_prediction={_firstMissing ?? "none"} audio_resume_commands={_resumeCommands} audio_effect_resumed={_resumes}" +
        $" audio_resume_decisions={(_recovery.Count == 0 ? "none" : string.Join(",", _recovery))}" +
        $" audio_effect_schedule={ScheduleSummary()}" +
        $" audio_effect_net_extra={_effectBalance.Where(n => n > 0).Sum()} audio_effect_net_missing={-_effectBalance.Where(n => n < 0).Sum()}" +
        $" audio_music_net_extra={_musicBalance.Where(n => n > 0).Sum()} audio_music_net_missing={-_musicBalance.Where(n => n < 0).Sum()}";

    private static bool IsMusic(int id) => (id & 256) != 0;
    private static bool IsEffect(int id) => id is > 0 and < 128;

    public static void Check()
    {
        // A corrected effect, a repeated effect and an unchanged music request share a compacted frame.
        var probe = new AudioOutputProbe();
        probe.Request(1, false);
        probe.Request(1, false);
        probe.Simulated(0);
        probe.Request(2, false);
        probe.Simulated(0);
        probe.Confirmed(0, [1], [2]);
        probe.Request(4, true);
        probe.Simulated(1);
        probe.Confirmed(1, [], []);
        int effect = SoundMix.Request(1, false, 4), music = SoundMix.Request(4, true, 4);
        probe.Queued(0, [SoundMix.Running, effect, effect, 1]);
        probe.Queued(1, [music]);
        probe.Rendered([SoundMix.Running, effect, effect, 1, music], false);
        probe.Queued(2, [SoundMix.Paused]);
        probe.Rendered([SoundMix.Paused], false);
        if (probe._compared != 2 || probe._changed != 1 || probe._first != 1 || probe._final != 0 ||
            probe._requestChanges != 1 || probe._different != 1 || probe._predicted != 1 || probe._extra != 2 || probe._missing != 1 ||
            probe._music != 0 || probe._effectBalance[1] != 2 || probe._effectBalance[2] != -1 ||
            probe._predictedEffects != 1 || probe._skippedEffects != 0 || probe._firstMissing != "step-0/id-02/separate")
            throw new InvalidOperationException("Network audio diagnostics failed." + probe.Summary);

        // Confirmation may arrive after playback. A shifted effect is not a net loss.
        var late = new AudioOutputProbe();
        late.Request(1, false);
        late.Simulated(0);
        late.Simulated(1);
        late.Queued(1, [effect]);
        late.Rendered([effect], true);
        late.Confirmed(0, [], []);
        late.Confirmed(1, [], []);
        late.Queued(2, [SoundMix.Running]);
        late.Rendered([SoundMix.Running], true);
        if (late._compared != 2 || late._different != 2 || late._undrawn != 1 || late._predicted != 0 ||
            late._effectBalance[1] != 0 || late._missing != 1 || late._extra != 1 || late._skippedEffects != 1)
            throw new InvalidOperationException("Late network audio accounting failed." + late.Summary);
    }
}
