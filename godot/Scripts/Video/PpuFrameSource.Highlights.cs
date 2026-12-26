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
    private readonly List<Frame> _play = new();
    private readonly Stack<Frame> _discarded = new();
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
        if (_series == null) return;
        var state = _presentation.StepState;
        _facts.Clear();
        state.Facts = _facts;
        if (_pendingGoal is { } goal && goal.Step >= _stepId) _pendingGoal = null;
        bool kickoff = _ram[0x58] == 0 && _ram[0x59] == 0 && !state.Replay.Playing;
        while (_play.Count > 0 && (kickoff || _play[^1].Step >= _stepId))
        {
            _discarded.Push(_play[^1]);
            _play.RemoveAt(_play.Count - 1);
        }
        if (kickoff) _pendingGoal = null;
        // When the room disables instant replay, keep a local clock only.
        _recordPlay = !state.ReplayEnabled && !_pendingGoal.HasValue && _ram[0x58] == 0
            && _ram[0x59] is 1 or 2 or 6 && !state.FieldPaused(_ram);
    }

    private Frame? HistoryFrame(GoalReplay replay)
    {
        if (_series == null) return replay.Recording ? _history[replay.Index] ??= new Frame(_pixels) : null;
        if (!replay.Recording && !(_recordPlay && !_presentation.StepState.FieldPaused(_ram))) return null;
        Frame f;
        if (_play.Count == _historySize)
        {
            f = _play[0];
            _play.RemoveAt(0);
        }
        else f = _discarded.Count > 0 ? _discarded.Pop() : new Frame(_pixels);
        f.Step = _stepId;
        _play.Add(f);
        if (replay.Recording) _history[replay.Index] = f;
        return f;
    }

    private void EndHighlightStep()
    {
        if (_series == null || _play.Count == 0 || !_facts.Exists(f => f.Action == MatchAction.Goal)) return;
        _pendingGoal = new(_game, _stepId, (_ram[0x57] & 0x20) != 0, Math.Min(_play.Count, GoalReplay.Capacity));
        if (!_online) ConfirmGoals(long.MaxValue);
    }

    // Only confirmed goals leave the rolling history. During encoding the instant
    // replay can still read these frames, but the next play gets fresh buffers.
    internal void ConfirmGoals(long confirmedSteps)
    {
        if (_pendingGoal is not { } goal || goal.Step >= confirmedSteps) return;
        _pendingGoal = null;
        var pictures = _play.GetRange(_play.Count - goal.Frames, goal.Frames);
        _play.Clear();
        var palette = _playPalette!;
        bool extra = HasExtraColours;
        byte[] rgb = [];
        _series!.Add(goal, index =>
        {
            Frame frame = pictures[index];
            var (x, y, width, height) = frame.Content;
            if (rgb.Length < width * height * 3) rgb = new byte[width * height * 3];
            if (width == frame.Width)
                palette.ToRgb(frame.Pixels.AsSpan(y * width, width * height), rgb, extra ? frame.Colours : null);
            else
                for (int i = 0; i < height; i++)
                    palette.ToRgb(frame.Pixels.AsSpan((y + i) * frame.Width + x, width), rgb.AsSpan(i * width * 3), extra ? frame.Colours : null);
            ModernView.PaintArt(frame.Art, rgb, width, height, x, y);
            return new(width, height, rgb);
        });
    }
}
