using System;
using System.Collections.Generic;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;

namespace Kunio.Client.Net;

/// <summary>
/// E5.m: the client's match (<see cref="ClassicNetMatch"/>) with a tap for the picture. Every <see cref="Step"/> the rollback session
/// runs (first simulations and re-simulations alike) is recorded with the state before it and its twelve input bytes; the match runner
/// takes the newest of them for the steps it has not drawn yet, loads that state into its <c>PpuFrameSource</c> and runs the same step
/// through the presentation. So the picture is always the session's newest predicted step (NETPLAY.md §7.2 "Rendering"), corrected by
/// a rollback from the next drawn step on. Main thread only (the session and the runner both run in the frame loop).
/// <para>E5.n: the session's match runs the sound driver too, so its <c>ClassicMatch.Apu.Registers</c> is the register shadow of the
/// session's run. The registers are not match state: the tap keeps a copy with every snapshot the session saves and puts it back when
/// the session loads that snapshot (a rollback), so after the re-simulation the shadow is the corrected run's. Each entry carries the
/// shadow before the step, the step number and the step's APU writes (for <see cref="AudioRollback"/>).</para>
/// </summary>
public sealed class TappedNetMatch : INetMatch
{
    /// <summary>A recorded step: the state before it (after its commands), the inputs it ran with, the APU register shadow before it,
    /// its step number (-1: unknown, after a server state) and the APU writes it made (address &lt;&lt; 8 | value).</summary>
    public readonly record struct Entry(ReadOnlyMemory<byte> Before, byte[] Inputs, ReadOnlyMemory<byte> ApuBefore, int Step, int[] Writes);

    private const int KeptShadows = 512;                                        // more than the session's ring

    private readonly List<Entry> _entries = new();
    private readonly List<int> _writes = new();
    private readonly Queue<(byte[] State, byte[] Registers, int Step)> _shadows = new();
    private int _next = -1;

    public TappedNetMatch(ClassicNetMatch inner)
    {
        Inner = inner ?? throw new ArgumentNullException(nameof(inner));
        Inner.Match.Apu.Write = (address, value) => _writes.Add(address << 8 | value);
        Inner.Match.Apu.Requested += (sound, music) => Audio?.Request(sound, music);
    }

    public ClassicNetMatch Inner { get; }

    /// <summary>E5.n: gets every recorded step (the measurement).</summary>
    public AudioRollback? Audio { get; set; }

    /// <summary>Steps recorded since the last batch was taken.</summary>
    public int Recorded => _entries.Count;

    /// <summary>Loads of a state the tap did not save (a server state, E5.j): the register shadow stays the predicted run's.</summary>
    public int UnknownLoads { get; private set; }

    internal void DrainTo(List<Entry> batch)
    {
        batch.Clear();
        batch.AddRange(_entries);
        _entries.Clear();
    }

    internal void DiscardRecorded() => _entries.Clear();

    /// <summary>The newest <paramref name="count"/> recorded steps, oldest first (fewer when fewer were recorded: a resync jumped);
    /// clears the record.</summary>
    public List<Entry> Take(int count)
    {
        int from = Math.Max(0, _entries.Count - count);
        List<Entry> taken = _entries.GetRange(from, _entries.Count - from);
        _entries.Clear();
        return taken;
    }

    /// <summary>The session's present after a tick: the step number of the next <see cref="Step"/> (fixes it after a server state).</summary>
    public void Sync(int present) => _next = present;

    public int Frames => Inner.Frames;
    public bool Over => Inner.Over;
    public int Winner => Inner.Winner;
    public bool HeldBreak => Inner.HeldBreak;
    public bool Changeable => Inner.Changeable;
    public string Check(Command command) => Inner.Check(command);
    public void Apply(Command command) => Inner.Apply(command);                 // its APU writes count to the next step

    public void Step(ReadOnlySpan<byte> inputs) =>
        RecordStep(inputs, Inner.SaveState(), (byte[])Inner.Match.Apu.Registers.Clone());

    public ReadOnlyMemory<byte> SaveAndStep(ReadOnlySpan<byte> inputs)
    {
        byte[] before = Capture(out byte[] apu);
        RecordStep(inputs, before, apu);
        return before;
    }

    private void RecordStep(ReadOnlySpan<byte> inputs, byte[] before, byte[] apu)
    {
        Inner.Step(inputs);
        var entry = new Entry(before, inputs.ToArray(), apu, _next, _writes.ToArray());
        _writes.Clear();
        if (_next >= 0) _next++;
        _entries.Add(entry);
        if (_entries.Count > 256) _entries.RemoveRange(0, 128);                // nobody draws (a hidden window): keep the newest
        Audio?.Record(entry);
    }

    public ulong Hash() => Inner.Hash();

    public byte[] SaveState() => Capture(out _);

    private byte[] Capture(out byte[] apu)
    {
        byte[] state = Inner.SaveState();
        apu = (byte[])Inner.Match.Apu.Registers.Clone();
        _shadows.Enqueue((state, apu, _next));
        if (_shadows.Count > KeptShadows) _shadows.Dequeue();
        return state;
    }

    public void LoadState(ReadOnlySpan<byte> state)
    {
        Inner.LoadState(state);
        _writes.Clear();
        foreach (var s in _shadows)
        {
            if (s.State.Length != state.Length || !state.Overlaps(s.State)) continue;
            s.Registers.CopyTo(Inner.Match.Apu.Registers, 0);
            _next = s.Step;
            Audio?.Loaded(localSnapshot: true);
            return;
        }

        UnknownLoads++;
        Audio?.Loaded(localSnapshot: false);
        _next = -1;
    }

    public int PositionOf(int human) => Inner.PositionOf(human);
    public int HumanAt(int obj) => Inner.HumanAt(obj);
}
