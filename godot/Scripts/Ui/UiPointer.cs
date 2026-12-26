using System;
using System.Collections.Generic;
using Kunio.Client.Input;

namespace Kunio.Client.Ui;

public abstract partial class UiScreen
{
    // Custom layouts register their visible hit areas next to the drawing code, in canvas pixels.
    private readonly record struct Target(int X, int Y, int Width, int Height, Action<bool, int>? Action)
    {
        public bool Contains(int x, int y) => x >= X && x < X + Width && y >= Y && y < Y + Height;
    }

    private readonly List<Target> _targets = new();
    private Target? _hover;
    private int _flash;
    internal void Hit(int x, int y, int width, int height, Action<bool, int> action) =>
        _targets.Add(new(x, y, width, height, action));

    internal void Click(int x, int y, int width, int height, Action action) =>
        Hit(x, y, width, height, (click, _) => { if (click) action(); });

    internal void Arrows(int x, int y, int width, int height) =>
        Hit(x, y, width, height, (click, at) =>
        {
            if (click) Command(at < x + width / 2 ? PadBits.Left : PadBits.Right);
        });

    internal void ClearPointer() { _hover = null; _flash = 0; }

    internal virtual int PointerPad
    {
        get
        {
            for (int pad = 0; pad < PadBindings.Pads; pad++)
                if ((Owners & (1 << pad)) != 0) return pad;
            return -1;
        }
    }

    internal virtual void Command(byte button)
    {
        int pad = PointerPad;
        if (pad >= 0) Press(pad, button);
    }

    public virtual bool Pointer(int x, int y, bool click)
    {
        if (PointerPad < 0) return false;
        for (int i = _targets.Count - 1; i >= 0; i--)
        {
            var hit = _targets[i];
            if (!hit.Contains(x, y)) continue;
            // The action may replace the page. A second click must wait for its own hit areas.
            if (click) _targets.Clear();
            hit.Action!(click, x);
            Highlight(hit, click);
            return true;
        }

        for (int i = 0; i < Elements.Count; i++)
        {
            var row = Elements[i];
            if (!row.Focusable) continue;
            if (row is UiOptionGrid grid)
            {
                for (int n = 0; n < grid.Values.Count; n++)
                {
                    var v = grid.Values[n];
                    if (Option(v.X, v.Y, v.Text, n - grid.Selected)) return true;
                }
            }
            else if (row is UiOptionRow options)
            {
                int left = options.X ?? (UiCanvas.DefaultWidth - options.Width) / 2;
                if (options.Label != null) left += UiCanvas.Measure(options.Label) + options.LabelGap;
                for (int n = 0; n < options.Values.Count; n++)
                {
                    string value = options.Values[n];
                    if (Option(left, row.Y, value, n - options.Selected)) return true;
                    left += UiCanvas.Measure(value) + 8;
                }
            }
            else
            {
                int start = row switch { UiValueRow value => value.LabelX, UiToggle toggle => toggle.X,
                    UiActionRow action => action.X, _ => -1 };
                if (start < 0) continue;
                int width = row is UiToggle t ? UiCanvas.Measure(t.Text) + 8 : 248 - start;
                var area = new Target(start - 4, row.Y - 1, width + 4, row is UiToggle ? 8 : 11, null);
                if (!area.Contains(x, y)) continue;
                Select(area);
                if (click)
                {
                    if (row is UiActionRow) row.Activate();
                    else row.Step(row is UiValueRow v && x < v.ValueX ? -1 : 1);
                }
                return true;
            }

            bool Option(int left, int top, string value, int delta)
            {
                var area = new Target(left - 4, top - 1, UiCanvas.Measure(value) + 8, 9, null);
                if (!area.Contains(x, y)) return false;
                Select(area);
                if (click) { row.Pick(); row.Step(delta); }
                return true;
            }

            void Select(Target area)
            {
                if (Focus != i) { Focus = i; PlaySound(MoveSound); }
                if (click) PlaySound(ChooseSound);
                Highlight(area, click);
            }
        }
        ClearPointer();
        return false;
    }

    private void Highlight(Target target, bool pressed)
    {
        _hover = target with { Action = null };
        if (pressed) _flash = 5;
    }

    private void DrawPointer(UiCanvas canvas)
    {
        if (_hover is not { } h) return;
        byte colour = _flash > 0 ? UiColors.Picked : UiColors.Tab;
        if (_flash > 0) _flash--;
        canvas.Fill(h.X, h.Y + h.Height - 1, h.Width, 1, colour);
    }
}
