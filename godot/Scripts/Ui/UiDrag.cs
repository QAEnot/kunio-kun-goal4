using System;
using System.Collections.Generic;

namespace Kunio.Client.Ui;

public abstract partial class UiScreen
{
    internal enum Area { Pool, Left, Right, Return, Field, Card, Squad, Gift, Recipient, Bench, Favorite, Track, Star, Compare, Binding, Clear, Kit, Team, Figure }

    // Id identifies the occupant, not just its place. A lobby update may reuse a visible row.
    internal readonly record struct Slot(Area Area, int Index, int Id, string Name);
    private readonly record struct Region(Slot Item, int X, int Y, int Width, int Height)
    {
        public bool Contains(int x, int y) => x >= X && x < X + Width && y >= Y && y < Y + Height;
        public void Mark(UiCanvas c, byte colour) => c.Frame(X, Y, Width, Height, colour);
    }

    private readonly List<Region> _regions = new();
    private Region? _origin;
    internal (int X, int Y, int Width, int Height) DragLabel { get; private set; }
    private int _downX, _downY, _mouseX, _mouseY;
    private double _tipSeconds;
    private string? _tip;
    internal Slot? DragSource => _origin?.Item;
    internal bool Holding { get; private set; }
    internal bool Dragging { get; private set; }
    internal virtual UiScreen GestureOwner => this;
    internal string? DragHint => _tipSeconds > 0 ? _tip : null;

    internal void SlotAt(Area area, int index, int id, string name, int x, int y, int width, int height) =>
        _regions.Add(new(new(area, index, id, name), x, y, width, height));

    internal void FieldSlot(int position, int player, string name, int x, int y) =>
        SlotAt(Area.Field, position, player, name, x - 15, y - 31, 32, 32);

    internal virtual bool CanDrop(Slot from, Slot to) => false;
    internal virtual void Drop(Slot from, Slot to) { }

    private Region? RegionAt(int x, int y)
    {
        for (int i = _regions.Count - 1; i >= 0; i--)
            if (_regions[i].Contains(x, y)) return _regions[i];
        return null;
    }

    internal bool DraggableAt(int x, int y) => RegionAt(x, y) is { } origin && Available(origin);

    private bool Available(Region origin)
    {
        if (PointerPad < 0 || !_regions.Contains(origin)) return false;
        foreach (var target in _regions)
            if (target != origin && CanDrop(origin.Item, target.Item)) return true;
        return false;
    }

    internal void BeginGesture(int x, int y)
    {
        CancelGesture();
        Holding = true;
        _origin = RegionAt(x, y);
        _downX = _mouseX = x;
        _downY = _mouseY = y;
    }

    internal void CancelGesture()
    {
        Holding = Dragging = false;
        _origin = null;
        _tipSeconds = 0;
    }

    internal void AdvanceGesture(double delta) => _tipSeconds -= delta;

    internal bool MoveGesture(int x, int y)
    {
        if (!Holding) return false;
        _mouseX = x;
        _mouseY = y;
        if (!Dragging && Math.Max(Math.Abs(x - _downX), Math.Abs(y - _downY)) < 3) return true;
        Dragging = true;
        ClearPointer();
        return _origin is { } origin && Available(origin) && RegionAt(x, y) is { } target &&
            CanDrop(origin.Item, target.Item);
    }

    internal void EndGesture(int x, int y)
    {
        if (!Holding) return;
        bool legal = MoveGesture(x, y);
        var source = _origin;
        bool drag = Dragging;
        CancelGesture();
        if (x < 0 || y < 0 || x >= UiCanvas.DefaultWidth || y >= UiCanvas.DefaultHeight) return;
        if (!drag)
        {
            if (source == RegionAt(x, y)) Pointer(_downX, _downY, true);
            return;
        }
        if (legal && source is { } from && RegionAt(x, y) is { } to)
        {
            _regions.Clear();
            _targets.Clear();
            Drop(from.Item, to.Item);
            return;
        }
        _tip = Text[source is { } start && Available(start) ? "drag.invalid" : "drag.blocked"];
        _tipSeconds = 1.15;
        PlaySound(CancelSound);
    }

    // The label follows the cursor and switches sides near the top edge.
    private void DrawGesture(UiCanvas c)
    {
        DragLabel = default;
        string? label = DragHint;
        byte ink = UiColors.Used;
        if (Dragging)
        {
            if (_origin is { } from && Available(from))
            {
                label = string.IsNullOrEmpty(from.Item.Name) ? $"#{from.Item.Id + 1}" : from.Item.Name;
                ink = UiColors.Tab;
                from.Mark(c, UiColors.Text);
                foreach (var target in _regions)
                {
                    if (!CanDrop(from.Item, target.Item)) continue;
                    bool over = target.Contains(_mouseX, _mouseY);
                    target.Mark(c, over ? UiColors.Picked : UiColors.Tab);
                    if (over) ink = UiColors.Picked;
                }
                if (RegionAt(_mouseX, _mouseY) is { } hovered && hovered != from && !CanDrop(from.Item, hovered.Item))
                {
                    hovered.Mark(c, UiColors.Used);
                    label = Text["drag.invalid"];
                    ink = UiColors.Used;
                }
            }
            else label = Text["drag.blocked"];
        }
        if (string.IsNullOrEmpty(label)) return;
        if (label.Length > 28) label = label[..28];
        int w = UiCanvas.Measure(label) + 10;
        int x = Math.Clamp(_mouseX - w / 2, 1, c.Width - w - 1);
        int y = Math.Clamp(_mouseY < 28 ? _mouseY + 13 : _mouseY - 25, 1, c.Height - 17);
        DragLabel = (x, y, w, 16);
        c.Fill(x, y, w, 16, UiColors.Background);
        c.Frame(x, y, w, 16, ink);
        c.Text(x + 5, y + 4, label, UiColors.Text);
    }
}
