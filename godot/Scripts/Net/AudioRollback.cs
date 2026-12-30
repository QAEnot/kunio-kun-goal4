using System;
using System.Collections.Generic;
using Kunio.Client.Video;

namespace Kunio.Client.Net;

/// <summary>
/// E5.n: the sound of a network match under rollback (NETPLAY.md §7.2 "Audio").
/// <list type="bullet">
/// <item>Pass-through on first simulation: the synth hears only the picture's steps, and the picture runs each step once, when the
/// session's present first passes it (<see cref="NetMatchRunner"/> draws the steps from the last drawn one to the present). A
/// re-simulation is never drawn, so its writes are swallowed.</item>
/// <item>The register shadow: before the picture runs a step, <see cref="Correct"/> compares the picture's APU registers (what the synth
/// was told) with the session's shadow before that step (<see cref="TappedNetMatch.Entry.ApuBefore"/>, the corrected run's after a
/// rollback) and writes the registers that differ, $4015 first (a channel must be enabled before its length load counts). Without a
/// rollback both are the same run and nothing is written; steps the picture skipped (more than a few per frame) are caught up the same
/// way.</item>
/// <item>For a separate effects voice, <see cref="RollbackEffects"/> schedules confirmed requests for local recovery.</item>
/// <item>The measurement: per step the writes of its first simulation and of its last; when the step is confirmed they are compared
/// (<see cref="Summary"/>).</item>
/// </list>
/// </summary>
public sealed class AudioRollback
{
    private readonly Dictionary<int, int[]> _first = new();
    private readonly Dictionary<int, int[]> _last = new();
    private readonly RollbackEffects _effects;

    public AudioRollback(int framesPerStep = 1) => _effects = new RollbackEffects(framesPerStep);

    private AudioOutputProbe? _output;
    internal AudioOutputProbe? Output
    {
        get => _output;
        set
        {
            _output = value;
            _effects.Trace = value == null ? null : value.Decided;
        }
    }

    internal void Loaded(bool localSnapshot)
    {
        if (localSnapshot) _effects.ResetPending();
        else _effects.Reset();
        Output?.ResetPending();
    }

    internal void Request(byte sound, bool music)
    {
        _effects.Request(sound, music);
        Output?.Request(sound, music);
    }

    internal void Queued(long step, List<int> words)
    {
        _effects.Queued(checked((int)step), words);
        Output?.Queued(step, words);
    }

    /// <summary>Confirmed steps whose first and last simulations were compared.</summary>
    public int StepsCompared { get; private set; }
    /// <summary>Of them, steps simulated more than once.</summary>
    public int StepsResimulated { get; private set; }
    /// <summary>Of them, steps whose APU writes differ between the first (predicted) and last (confirmed) simulation.</summary>
    public int StepsDiffer { get; private set; }
    /// <summary>Of them, steps whose note starts or channel enables ($4003/$4007/$400B/$400F/$4015 writes) differ: an effect or note
    /// may differ. Register writes alone do not identify a played effect.</summary>
    public int TriggersDiffer { get; private set; }
    /// <summary>Steps recorded without a step number (after a server state).</summary>
    public int Unnumbered { get; private set; }
    /// <summary>Drawn steps before which the shadow differed, and the registers written then.</summary>
    public int Corrections { get; private set; }
    public int CorrectedRegisters { get; private set; }
    /// <summary>Steps the picture skipped (their writes are caught up by <see cref="Correct"/>).</summary>
    public int SkippedSteps { get; set; }

    public void Record(TappedNetMatch.Entry entry)
    {
        _effects.Simulated(entry.Step);
        Output?.Simulated(entry.Step);
        if (entry.Step < 0) { Unnumbered++; return; }
        if (!_first.ContainsKey(entry.Step)) _first[entry.Step] = entry.Writes;
        else _last[entry.Step] = entry.Writes;
    }

    /// <summary>Compares the steps before <paramref name="confirmedSteps"/> (they will not run again).</summary>
    public void Confirm(int confirmedSteps)
    {
        _effects.Confirm(confirmedSteps);
        // Dictionary.Remove preserves active enumerators on the client's .NET runtime.
        foreach (var (step, first) in _first)
        {
            if (step >= confirmedSteps) continue;
            StepsCompared++;
            Output?.Confirmed(step, first, _last.GetValueOrDefault(step) ?? first);
            if (_last.Remove(step, out int[]? last))
            {
                StepsResimulated++;
                if (!first.AsSpan().SequenceEqual(last))
                {
                    StepsDiffer++;
                    if (!SameTriggers(first, last)) TriggersDiffer++;
                }
            }

            _first.Remove(step);
        }
    }

    /// <summary>Writes the registers where the picture's shadow differs from <paramref name="target"/> (into the picture's next frame).</summary>
    public int Correct(PpuFrameSource picture, ReadOnlySpan<byte> target)
    {
        ReadOnlySpan<byte> have = picture.ApuRegisters;
        int written = 0;
        if (have[0x15] != target[0x15]) { picture.WriteApu(0x4015, target[0x15]); written++; }
        for (int r = 0; r < 0x18; r++)
        {
            if (r is 0x14 or 0x15 or 0x16) continue;                            // OAM DMA, done above, the pads
            if (have[r] == target[r]) continue;
            picture.WriteApu(0x4000 + r, target[r]);
            written++;
        }

        if (written > 0)
        {
            Corrections++;
            CorrectedRegisters += written;
        }

        return written;
    }

    public string Summary =>
        $"audio_compared={StepsCompared} audio_resimulated={StepsResimulated} audio_differ={StepsDiffer} audio_triggers_differ={TriggersDiffer} " +
        $"audio_corrections={Corrections} audio_corrected_registers={CorrectedRegisters} audio_skipped={SkippedSteps} audio_unnumbered={Unnumbered}" +
        Output?.Summary;

    private static bool SameTriggers(ReadOnlySpan<int> first, ReadOnlySpan<int> last)
    {
        static int? Next(ref ReadOnlySpan<int> words)
        {
            while (!words.IsEmpty)
            {
                int word = words[0];
                words = words[1..];
                if ((word >> 8) is 0x4003 or 0x4007 or 0x400B or 0x400F or 0x4015) return word;
            }
            return null;
        }

        while (Next(ref first) is int trigger)
            if (Next(ref last) != trigger) return false;
        return Next(ref last) == null;
    }
}
