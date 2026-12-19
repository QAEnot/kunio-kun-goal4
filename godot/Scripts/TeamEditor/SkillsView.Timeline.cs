using System;
using System.Linq;
using Godot;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.TeamEditor;

public partial class SkillsView
{
    private const int Pitch = Width + 4, StripHeight = Height + 21;
    private Control _timeline = null!;
    private Button _back = null!, _forward = null!, _pasteFrame = null!;
    private CheckBox _loop = null!;
    private OptionButton _rate = null!;
    private static readonly int[] Rates = [5, 10, 20, 30, 60];
    private byte[]? _frameCopy, _copiedLayers;
    private readonly byte[]?[] _thumbnails = new byte[CustomSkill.MaxPhases][];
    private void InvalidateFrames()
    {
        Array.Clear(_thumbnails);
        _timeline.QueueRedraw();
    }
    private int _first, _dragFrom = -1, _dropAt = -1;
    private int Columns => Math.Max(1, (int)_timeline.Size.X / Pitch);
    private int MaximumFirst => Math.Max(0, (_skill?.Phases.Count ?? 0) - Columns);

    private void BuildTimeline()
    {
        var row = Put(_form, new HBoxContainer());
        _back = ButtonOf(row, "‹", () => ScrollTo(_first - Columns));
        _timeline = Put(row, new Control
        {
            CustomMinimumSize = new Vector2(4 * Pitch, StripHeight), SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = T("timeline_hint")
        });
        _forward = ButtonOf(row, "›", () => ScrollTo(_first + Columns));
        _timeline.Draw += DrawTimeline;
        _timeline.GuiInput += TimelineInput;
        _timeline.Resized += RevealPhase;
        var controls = Put(_form, new HFlowContainer());
        var playback = Put(controls, new HBoxContainer());
        _play = ButtonOf(playback, _t["editor.anim.play"], Toggle);
        ButtonOf(playback, T("step"), StepPreview);
        _rate = Choices(playback, Rates.Select(hz => _t.Format("editor.moves.rate", hz)), _ => _elapsed = 0);
        _rate.Select(1);
        _rate.TooltipText = T("rate_hint");
        _loop = Put(playback, new CheckBox { Text = T("loop"), ButtonPressed = true });
        var timing = Put(controls, new HBoxContainer());
        _steps = Number(timing, "steps", 1, SkillPhase.MaxSteps, n => Phase.Steps = n);
        _steps.TooltipText = T("duration_hint");
        _counter = Put(controls, new Label { Modulate = EditorTheme.Muted });
    }

    private void ScrollTo(int start)
    {
        _first = Math.Clamp(start, 0, MaximumFirst);
        _back.Disabled = _first == 0;
        _forward.Disabled = _first == MaximumFirst;
        _timeline.QueueRedraw();
    }

    private void RevealPhase()
    {
        ScrollTo(Math.Clamp(_first, _phase - Columns + 1, _phase));
    }

    private void TimelineInput(InputEvent input)
    {
        if (!_editable || _skill == null) return;
        int Hit(float x) => Math.Clamp(_first + (int)(x / Pitch), 0, _skill.Phases.Count - 1);
        if (input is InputEventMouseButton e)
        {
            if (e.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp)
            {
                if (e.Pressed) ScrollTo(_first + (e.ButtonIndex == MouseButton.WheelUp ? -1 : 1));
                _timeline.AcceptEvent();
                return;
            }
            if (e.ButtonIndex != MouseButton.Left) return;
            _timeline.AcceptEvent();
            if (e.Pressed)
            {
                if (e.Position.X >= Math.Min(Columns, _skill.Phases.Count - _first) * Pitch) return;
                _playing = false;
                SelectPhase(Hit(e.Position.X));
                if (e.DoubleClick) { OpenPainter(); return; }
                _dragFrom = _dropAt = _phase;
            }
            else if (_dragFrom >= 0)
            {
                int from = _dragFrom, to = _dropAt;
                _dragFrom = _dropAt = -1;
                if (new Rect2(Vector2.Zero, _timeline.Size).HasPoint(e.Position) &&
                    e.Position.X < Math.Min(Columns, _skill.Phases.Count - _first) * Pitch)
                    MovePhase(from, to);
                _timeline.QueueRedraw();
            }
        }
        else if (input is InputEventMouseMotion motion && _dragFrom >= 0)
        {
            if ((motion.ButtonMask & MouseButtonMask.Left) == 0) _dragFrom = _dropAt = -1;
            else _dropAt = Hit(motion.Position.X);
            _timeline.QueueRedraw();
        }
    }

    internal bool MovePhase(int from, int to)
    {
        if (!_editable || _skill == null || from == to || (uint)from >= _skill.Phases.Count ||
            (uint)to >= _skill.Phases.Count) return false;
        var phase = _skill.Phases[from];
        _skill.Phases.RemoveAt(from);
        _skill.Phases.Insert(to, phase);
        Reorder(to);
        return true;
    }

    // Resolve automatic poses at the neighbour's own playhead, not at the selected phase.
    private byte[]? PhaseFrame(int index, bool last = false)
    {
        if (_skill == null || (uint)index >= _skill.Phases.Count || _path.Count == 0) return null;
        int tick = last ? _path.FindLastIndex(p => p.Phase == index) : _path.FindIndex(p => p.Phase == index);
        if (tick < 0) return null;
        var pixels = Frame(_skill.Phases[index], tick);
        return pixels.Length == Width * Height ? pixels : null;
    }

    private void DrawTimeline()
    {
        if (_skill == null || _path.Count == 0) return;
        var font = _timeline.GetThemeDefaultFont();
        for (int i = _first; i < Math.Min(_skill.Phases.Count, _first + Columns); i++)
        {
            var p = _skill.Phases[i];
            int x = (i - _first) * Pitch;
            var bounds = new Rect2(x, 0, Pitch - 2, StripHeight);
            bool active = i == _phase;
            _timeline.DrawRect(bounds, active ? EditorTheme.Field : EditorTheme.Background);
            var pixels = _thumbnails[i] ??= PhaseFrame(i);
            if (pixels != null)
                for (int k = 0; k < pixels.Length; k++)
                    if (pixels[k] != 0)
                        _timeline.DrawRect(new Rect2(x + 1 + k % Width, 1 + k / Width, 1, 1), Slot(pixels[k]));
            _timeline.DrawString(font, new Vector2(x, StripHeight - 6), $"{i + 1} · {p.Steps}×",
                HorizontalAlignment.Center, Pitch - 2, 13, active ? Colors.White : EditorTheme.Muted);
            if (active)
            {
                float progress = (_path[_tick].Step + 1f) / p.Steps;
                _timeline.DrawRect(new Rect2(x + 1, Height + 1, Width * progress, 2), EditorTheme.Accent);
            }
            if (active || i == _dropAt)
                _timeline.DrawRect(bounds.Grow(-1), i == _dropAt ? Colors.Gold : EditorTheme.Accent, false, 2);
        }
    }

    internal bool CopyFrame()
    {
        if (_skill == null || _path.Count == 0) return false;
        byte[] source = Frame(Phase);
        if (!source.Any(v => v != 0)) return false;
        _frameCopy = source.ToArray();
        _copiedLayers = Phase.Layers?.ToArray();
        _pasteFrame.Disabled = false;
        _status.Text = T("frame_copied");
        return true;
    }

    internal bool PasteFrame()
    {
        if (!_editable || _skill == null || _frameCopy == null) return false;
        if (Phase.Pixels != null && Phase.Pixels.AsSpan().SequenceEqual(_frameCopy) &&
            Phase.Layers.AsSpan().SequenceEqual(_copiedLayers)) return false;
        Phase.Pixels = _frameCopy.ToArray();
        Phase.Layers = _copiedLayers?.ToArray();
        Phase.Pose = -1;
        SelectPhase(_phase);
        Change();
        return true;
    }
}
