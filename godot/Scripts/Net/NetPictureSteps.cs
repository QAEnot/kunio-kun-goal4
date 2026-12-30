using System;
using System.Collections.Generic;
using Godot;
using Kunio.Client.Loop;
using Kunio.Client.Video;
using Kunio.Game.Net.Client.Rollback;

namespace Kunio.Client.Net;

/// <summary>Advance the client picture and its audio shadow through one batch of network steps.</summary>
internal sealed class NetPictureSteps
{
    private const int MaxStepsPerFrame = 4;
    private readonly byte[] _stepPads = new byte[4];
    private readonly List<TappedNetMatch.Entry> _batch = new();
    private readonly TappedNetMatch _tap;
    private readonly PpuFrameSource _picture;
    private readonly AudioRollback _rollbackAudio;

    internal int Drawn { get; private set; }

    internal NetPictureSteps(TappedNetMatch tap, PpuFrameSource picture, AudioRollback audio, int present)
    {
        _tap = tap;
        _picture = picture;
        _rollbackAudio = audio;
        Drawn = present;
        tap.DiscardRecorded();
        tap.Sync(present);
    }

    // The steps the session ran since the last frame: the newest few new ones are drawn (the picture follows the present). E25.u: every
    // other one (a rollback's re-simulations of steps drawn already, new steps past MaxStepsPerFrame) runs through the picture quietly
    // first, in the session's order, so the picture's VRAM and field layer follow the corrected run (a full upload of the field after
    // a goal that only the corrected run made left the stadium screen's tiles on the field).
    internal void DrawNewSteps(RollbackSession session, long elapsedUsec, StepTrace? trace = null)
    {
        _tap.Sync(session.Present);
        _rollbackAudio.Confirm(session.ConfirmedSteps);
        int due = Math.Max(0, session.Present - Drawn);
        _tap.DrainTo(_batch);
        int draw = Math.Min(Math.Min(due, MaxStepsPerFrame), _batch.Count);
        _rollbackAudio.SkippedSteps += due - draw;
        if (due > 0) Drawn = session.Present;
        for (int i = 0; i < _batch.Count; i++)
        {
            TappedNetMatch.Entry e = _batch[i];
            _picture.LoadSnapshot(e.Before.Span, e.Step);
            try
            {
                if (i < _batch.Count - draw)
                {
                    _picture.StepQuietly(PadsOf(e.Inputs), preserveMusic: i >= _batch.Count - due);
                    continue;
                }
                _rollbackAudio.Correct(_picture, e.ApuBefore.Span);             // only updates the APU shadow and queued writes
                _picture.StepNetwork(PadsOf(e.Inputs), session.Present - _batch.Count + i,
                    elapsedUsec, session.Human, _tap.Inner.PadHumans, _tap.UnknownLoads);
                trace?.Queue(_picture.Queued);
            }
            catch (NotSupportedException ex) { GD.PrintErr("NetMatch: picture step: " + ex.Message); }
        }
    }

    private ReadOnlySpan<byte> PadsOf(byte[] inputs)
    {
        if (_picture.Humans != null) return inputs;                             // an extended line-up steps 12 bytes by human number
        ReadOnlySpan<byte> padHumans = _tap.Inner.PadHumans;
        for (int i = 0; i < 4; i++) _stepPads[i] = padHumans[i] == 0 ? (byte)0 : inputs[padHumans[i] - 1];
        return _stepPads;
    }
}
