using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private void CommitTime(StadiumObject[] next, int tick, int? length = null)
    {
        if (next.Any(o => o.Timeline?.Valid() == false))
        {
            TimeHint(L("Проверьте границы, пересечения и ключи. До 32 отрезков и 32 ключей на отрезок.",
                "Check limits, overlaps and keys. Up to 32 segments and 32 keys per segment."));
            return;
        }
        if (_timePast.Count == 32) _timePast.RemoveAt(0);
        _timePast.Add((_tracksDraft, _loopLength));
        _timeFuture.Clear();
        _loopLength = length ?? _loopLength;
        _tracksDraft = next;
        RebuildStage(tick);
    }

    private void TimeHistory(List<(StadiumObject[], int)> from, List<(StadiumObject[], int)> to)
    {
        if (from.Count == 0) return;
        to.Add((_tracksDraft, _loopLength));
        (_tracksDraft, _loopLength) = from[^1];
        from.RemoveAt(from.Count - 1);
        RebuildStage(_frameAt);
    }

    private void SetPeriod()
    {
        int length = (int)_timeLength.Value;
        if (_trackRows.Any(i => _tracksDraft[i] is { Locked: true, Timeline: { } t } && t.Period != length))
        {
            TimeHint(L("Сначала открепите слои с другим циклом", "Unlock tracks with a different period first"));
            return;
        }
        var next = _tracksDraft.ToArray();
        foreach (int i in _trackRows)
            if (next[i].Timeline is { } t) next[i] = next[i] with { Timeline = t with { Period = length } };
        CommitTime(next, _frameAt, length);
    }

    private static StadiumObject WithSegment(StadiumObject item, StadiumSegment? old, StadiumSegment? add, int period)
    {
        var segments = (item.Timeline?.Segments ?? []).Where(s => s != old).ToList();
        if (add != null) segments.Add(add);
        var track = segments.Count == 0 ? null : new StadiumTimeline(period,
            segments.OrderBy(s => s.Trigger).ThenBy(s => s.Start).ToArray());
        return item with { Timeline = track };
    }

    private void ChangeSegment(StadiumSegment? old, StadiumSegment? replacement, int tick)
    {
        if (FocusLayer.Locked) return;
        var next = _tracksDraft.ToArray();
        next[_focusLayer] = WithSegment(FocusLayer, old, replacement, _loopLength);
        CommitTime(next, tick);
    }

    private void SetSegment(bool add)
    {
        int start = (int)_startAt.Value, length = (int)_spanTicks.Value;
        var old = add ? null : CurrentSegment;
        if (!add && old == null) return;
        ChangeSegment(old, new StadiumSegment(TrackEvent, start, length, old?.Keys ?? []), start);
    }

    private void RemoveSegment()
    {
        if (CurrentSegment is { } s) ChangeSegment(s, null, _frameAt);
    }

    private void SetPosition(bool remove)
    {
        if (FocusLayer.Locked || CurrentSegment is not { } s) return;
        int local = _frameAt - s.Start;
        var keys = s.Keys.Where(k => k.Tick != local).ToList();
        if (!remove) keys.Add(new(local, (int)_shiftX.Value, (int)_shiftY.Value));
        ChangeSegment(s, s with { Keys = keys.OrderBy(k => k.Tick).ToArray() }, _frameAt);
    }

    // Match segments by ordinal within this event. Keep each destination's own path and artwork.
    private void SyncSegments()
    {
        if (CurrentSegment is not { } s) return;
        int order = FocusLayer.Timeline!.Segments.Count(a => a.Trigger == s.Trigger && a.Start < s.Start);
        var next = _tracksDraft.ToArray();
        foreach (int i in _partners)
        {
            if (i == _focusLayer || next[i].Locked) continue;
            var old = next[i].Timeline?.Segments.Where(a => a.Trigger == s.Trigger).OrderBy(a => a.Start).ElementAtOrDefault(order);
            next[i] = WithSegment(next[i], old, s with { Keys = old?.Keys ?? [] }, FocusLayer.Timeline.Period);
        }
        CommitTime(next, _frameAt);
    }

    private float TickX(int tick) => NameWidth + tick * (_ruler.Size.X - NameWidth - 8) / TimeLimit;
    private static readonly Color MarkerInk = new("ffc65c"), KeyInk = new("72e8c1");

    private void DrawRuler()
    {
        if (_tracksDraft.Length == 0) return;
        var c = _ruler;
        Font font = c.GetThemeDefaultFont();
        float width = c.Size.X;
        c.DrawRect(new Rect2(Vector2.Zero, c.Size), EditorTheme.Panel);
        c.DrawString(font, new(8, 20), L("Связать   /   Слой", "Link   /   Layer"), HorizontalAlignment.Left, NameWidth - 8, 14, EditorTheme.Muted);
        for (int row = 0; row < _trackRows.Length; row++)
        {
            int i = _trackRows[row], y = (row + 1) * TrackHeight;
            var item = _tracksDraft[i];
            if (i == _focusLayer) c.DrawRect(new(0, y, width, TrackHeight), EditorTheme.Field);
            c.DrawLine(new(0, y), new(width, y), EditorTheme.Line);
            c.DrawRect(new(7, y + 7, 16, 16), item.Locked ? EditorTheme.Disabled : KeyInk, _partners.Contains(i));
            c.DrawString(font, new(30, y + 20), LayerTitle(item), HorizontalAlignment.Left, NameWidth - 34, 14,
                item.Hidden ? EditorTheme.Disabled : EditorTheme.Text);
            if (item.Timeline == null)
            {
                c.DrawLine(new(TickX(0), y + 15), new(TickX(TimeLimit), y + 15), EditorTheme.Border, 2);
                continue;
            }
            foreach (var s in item.Timeline.Segments)
            {
                if (s.Trigger != TrackEvent) continue;
                float x = TickX(s.Start), end = TickX(s.Start + s.Length);
                var rect = new Rect2(x, y + 4, Math.Max(2, end - x - 1), 22);
                c.DrawRect(rect, i == _focusLayer ? EditorTheme.Accent : EditorTheme.AccentDark);
                if (i == _focusLayer && s == CurrentSegment) c.DrawRect(rect, MarkerInk, false, 2);
                foreach (var key in s.Keys)
                {
                    float k = TickX(s.Start + key.Tick);
                    c.DrawColoredPolygon([new(k, y + 8), new(k + 5, y + 15), new(k, y + 22), new(k - 5, y + 15)], KeyInk);
                }
            }
        }
        for (int j = 0; j <= 10; j++)
        {
            int tick = j * TimeLimit / 10;
            if (j != 0 && tick == (j - 1) * TimeLimit / 10) continue;
            float x = TickX(tick);
            c.DrawLine(new(x, 24), new(x, c.Size.Y), new Color(1, 1, 1, 0.13f));
            c.DrawString(font, new(x - (j == 10 ? 32 : 2), 18), tick.ToString(), HorizontalAlignment.Left, 45, 13, EditorTheme.Muted);
        }
        float at = TickX(_frameAt);
        c.DrawLine(new(at, 21), new(at, c.Size.Y), MarkerInk, 2);
        c.DrawColoredPolygon([new(at - 5, 20), new(at + 5, 20), new(at, 28)], MarkerInk);
    }

    private void RulerInput(InputEvent e)
    {
        if (_tracksDraft.Length == 0) return;
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            _seeking = false;
            if (!b.Pressed) return;
            int row = (int)b.Position.Y / TrackHeight - 1;
            if (row >= 0 && row < _trackRows.Length)
            {
                int i = _trackRows[row];
                if (b.Position.X < 28)
                {
                    if (!_tracksDraft[i].Locked && !_partners.Add(i)) _partners.Remove(i);
                    Seek(_frameAt);
                    return;
                }
                _focusLayer = i;
            }
            if (b.Position.X < NameWidth) { Seek(_frameAt); return; }
            _seeking = true;
        }
        if (_seeking && e is InputEventMouse mouse && (mouse.ButtonMask & MouseButtonMask.Left) != 0)
            Seek((int)Math.Round((mouse.Position.X - NameWidth) * TimeLimit / (TickX(TimeLimit) - NameWidth)));
    }

    private Vector2? _dragAnchor;
    private Vector2I _dragFrom;
    private float PreviewScale => Math.Min(_stage.Size.X / MapWidth, _stage.Size.Y / MapHeight);
    private Vector2 PreviewOrigin => (_stage.Size - new Vector2(MapWidth, MapHeight) * PreviewScale) / 2;

    private Rect2 FocusBounds(int dx, int dy)
    {
        var item = FocusLayer;
        int x = Math.Clamp(item.X + dx, 0, MapWidth - item.Width);
        int y = Math.Clamp(item.Y + dy, 0, MapHeight - item.Height);
        return new Rect2(PreviewOrigin + new Vector2(x, y) * PreviewScale, new Vector2(item.Width, item.Height) * PreviewScale);
    }

    private void DrawStage()
    {
        if (_tracksDraft.Length == 0 || _stageImage == null) return;
        _stage.DrawRect(new(Vector2.Zero, _stage.Size), EditorTheme.Panel);
        _stage.DrawTextureRect(_stageImage, new(PreviewOrigin, new Vector2(MapWidth, MapHeight) * PreviewScale), false);
        if (CurrentSegment is not { } s) return;
        Vector2 start = FocusBounds(0, 0).GetCenter();
        foreach (var k in s.Keys)
        {
            Vector2 point = FocusBounds(k.X, k.Y).GetCenter();
            if (k.Tick != 0 && start != point) _stage.DrawLine(start, point, KeyInk, 1.5f);
            _stage.DrawCircle(point, 3, KeyInk);
            start = point;
        }
        _stage.DrawRect(FocusBounds((int)_shiftX.Value, (int)_shiftY.Value), MarkerInk, false, 2);
    }

    private void StageInput(InputEvent e)
    {
        if (_tracksDraft.Length == 0 || FocusLayer.Locked || CurrentSegment == null) return;
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left } b)
        {
            if (b.Pressed)
            {
                Seek(_frameAt);
                _dragFrom = new((int)_shiftX.Value, (int)_shiftY.Value);
                if (FocusBounds(_dragFrom.X, _dragFrom.Y).Grow(5).HasPoint(b.Position)) _dragAnchor = b.Position;
            }
            else if (_dragAnchor != null)
            {
                _dragAnchor = null;
                if (_dragFrom.X != _shiftX.Value || _dragFrom.Y != _shiftY.Value) SetPosition(false);
            }
        }
        if (_dragAnchor is { } anchor && e is InputEventMouseMotion move)
        {
            Vector2 d = (move.Position - anchor) / PreviewScale;
            _shiftX.Value = Math.Clamp(_dragFrom.X + (int)Math.Round(d.X), -FocusLayer.X, MapWidth - FocusLayer.X - FocusLayer.Width);
            _shiftY.Value = Math.Clamp(_dragFrom.Y + (int)Math.Round(d.Y), -FocusLayer.Y, MapHeight - FocusLayer.Y - FocusLayer.Height);
            _stage.QueueRedraw();
        }
    }
}
