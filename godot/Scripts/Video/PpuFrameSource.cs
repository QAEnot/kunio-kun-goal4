using System;
using System.Collections.Generic;
using Kunio.Game.Core;
using Kunio.Game.Presentation;
using Kunio.Game.Presentation.Modern;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Client.Video;

/// <summary>
/// The match as the console shows it: owns the match RAM and a <see cref="ClassicPresentation"/>, runs one logic step
/// at a time and queues the frames of its NMIs (about three per step). The runner takes one frame per console frame
/// and steps again when the queue is empty, which is the pacing of the original main loop (07:C478 waits for its NMIs).
/// Every queued frame also carries the APU writes of its NMI: Core calls the sink (which queues the frame) and then the
/// sound driver, so a write belongs to the frame queued last. Writes made while no frame of this step is queued yet
/// (sound requests from the step's logic) are carried into the next frame. Each write is <c>address &lt;&lt; 8 | value</c>.
/// </summary>
public sealed class PpuFrameSource
{
    private const int MaxPixels = PpuFrame.Width * PpuFrame.Height;
    private readonly int _pixels;
    private readonly bool _modern;
    private readonly ClassicPresentation _presentation;
    private readonly ClassicPrgRom _rom;
    private readonly byte[] _ram;
    private readonly Queue<Frame> _frames = new();
    private readonly Stack<Frame> _free = new();
    private readonly ClassicApu _apu = new();
    private readonly List<int> _carry = new();
    private List<int> _writeTarget;

    /// <param name="view">The modern view (E11.e): frames are <see cref="ModernView"/> frames for this rule (16:9 or 4:3),
    /// and the rule is the match's visibility rule (E11.g). Null: the console's 256 × 240 frames, Classic rule.</param>
    public PpuFrameSource(ClassicPrgRom rom, byte[] chr, ReadOnlySpan<byte> state, ClassicViewRule? view = null)
    {
        _rom = rom ?? throw new ArgumentNullException(nameof(rom));
        if (state.Length != ClassicMatch.StateSize) throw new ArgumentException($"A state is {ClassicMatch.StateSize} bytes.", nameof(state));
        _ram = state.ToArray();
        _presentation = new ClassicPresentation(chr);
        (_modern, _pixels) = Modern(_presentation, view);
        _presentation.InterruptsFromState(_ram);
        _writeTarget = _carry;
        _apu.Write = (address, value) => _writeTarget.Add(address << 8 | value);
        // A capture has no APU state: start from the power-on writes (07:FDC2..FDCB). Assumption: the driver's last
        // $4015 write before the capture was $0F (every request ends with it, 00:809E), which is what the console has.
        _carry.Add(0x4017 << 8 | 0x40);
        _carry.Add(0x4015 << 8 | 0x0F);
    }

    /// <summary>
    /// The game from power-on (E4.8): RAM zero, then the reset handler and runtime setup (<see cref="ClassicPowerOn"/>)
    /// with their NMIs drawn by the presentation (the first palette upload) and dropped; the first <see cref="Step"/> is
    /// the first main-loop pass, on the title screen. The same setup as MesenStartScreensTests (pixel-identical with
    /// Mesen along three menu routes).
    /// </summary>
    public static PpuFrameSource PowerOn(ClassicPrgRom rom, byte[] chr, ClassicViewRule? view = null) => new(rom, chr, view);

    private PpuFrameSource(ClassicPrgRom rom, byte[] chr, ClassicViewRule? view)
    {
        _rom = rom ?? throw new ArgumentNullException(nameof(rom));
        _ram = new byte[ClassicMatch.StateSize];
        _presentation = new ClassicPresentation(chr);
        (_modern, _pixels) = Modern(_presentation, view);
        _writeTarget = _carry;
        _apu.Write = (address, value) => _writeTarget.Add(address << 8 | value);
        _presentation.PowerOn(_ram, rom, null, _apu);                       // its APU writes go to the first frame (E4.11)
    }

    private static (bool, int) Modern(ClassicPresentation presentation, ClassicViewRule? view)
    {
        if (view is not { } rule) return (false, MaxPixels);
        presentation.Field = new FieldLayer();
        presentation.Sprites = new SpriteLayer();
        presentation.StepState.ViewRule = rule;
        presentation.ConsoleFieldLines = false;                             // the view draws them (E11.f)
        return (true, ModernView.Width(rule) * ModernView.Height(rule));
    }

    /// <summary>Frame size in pixels: <see cref="ModernView"/>'s for the modern view, else 256 × 240.</summary>
    public int Width => _modern ? ModernView.Width(_presentation.StepState.ViewRule) : PpuFrame.Width;
    public int Height => _modern ? ModernView.Height(_presentation.StepState.ViewRule) : PpuFrame.Height;

    public ReadOnlySpan<byte> Ram => _ram;

    /// <summary>The PPU state of the presentation (client video options such as <c>SpriteLimit</c>, E4.7.b).</summary>
    public PpuState Ppu => _presentation.State;
    public long Steps { get; private set; }
    public long Frames => _presentation.Frames;
    public int Queued => _frames.Count;

    /// <summary>One logic step with the four pad bytes; its frames join the queue.</summary>
    public void Step(ReadOnlySpan<byte> pads)
    {
        _presentation.Step(_ram, _rom, pads, Enqueue, _apu);
        Steps++;
    }

    /// <summary>Drops the queued frames (after a fast-forward); their APU writes are appended to
    /// <paramref name="writes"/> so the synth state follows the skipped frames.</summary>
    public void DropQueued(List<int>? writes = null)
    {
        while (_frames.Count > 0) Release(_frames.Dequeue(), writes);
        if (writes != null) writes.AddRange(_carry);
        _carry.Clear();
        _writeTarget = _carry;
    }

    /// <summary>Takes the oldest queued frame into <paramref name="indices"/> (<see cref="Width"/> × <see cref="Height"/> colour indices) and its APU
    /// writes into <paramref name="writes"/> (cleared first).</summary>
    public bool TryTake(byte[] indices, List<int>? writes = null)
    {
        writes?.Clear();
        if (_frames.Count == 0) return false;
        Frame f = _frames.Dequeue();
        Buffer.BlockCopy(f.Pixels, 0, indices, 0, _pixels);
        Release(f, writes);
        return true;
    }

    private void Release(Frame f, List<int>? writes)
    {
        writes?.AddRange(f.Writes);
        if (ReferenceEquals(_writeTarget, f.Writes)) _writeTarget = _carry;
        f.Writes.Clear();
        _free.Push(f);
    }

    private void Enqueue(PpuFrame frame)
    {
        Frame f = _free.Count > 0 ? _free.Pop() : new Frame(_pixels);
        if (_modern) ModernView.Compose(_presentation, frame, f.Pixels);
        else Buffer.BlockCopy(frame.Pixels, 0, f.Pixels, 0, _pixels);
        f.Writes.AddRange(_carry);
        _carry.Clear();
        _writeTarget = f.Writes;
        _frames.Enqueue(f);
    }

    private sealed class Frame
    {
        public Frame(int pixels) => Pixels = new byte[pixels];

        public readonly byte[] Pixels;
        public readonly List<int> Writes = new();
    }
}
