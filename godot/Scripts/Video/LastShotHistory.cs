using System;
using System.Collections.Generic;
using System.IO.Compression;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Video;

// Keep the full flight and celebration, plus the second before the kick.
// Each picture says how many previous pictures it still needs on confirmation.
internal sealed class LastShotHistory
{
    private readonly List<(int KeepBefore, QueuedFrame Picture)> _frames = new();
    private int _confirmed;
    private byte[] _buffer = [];
    public readonly QueuedFrame Scratch = new();

    public void Rewind(long step)
    {
        while (_frames.Count > 0 && _frames[^1].Picture.Step >= step)
            _frames.RemoveAt(_frames.Count - 1);
        _confirmed = Math.Min(_confirmed, _frames.Count);
    }

    public void Confirm(long steps)
    {
        int remove = 0;
        while (_confirmed < _frames.Count && _frames[_confirmed].Picture.Step < steps)
        {
            // A predicted kick can disappear on rollback. Only a confirmed
            // picture can retire the beginning of the previous sequence.
            remove = Math.Max(remove, _confirmed - _frames[_confirmed].KeepBefore);
            _confirmed++;
        }
        if (remove == 0) return;
        _frames.RemoveRange(0, remove);
        _confirmed -= remove;
    }

    public void Add(long step, int keepBefore, QueuedFrame source)
    {
        int pixels = source.Width * source.Height;
        int max = BrotliEncoder.GetMaxCompressedLength(pixels);
        if (_buffer.Length < max) _buffer = new byte[max];
        if (!BrotliEncoder.TryCompress(source.Pixels.AsSpan(0, pixels), _buffer, out int size, quality: 1, window: 20))
            throw new InvalidOperationException("Cannot compress replay frame.");
        var picture = new QueuedFrame { Step = step, Pixels = _buffer.AsSpan(0, size).ToArray() };
        picture.CopyDetails(source);
        _frames.Add((keepBefore, picture));
    }

    public QueuedFrame? Read(GoalReplay replay)
    {
        // The lead-in pictures predate the final kick and may have been
        // recorded under a longer window. Read by distance from the end.
        int slot = _frames.Count - replay.Length + replay.Index;
        if ((uint)slot >= _frames.Count) return null;
        var source = _frames[slot].Picture;
        int pixels = source.Width * source.Height;
        Scratch.EnsureCapacity(pixels);
        if (!BrotliDecoder.TryDecompress(source.Pixels, Scratch.Pixels, out int size) || size != pixels) return null;
        Scratch.CopyDetails(source);
        return Scratch;
    }
}
