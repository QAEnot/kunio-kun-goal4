using System;

namespace Kunio.Client.Audio;

internal sealed partial class SoundMix
{
    private EffectHistory? _history;

    internal void EnableEffectHistory(int frames) => _history = new EffectHistory(frames, _createVoice);

    // One slot per console frame of the separate effects path. The voice in a slot
    // belongs to the mixer and is overwritten in place after the ring wraps.
    private sealed class EffectHistory
    {
        private readonly Func<Voice> _create;
        private readonly (Voice? State, int Samples, byte Request)[] _frames;
        private int _next, _count, _quiet;
        private byte _request;
        private bool _marked;

        internal EffectHistory(int capacity, Func<Voice> create)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _create = create;
            _frames = new (Voice?, int, byte)[capacity];
        }

        internal void Clear()
        {
            _count = _quiet = 0;
            _request = 0;
            _marked = false;
        }

        internal void BeginFrame(bool running)
        {
            // The queue may fold multiple console frames into one render. A second
            // marker without a render breaks the mapping from age to sample count.
            if (_marked || !running) Clear();
            else _marked = true;
        }

        // Keep the frame before the driver sees a single effect. A second
        // request, a control or a folded frame makes the boundary ambiguous.
        internal void BeforeRequest(Voice current, int word)
        {
            if (!_marked || _request != 0 || !IsRequest(word) || (word & 511) is 0 or >= 128)
            {
                Clear();
                return;
            }
            _request = (byte)word;
            (_frames[_next].State ??= _create()).CopyFrom(current);
        }

        internal void Capture(Voice current, int samples)
        {
            if (!_marked) { Clear(); return; }
            _marked = false;
            ref var frame = ref _frames[_next];
            if (_request == 0) (frame.State ??= _create()).CopyFrom(current);
            frame.Request = _request;
            _quiet = _request == 0 ? Math.Min(_quiet + 1, _frames.Length) : 0;
            _request = 0;
            frame.Samples = samples;
            _next = (_next + 1) % _frames.Length;
            if (_count < _frames.Length) _count++;
        }

        private int Index(int age) => (_next + _frames.Length - age) % _frames.Length;

        internal Voice? At(int age, byte original, int originalAge)
        {
            if (!_marked || _request != 0 || age <= 0 || age > _count) return null;
            if (original == 0) return age <= _quiet ? _frames[Index(age)].State : null;
            if (originalAge <= 0 || originalAge > age) return null;
            if (originalAge != _quiet + 1 || _frames[Index(originalAge)].Request != original) return null;
            for (int i = age; i > originalAge; i--)
                if (_frames[Index(i)].Request != 0) return null;
            return _frames[Index(age)].State;
        }
        internal int Samples(int age) => _frames[Index(age)].Samples;
    }
}
