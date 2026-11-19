using System;
using System.Collections.Generic;
using Kunio.Game.Core;
using Kunio.Game.Presentation;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Client.Video;

/// <summary>
/// The match as the console shows it: owns the match RAM and a <see cref="ClassicPresentation"/>, runs one logic step
/// at a time and queues the frames of its NMIs (about three per step). The runner takes one frame per console frame
/// and steps again when the queue is empty, which is the pacing of the original main loop (07:C478 waits for its NMIs).
/// </summary>
public sealed class PpuFrameSource
{
    private const int Pixels = PpuFrame.Width * PpuFrame.Height;
    private readonly ClassicPresentation _presentation;
    private readonly ClassicPrgRom _rom;
    private readonly byte[] _ram;
    private readonly Queue<byte[]> _frames = new();
    private readonly Stack<byte[]> _free = new();

    public PpuFrameSource(ClassicPrgRom rom, byte[] chr, ReadOnlySpan<byte> state)
    {
        _rom = rom ?? throw new ArgumentNullException(nameof(rom));
        if (state.Length != ClassicMatch.StateSize) throw new ArgumentException($"A state is {ClassicMatch.StateSize} bytes.", nameof(state));
        _ram = state.ToArray();
        _presentation = new ClassicPresentation(chr);
        _presentation.InterruptsFromState(_ram);
    }

    public ReadOnlySpan<byte> Ram => _ram;
    public long Steps { get; private set; }
    public long Frames => _presentation.Frames;
    public int Queued => _frames.Count;

    /// <summary>One logic step with the four pad bytes; its frames join the queue.</summary>
    public void Step(ReadOnlySpan<byte> pads)
    {
        _presentation.Step(_ram, _rom, pads, Enqueue);
        Steps++;
    }

    /// <summary>Drops the queued frames (after a fast-forward).</summary>
    public void DropQueued()
    {
        while (_frames.Count > 0) _free.Push(_frames.Dequeue());
    }

    /// <summary>Takes the oldest queued frame into <paramref name="indices"/> (256×240 colour indices).</summary>
    public bool TryTake(byte[] indices)
    {
        if (_frames.Count == 0) return false;
        byte[] f = _frames.Dequeue();
        Buffer.BlockCopy(f, 0, indices, 0, Pixels);
        _free.Push(f);
        return true;
    }

    private void Enqueue(PpuFrame frame)
    {
        byte[] copy = _free.Count > 0 ? _free.Pop() : new byte[Pixels];
        Buffer.BlockCopy(frame.Pixels, 0, copy, 0, Pixels);
        _frames.Enqueue(copy);
    }
}
