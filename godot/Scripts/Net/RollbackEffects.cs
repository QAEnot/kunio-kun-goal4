using System;
using System.Collections.Generic;
using Kunio.Client.Audio;

namespace Kunio.Client.Net;

// An effect may appear after we drew its step. A separate effects driver needs the
// corrected requests in simulation order, including their spacing in console frames.
internal sealed class RollbackEffects
{
    internal readonly record struct Decision(string Reason, int At, byte? Sound = null, int? ShiftedFrom = null);
    internal Action<int, Decision>? Trace { get; set; }

    // First console frame of each eligible unconfirmed step. Several frames may share a step.
    private readonly Dictionary<int, (long Frame, bool ReplayedQuiet)> _quiet = new();
    private readonly List<byte> _pending = new();
    private readonly List<(int Step, byte Sound, long Frame)> _missing = new();
    private readonly PriorEffects _prior;
    private (int From, int Through, byte Sound)? _removed;
    private bool _control;
    private int _drawn = -1, _confirmed;
    private long _frame;

    internal RollbackEffects(int framesPerStep = 1) => _prior = new PriorEffects(framesPerStep);

    internal void Request(byte sound, bool music)
    {
        if (music || sound is 0 or >= 128) _control = true;
        else _pending.Add(sound);
    }

    internal void Simulated(int step)
    {
        if (step < 0) { Reset(); return; }
        if (step <= _drawn) ReplacePrediction(step);
        ResetPending();
    }

    private void ReplacePrediction(int step)
    {
        while (_missing.Count > 0 && _missing[^1].Step >= step) _missing.RemoveAt(_missing.Count - 1);
        if (_removed is { } old && step <= old.From) _removed = null;
        if (_control) { Block(new("corrected-control", step)); return; }
        if (!_quiet.TryGetValue(step, out var time))
        {
            if (_prior.Matches(step, _pending, _drawn, _frame))
            {
                if (_prior.Extra is { } extra) Trace?.Invoke(extra.Step, new("waiting", step));
                return;
            }
            // Only a single, now absent request can be paired. Require one
            // console frame per step through the end of the original prediction.
            if (_prior.FramesPerStep == 1 && !_prior.HasEarlier && _pending.Count == 0 &&
                _prior.Single(step, _drawn, _frame) is byte removed)
            {
                _removed = (step, _drawn, removed);
                return;
            }
            Block(new("no-history", step));
            return;
        }
        _quiet[step] = (time.Frame, _pending.Count == 0);
        if ((_prior.Extra != null || SeparateHits) && _pending.Count != 0) { Block(new("ambiguous", step)); return; }
        foreach (byte sound in _pending)
        {
            if (Contains(sound) && !CanPair(step, sound)) { Invalidate(new("repeated-id", step, sound)); return; }
            _missing.Add((step, sound, time.Frame));
        }
        if (_pending.Count != 0) Trace?.Invoke(step, new("waiting", step));
    }

    private bool SeparateHits => _missing.Count == 2 && _missing[0].Sound == _missing[1].Sound;

    // Both hits must be absent from the original output. Require a replayed
    // quiet step between them and exact boundaries through the last queued frame.
    private bool CanPair(int step, byte sound)
    {
        if (_removed != null || _prior.Contains(sound) || _pending.Count != 1 || _missing.Count != 1) return false;
        var first = _missing[0];
        if (step <= first.Step + 1) return false;
        long expected = first.Frame;
        for (int i = first.Step; i <= _drawn; i++)
        {
            if (!_quiet.TryGetValue(i, out var time) || time.Frame != expected) return false;
            if (i > first.Step && i < step && !time.ReplayedQuiet) return false;
            expected += _prior.FramesPerStep;
        }
        return _frame == expected;
    }

    private bool Contains(byte sound)
    {
        if (_prior.Extra?.Sound == sound) return true;
        foreach (var effect in _missing)
            if (effect.Sound == sound) return true;
        return false;
    }

    internal void Confirm(int confirmed)
    {
        if (confirmed < _confirmed) Reset();
        _prior.Confirm(confirmed);
        foreach (int step in _quiet.Keys)
            if (step < confirmed) _quiet.Remove(step);
        _confirmed = confirmed;
    }

    internal void Queued(int step, List<int> words)
    {
        bool first = step != _drawn;
        if (_removed is { } old && (_missing.Count == 0 || !first))
            Invalidate(new("request", old.From, old.Sound));
        if (!_prior.AcceptsFrame(step, _frame, first)) Invalidate(new("subframe", step));
        if (first && step != _drawn + 1) Invalidate(new("gap", step)); // skipped steps stay quiet
        _drawn = step;
        long frame = _frame++;
        int insert = words.Count;
        for (int i = 0; i < words.Count; i++)
        {
            int word = words[i];
            if (word is SoundMix.Paused or SoundMix.Replay)
            {
                Block(new(word == SoundMix.Paused ? "pause" : "replay", step));
                return;
            }
            if (!SoundMix.IsRequest(word)) continue;
            if ((word & 511) is 0 or >= 128 || Contains((byte)word))
            {
                string reason = (word & 256) != 0 ? "music" : (byte)word is 0 or >= 128 ? "control" : "same-id";
                Block(new(reason, step, (byte)word));
                return;
            }
            if (insert == words.Count) insert = i;
        }

        // Wait for all missing requests to be confirmed. Restore the previous frame's
        // driver state before any new effects compete for channels in this frame.
        if (first && _prior.Extra is { } extra && _prior.Through < _confirmed && step > _prior.Through)
        {
            if (frame - extra.Frame > byte.MaxValue) { Invalidate(new("too-old", step)); return; }
            words.Insert(insert, SoundMix.ResumeAtRequest(extra.Sound, (byte)(frame - extra.Frame),
                extra.Original, extra.Gap, extra.First));
            Invalidate(new("previous-recovery", step), delivered: true);
        }
        else if (first && _missing.Count > 0 && _missing[^1].Step < _confirmed && step > _missing[^1].Step)
        {
            if (frame - _missing[0].Frame > byte.MaxValue) Invalidate(new("too-old", step));
            else QueueRecovery(words, insert, frame);
        }
        else if (insert < words.Count) EndQuietInterval(step, first, words, insert);
        else if (first && step >= _confirmed) _quiet[step] = (frame, false);
    }

    private void EndQuietInterval(int step, bool first, List<int> words, int insert)
    {
        // _quiet is a contiguous suffix. Gaps and controls clear it, and
        // confirmation removes only its oldest steps.
        int from = step - _quiet.Count;
        long frame = _frame - 1;
        bool completeBefore = _quiet.TryGetValue(step - 1, out var previous) && frame - previous.Frame == _prior.FramesPerStep;
        bool remember = first && step >= _confirmed && _missing.Count == 0 && _prior.Extra == null;
        Block(new("request", step, (byte)words[insert]));
        if (!remember) return;
        _prior.Remember(from, step, frame, completeBefore, words, insert);
    }

    private void QueueRecovery(List<int> words, int insert, long frame)
    {
        if (_removed is { } old)
        {
            // Only two distinct requests on the same corrected step qualify.
            // Never play the earlier ID a second time, in either request order.
            if (_missing.Count != 2 || _missing[0].Step != _missing[1].Step ||
                _missing[0].Step > old.Through || !Contains(old.Sound))
            {
                Invalidate(new("request", old.From, old.Sound));
                return;
            }
            var extra = _missing[_missing[0].Sound == old.Sound ? 1 : 0];
            words.Insert(insert, SoundMix.ResumeEffect(extra.Sound, (byte)(frame - extra.Frame), independent: true));
        }
        else InsertSequence(words, insert, frame);
        Invalidate(new("previous-recovery", _drawn), delivered: true);
    }

    private void InsertSequence(List<int> words, int insert, long frame)
    {
        for (int i = 0; i < _missing.Count; i++)
        {
            var effect = _missing[i];
            words.Insert(insert + i, SoundMix.ResumeEffect(effect.Sound, (byte)(frame - effect.Frame),
                more: i + 1 < _missing.Count));
        }
    }

    internal void ResetPending()
    {
        _pending.Clear();
        _control = false;
    }

    internal void Reset()
    {
        Invalidate(new("reset", _drawn));
        ResetPending();
        _drawn = -1;
        _confirmed = 0;
    }

    // A request or control also excludes its own step, even if it never entered _quiet.
    private void Block(Decision barrier)
    {
        Trace?.Invoke(barrier.At, barrier);
        Invalidate(barrier);
    }

    private void Invalidate(Decision barrier, bool delivered = false)
    {
        if (Trace != null)
        {
            foreach (int step in _quiet.Keys) Trace(step, barrier);
            if (_prior.Extra is { } extra)
                Trace(extra.Step, delivered ? new("queued", barrier.At) : barrier);
            // Confirmed members may have left _quiet while the rest were still pending.
            foreach (var effect in _missing)
                Trace(effect.Step, delivered ? new("queued", barrier.At, _removed?.Sound, _removed?.From) : barrier);
        }
        _missing.Clear();
        _removed = null;
        _prior.Clear();
        _quiet.Clear();
    }
}
