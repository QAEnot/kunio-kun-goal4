using System;
using System.Collections.Generic;
using System.Threading;

namespace Kunio.Client.Video;

/// <summary>One producer publishes finished pictures after their audio writes. The main thread
/// consumes audio at the console rate and selects pictures at the host display rate.
/// Only the ready queue and pool cross threads. Drain and trim require an idle producer.</summary>
internal sealed class PpuFrameQueue
{
    private readonly Queue<QueuedFrame> _frames = new();
    private readonly Stack<QueuedFrame> _free = new();
    private QueuedFrame? _first, _latest;
    private long _lastRegularStep = -1;
    private bool _deferred, _overloaded, _previousBurst;
    private int _consumed;

    internal object Sync { get; } = new();
    internal int Count { get { lock (Sync) return _frames.Count; } }
    internal bool HasReady => _frames.Count != 0; // WaitFrame holds Sync.
    internal int WaitingForDisplay => _latest == null ? 0 : 1;
    internal long PresentedStep { get; private set; } = -1;
    internal bool Previewing => PresentedStep != _lastRegularStep;
    internal long StepStartedAt { get; private set; }

    internal QueuedFrame Rent()
    {
        lock (Sync)
            if (_free.TryPop(out var frame)) return frame;
        return new QueuedFrame();
    }

    internal void Release(QueuedFrame f)
    {
        f.Writes.Clear();
        lock (Sync) _free.Push(f);
    }

    internal void Publish(QueuedFrame frame)
    {
        lock (Sync)
        {
            _frames.Enqueue(frame);
            Monitor.PulseAll(Sync);
        }
    }

    internal QueuedFrame? Take()
    {
        lock (Sync) return _frames.TryDequeue(out var frame) ? frame : null;
    }

    internal void Drain(List<int>? writes)
    {
        ClearDisplay();
        while (_frames.Count > 0)
        {
            QueuedFrame f = _frames.Dequeue();
            writes?.AddRange(f.Writes);
            Release(f);
        }
    }

    // Network steps run synchronously. Compact the finished queue once per burst.
    // The next retained frame owns all intervening writes in their original order.
    internal int TrimNetworkBurst(int due, List<int> skipped, (int Width, int Height)? spareCanvas = null)
    {
        int count = _frames.Count;
        int drops = NetFrameQueue.Drops(count, due);
        if (drops == 0) return 0;
        // A batch can arrive on the tick itself. With room before the next tick,
        // rescue one discarded picture from this same batch for the current upload.
        var extra = due == 1 && spareCanvas is { } size
            ? ExtraEndpoint(size.Width, size.Height, sameBatch: true) : null;
        // A step has at most three pictures. Older frames cannot win any of
        // the six available slots, even after an unusually long stall.
        int tail = Math.Min(count, NetFrameQueue.Limit * 3);
        Span<long> steps = stackalloc long[tail];
        Span<bool> keep = stackalloc bool[tail];
        int index = tail - count;
        foreach (QueuedFrame frame in _frames)
        {
            if (index >= 0) steps[index] = frame.Step;
            index++;
        }
        NetFrameQueue.Select(steps, _lastRegularStep, count - drops, keep);
        skipped.Clear();
        for (int i = tail - count; i < tail; i++)
        {
            QueuedFrame f = _frames.Dequeue();
            if (i < 0 || !keep[i])
            {
                skipped.AddRange(f.Writes);
                if (f == extra)
                {
                    f.Writes.Clear();
                    _first = f;
                }
                else Release(f);
                continue;
            }
            if (skipped.Count != 0)
            {
                f.Writes.InsertRange(0, skipped);
                skipped.Clear();
            }
            _frames.Enqueue(f);
        }
        return drops;
    }

    internal void ClearDisplay()
    {
        if (_first != null) Release(_first);
        if (_latest != null) Release(_latest);
        _first = _latest = null;
        _deferred = _overloaded = _previousBurst = false;
        _consumed = 0;
        PresentedStep = _lastRegularStep = -1;
    }

    // Synchronous network producer only. The next trim shows at most the newest
    // three steps (the last due picture and two later ticks). Borrow the preceding
    // endpoint on a spare callback. Leave ownership, audio and the selection key
    // _lastRegularStep untouched so the next trim packs exactly the same writes.
    internal QueuedFrame? BorrowNetworkEndpoint(int width, int height)
    {
        var frame = ExtraEndpoint(width, height, sameBatch: false);
        if (frame != null) (PresentedStep, StepStartedAt) = (frame.Step, frame.At);
        return frame;
    }

    private QueuedFrame? ExtraEndpoint(int width, int height, bool sameBatch)
    {
        if (_latest != null || _first != null || Previewing || _frames.Count <= NetFrameQueue.Limit ||
            _frames.Count > NetFrameQueue.Limit * 3) return null;

        // The last upload can be the halftime screen. All pending pictures must
        // belong to the field at the current resolution, including the head.
        QueuedFrame? previous = null, second = null, third = null, fourth = null;
        foreach (QueuedFrame frame in _frames)
        {
            if (!frame.Field || frame.Width != width || frame.Height != height) return null;
            if (previous != null && previous.Step != frame.Step)
            {
                if (frame.Step < previous.Step) return null;
                (fourth, third, second) = (third, second, previous);
            }
            previous = frame;
        }
        if (fourth == null || fourth.Step <= PresentedStep || fourth.Step + 3 != previous!.Step) return null;
        if (sameBatch && fourth.At != previous.At) return null;
        return fourth;
    }

    // Audio always follows the console clock. The main thread can keep one distinct
    // field step for a spare render callback without re-running it or its audio.
    internal bool ConsumeFrame(List<int> writes)
    {
        writes.Clear();
        QueuedFrame? frame = Take();
        if (frame == null) return false;
        writes.AddRange(frame.Writes);
        _consumed++;
        if (_latest != null)
        {
            bool continuous = frame.Field && _latest.Field && frame.Width == _latest.Width && frame.Height == _latest.Height;
            bool newer = frame.Step != _latest.Step;
            if (!continuous || (newer && (_deferred || _first != null)) || (_previousBurst && _consumed > 1))
            {
                // Consecutive bursts, a third step or a new step before the spare
                // callback mean overload. Don't defer across transitions either.
                if (_first != null) Release(_first);
                _first = null;
                _overloaded = true;
            }
            if (newer && !_overloaded && _latest.Step != PresentedStep)
                _first = _latest;
            else Release(_latest);
        }
        _deferred = false;
        _latest = frame;
        return true;
    }

    private bool NextStepDiffers(long step)
    {
        lock (Sync) return _frames.TryPeek(out var next) && next.Step != step;
    }

    // Once per render callback, including those with no new console frame due.
    internal QueuedFrame? TakeForDisplay(bool recovering)
    {
        _previousBurst = _consumed > 1;
        _consumed = 0;
        _overloaded = false;
        // After a network trim a newer step can already be queued for the
        // next tick. Do not defer the current endpoint into that collision.
        // When the next tick repeats the same step, the spare slot is safe.
        // A single-tick trim only has a pair when we reserved a spare callback.
        // A missed spare is handled by the normal _deferred overtake above.
        if (recovering && _previousBurst && _first != null && NextStepDiffers(_latest!.Step))
        {
            Release(_first);
            _first = null;
        }
        QueuedFrame? frame = _first ?? _latest;
        if (frame == null) return null;
        _deferred = _first != null;
        _first = null;
        if (!_deferred) _latest = null;
        (PresentedStep, StepStartedAt) = (frame.Step, frame.At);
        if (!(recovering && !_previousBurst && _deferred)) _lastRegularStep = frame.Step;
        return frame;
    }
}
