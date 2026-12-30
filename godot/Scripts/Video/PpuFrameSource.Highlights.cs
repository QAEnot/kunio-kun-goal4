using System;
using System.Collections.Generic;
using Kunio.Game.Content.Statistics;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Video;

public sealed partial class PpuFrameSource
{
    // One picture per NMI, shared with the instant replay. Extra frames cover the
    // input delay and prediction window when the client replaces the last steps.
    private LastShotHistory? _shot;
    private readonly List<QueuedFrame> _play = new();
    private readonly Stack<QueuedFrame> _discarded = new();
    private SeriesHighlights? _series;
    private SeriesHighlights.Goal? _pendingGoal;
    private int _game, _historySize;
    private NesPalette? _playPalette;
    private bool _recordPlay, _online;

    internal void RecordGoals(SeriesHighlights? series, NesPalette? palette, int game, int rollbackFrames = 0)
    {
        WaitIdle();
        _series = palette == null ? null : series;
        _playPalette = palette;
        _online = rollbackFrames > 0;
        _game = game;
        _historySize = GoalReplay.Capacity + rollbackFrames;
        _play.Clear();
        _discarded.Clear();
        _pendingGoal = null;
    }

    private void BeginHighlightStep()
    {
        var state = _presentation.StepState;
        if (state.ReplayEnabled && state.Replay.IsLastShot)
            (_shot ??= new LastShotHistory()).Rewind(_stepId);
        if (_series == null) return;
        _facts.Clear();
        state.Facts = _facts;
        if (_pendingGoal is { } goal && goal.Step >= _stepId) _pendingGoal = null;
        bool kickoff = LiveState.Screen == 0 && LiveState.Subscreen == 0 && !state.Replay.Playing;
        while (_play.Count > 0 && (kickoff || _play[^1].Step >= _stepId))
        {
            _discarded.Push(_play[^1]);
            _play.RemoveAt(_play.Count - 1);
        }
        if (kickoff) _pendingGoal = null;
        // The montage always ends at the goal, even when instant playback
        // includes the celebration after the scoring kick.
        _recordPlay = (!state.ReplayEnabled || state.Replay.IsLastShot) && !_pendingGoal.HasValue && LiveState.Screen == 0
            && LiveState.Subscreen is 1 or 2 or 6 && !state.FieldPaused(_ram);
    }

    private QueuedFrame? HistoryFrame(GoalReplay replay)
    {
        bool ring = replay.Recording && !replay.IsLastShot;
        if (_series == null) return ring ? _history[replay.Index] ??= new QueuedFrame() : null;
        if (!ring && !(_recordPlay && !_presentation.StepState.FieldPaused(_ram))) return null;
        QueuedFrame f;
        if (_play.Count == _historySize)
        {
            f = _play[0];
            _play.RemoveAt(0);
        }
        else f = _discarded.Count > 0 ? _discarded.Pop() : new QueuedFrame();
        f.Step = _stepId;
        _play.Add(f);
        if (ring) _history[replay.Index] = f;
        return f;
    }

    private void EndHighlightStep()
    {
        if (_presentation.StepState.Rules?.Netplay != true) _shot?.Confirm(long.MaxValue);
        if (_series == null || _play.Count == 0 || !_facts.Exists(f => f.Action == MatchAction.Goal)) return;
        _pendingGoal = new(_game, _stepId, LiveState.Shootout, Math.Min(_play.Count, GoalReplay.Capacity));
        if (!_online) ConfirmGoals(long.MaxValue);
    }

    // Only confirmed goals leave the rolling history. During encoding the instant
    // replay can still read these frames, but the next play gets fresh buffers.
    internal void ConfirmGoals(long confirmedSteps)
    {
        _shot?.Confirm(confirmedSteps);
        if (_pendingGoal is not { } goal || goal.Step >= confirmedSteps) return;
        _pendingGoal = null;
        var pictures = _play.GetRange(_play.Count - goal.Frames, goal.Frames);
        _play.Clear();
        var palette = _playPalette!;
        bool extra = HasExtraColours;
        byte[] rgb = [];
        _series!.Add(goal, index =>
        {
            QueuedFrame frame = pictures[index];
            var (x, y, width, height) = frame.Content;
            if (rgb.Length < width * height * 3) rgb = new byte[width * height * 3];
            palette.ToRgbRect(frame.Pixels, frame.Width, frame.Content, rgb, extra ? frame.Colours : null);
            ModernView.PaintArt(frame.Art, rgb, width, height, x, y);
            return new(width, height, rgb);
        });
    }
}
