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
/// </summary>
public sealed class TappedNetMatch : INetMatch
{
    /// <summary>A recorded step: the state before it (after its commands) and the inputs it ran with.</summary>
    public sealed record Entry(byte[] Before, byte[] Inputs);

    private readonly List<Entry> _entries = new();

    public TappedNetMatch(ClassicNetMatch inner) => Inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public ClassicNetMatch Inner { get; }

    /// <summary>Steps recorded since <see cref="Take"/> last ran.</summary>
    public int Recorded => _entries.Count;

    /// <summary>The newest <paramref name="count"/> recorded steps, oldest first (fewer when fewer were recorded: a resync jumped);
    /// clears the record.</summary>
    public List<Entry> Take(int count)
    {
        int from = Math.Max(0, _entries.Count - count);
        List<Entry> taken = _entries.GetRange(from, _entries.Count - from);
        _entries.Clear();
        return taken;
    }

    public int Frames => Inner.Frames;
    public bool Over => Inner.Over;
    public int Winner => Inner.Winner;
    public bool HeldBreak => Inner.HeldBreak;
    public bool Changeable => Inner.Changeable;
    public string Check(Command command) => Inner.Check(command);
    public void Apply(Command command) => Inner.Apply(command);

    public void Step(ReadOnlySpan<byte> inputs)
    {
        _entries.Add(new Entry(Inner.SaveState(), inputs.ToArray()));
        if (_entries.Count > 256) _entries.RemoveRange(0, 128);                // nobody draws (a hidden window): keep the newest
        Inner.Step(inputs);
    }

    public ulong Hash() => Inner.Hash();
    public byte[] SaveState() => Inner.SaveState();
    public void LoadState(ReadOnlySpan<byte> state) => Inner.LoadState(state);
    public int PositionOf(int human) => Inner.PositionOf(human);
    public int HumanAt(int obj) => Inner.HumanAt(obj);
}
