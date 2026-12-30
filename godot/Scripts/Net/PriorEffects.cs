using System;
using System.Collections.Generic;
using Kunio.Client.Audio;

namespace Kunio.Client.Net;

// Only the first frame of a complete step may contain the original request.
// Keep the spacing in console frames so the driver can replay the exact interval.
internal sealed class PriorEffects
{
    private readonly List<byte> _requests = new();
    private int _from, _at;
    private long _originalFrame;
    private bool _completeBefore;
    private byte? _earlier;
    internal int FramesPerStep { get; }

    internal PriorEffects(int framesPerStep)
    {
        if (framesPerStep is < 1 or > 3) throw new ArgumentOutOfRangeException(nameof(framesPerStep));
        FramesPerStep = framesPerStep;
    }

    internal readonly record struct Insertion(int Step, long Frame, byte Sound, byte Original, bool First, int Gap);
    internal Insertion? Extra { get; private set; }
    internal int Through => _at;
    internal bool HasEarlier => _earlier.HasValue;
    internal bool Contains(byte sound) => _requests.Contains(sound);

    internal void Remember(int from, int step, long frame, bool completeBefore, List<int> words, int insert)
    {
        _from = from;
        _at = step;
        _originalFrame = frame;
        _completeBefore = completeBefore;
        for (int i = insert; i < words.Count; i++)
            if (SoundMix.IsRequest(words[i])) _requests.Add((byte)words[i]);
    }

    internal bool Matches(int step, List<byte> pending, int drawn, long frame)
    {
        if (_requests.Count == 0 || step < _from || step > _at) return false;
        Extra = null;
        if (step < _at)
        {
            _earlier = null;
            if (pending.Count == 0) return true;
            if (step != _at - 1 || !_completeBefore || pending.Count != 1 ||
                _requests.Count != 1 || pending[0] == _requests[0]) return false;
            // Do not schedule until the next simulated step proves the
            // original request was preserved at its original time.
            _earlier = pending[0];
            return true;
        }
        if (_earlier is byte before)
        {
            if (Single(step, drawn, frame) is not byte original || pending.Count != 1 || pending[0] != original)
                return false;
            Extra = new(step - 1, _originalFrame - FramesPerStep, before, original, true, FramesPerStep);
            return true;
        }
        if (pending.Count == 2 && pending[0] != pending[1] &&
            Single(step, drawn, frame) is byte same && pending.Contains(same))
        {
            bool first = pending[1] == same;
            Extra = new(step, _originalFrame, pending[first ? 0 : 1], same, first, 0);
            return true;
        }
        if (pending.Count != _requests.Count) return false;
        for (int i = 0; i < _requests.Count; i++)
            if (_requests[i] != pending[i]) return false;
        return true;
    }

    internal byte? Single(int step, int drawn, long frame) =>
        step == _at && _requests.Count == 1 && frame == StartFrame(drawn + 1) ? _requests[0] : null;

    private long StartFrame(int step) => _originalFrame + ((long)step - _at) * FramesPerStep;

    // Check each boundary, including the wait between partial and final confirmation.
    // A short step followed by a long one could otherwise pass a total-length check.
    internal bool AcceptsFrame(int step, long frame, bool first)
    {
        if (_requests.Count == 0 && Extra == null) return true;
        long offset = frame - StartFrame(step);
        return first ? offset == 0 : offset > 0 && offset < FramesPerStep;
    }

    internal void Confirm(int confirmed) { if (_at < confirmed) _requests.Clear(); }
    internal void Clear()
    {
        _requests.Clear();
        _earlier = null;
        Extra = null;
    }
}
