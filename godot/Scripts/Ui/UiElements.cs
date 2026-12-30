using System;
using System.Collections.Generic;
using System.Linq;

namespace Kunio.Client.Ui;

/// <summary>An element of a screen at a fixed line <see cref="Y"/> (NES pixels).</summary>
public abstract class UiElement
{
    public int Y { get; set; }

    internal static int Cycle(int index, int delta, int count) => (index + delta % count + count) % count;

    /// <summary>Takes the focus (up/down stop here).</summary>
    public virtual bool Focusable => false;

    /// <summary>Left/right on the focused element; true when its value changed.</summary>
    public virtual bool Step(int delta) => false;

    /// <summary>A on the focused element; true when the element used it (the own half time's editor), so the focus stays.</summary>
    public virtual bool Activate() => false;

    /// <summary>B on the focused element; true when the element used it (ends the own half time's editor), so the focus stays.</summary>
    public virtual bool Cancel() => false;

    /// <summary>E25.a: A confirmed the focused element's value (changed or not): it is marked as picked (E22.o).</summary>
    public virtual void Pick() { }

    public abstract void Draw(UiCanvas canvas, bool focused);
}

/// <summary>Plain text, centred unless <see cref="X"/> is set.</summary>
public sealed class UiLabel : UiElement
{
    public UiLabel(string text, byte colour = UiColors.Text) { Text = text; Colour = colour; }
    public string Text { get; set; }
    public byte Colour { get; set; }
    public int? X { get; set; }

    public override void Draw(UiCanvas canvas, bool focused)
    {
        if (X is int x) canvas.Text(x, Y, Text, Colour);
        else canvas.Centred(Y, Text, Colour);
    }
}

/// <summary>A section header, centred: "● Режим игры" (the ball icon, T358's main menu) or text between dotted lines (its weather screen).</summary>
public sealed class UiHeader : UiElement
{
    /// <summary>The ball of T358's headers: its font's tile $4000/4 (E15.b), character U+26BD.</summary>
    public const string Ball = "⚽";

    public UiHeader(string text, string? icon = Ball, bool rules = false) { Text = text; Icon = icon; Rules = rules; }
    public string Text { get; set; }
    public string? Icon { get; set; }
    public bool Rules { get; set; }

    /// <summary>Left edge (E18.g: T358's tile column); null: centred.</summary>
    public int? X { get; set; }

    public override void Draw(UiCanvas canvas, bool focused)
    {
        string line = Icon == null ? Text : Icon + " " + Text;
        int x = X ?? canvas.Centred(Y, line, UiColors.Text);
        if (X != null) canvas.Text(x, Y, line, UiColors.Text);
        if (!Rules) return;
        int right = x + UiCanvas.Measure(line);
        canvas.Dots(0, x - 8, Y + 4, UiColors.Text);
        canvas.Dots(right + 8, canvas.Width, Y + 4, UiColors.Text);
    }
}

/// <summary>
/// A row of choices: an optional label, then the values one space apart; the chosen value is white, the others teal (T358); a value the player picked has the E22.o mark. The row with the
/// focus has the marker left of its chosen value (E18.f, T358: no underline). Left/right change the choice (wrapping).
/// </summary>
public sealed class UiOptionRow : UiElement
{
    public UiOptionRow(IEnumerable<string> values, int selected = 0, string? label = null)
    {
        Values = (values ?? throw new ArgumentNullException(nameof(values))).ToList();
        if (Values.Count == 0) throw new ArgumentException("A row needs a value.", nameof(values));
        Label = label;
        Selected = selected;
    }

    public IReadOnlyList<string> Values { get; }
    public string? Label { get; set; }

    /// <summary>Left edge of the label (or of the values without one); null: the row is centred.</summary>
    public int? X { get; set; }

    /// <summary>E18.g: every value white, as on T358's main menu (the marker alone shows the choice); else the chosen one only.</summary>
    public bool Bright { get; set; }
    public bool MarkerAbove { get; set; }

    /// <summary>Gap between the label and the first value, pixels.</summary>
    public int LabelGap { get; set; } = 16;

    private int _selected;
    public int Selected
    {
        get => _selected;
        set => _selected = Math.Clamp(value, 0, Values.Count - 1);
    }

    /// <summary>Raised when <see cref="Step"/> changes the choice.</summary>
    public event Action<int>? Changed;

    public override bool Focusable => true;

    /// <summary>E22.o: the player changed the value on this screen (set by <see cref="Step"/>; the screen may set or clear it).</summary>
    public bool Picked { get; set; }
    public override void Pick() => Picked = true;

    /// <summary>Moves the choice by <paramref name="delta"/>; true when it changed.</summary>
    public override bool Step(int delta)
    {
        int before = _selected;
        Selected = Cycle(_selected, delta, Values.Count);
        if (before == _selected) return false;
        Picked = true;
        Changed?.Invoke(_selected);
        return true;
    }

    public int Width => (Label == null ? 0 : UiCanvas.Measure(Label) + LabelGap) + Values.Sum(v => UiCanvas.Measure(v)) + 8 * (Values.Count - 1);

    public override void Draw(UiCanvas canvas, bool focused)
    {
        int x = X ?? (canvas.Width - Width) / 2;
        if (Label != null)
        {
            canvas.Text(x, Y, Label, UiColors.Text);
            x += UiCanvas.Measure(Label) + LabelGap;
        }
        for (int i = 0; i < Values.Count; i++)
        {
            int w = UiCanvas.Measure(Values[i]);
            canvas.Choice(x, Y, Values[i], i == _selected, Picked, Bright);
            if (focused && i == _selected)
            {
                if (MarkerAbove) canvas.Marker(x + (w - 8) / 2, Y - 12);
                else canvas.Marker(x - 8, Y);
            }
            x += w + 8;
        }
    }
}

/// <summary>A choice among values placed anywhere on the screen (T358's mode block: two columns). Left/right step through them in list order.</summary>
public sealed class UiOptionGrid : UiElement
{
    public UiOptionGrid(IEnumerable<(string Text, int X, int Y)> values, int selected = 0)
    {
        Values = (values ?? throw new ArgumentNullException(nameof(values))).ToList();
        if (Values.Count == 0) throw new ArgumentException("A grid needs a value.", nameof(values));
        Selected = selected;
    }

    public IReadOnlyList<(string Text, int X, int Y)> Values { get; }

    /// <summary>E18.g: every value white, as on T358's main menu (the marker alone shows the choice); else the chosen one only.</summary>
    public bool Bright { get; set; }

    private int _selected;
    public int Selected
    {
        get => _selected;
        set => _selected = Math.Clamp(value, 0, Values.Count - 1);
    }

    public event Action<int>? Changed;

    public override bool Focusable => true;

    /// <summary>E22.o: the player changed the value on this screen.</summary>
    public bool Picked { get; set; }
    public override void Pick() => Picked = true;

    public override bool Step(int delta)
    {
        int before = _selected;
        Selected = Cycle(_selected, delta, Values.Count);
        if (before == _selected) return false;
        Picked = true;
        Changed?.Invoke(_selected);
        return true;
    }

    public override void Draw(UiCanvas canvas, bool focused)
    {
        for (int i = 0; i < Values.Count; i++)
        {
            (string text, int x, int y) = Values[i];
            canvas.Choice(x, y, text, i == _selected, Picked, Bright);
            if (focused && i == _selected) canvas.Marker(x - 8, y);
        }
    }
}

/// <summary>An on/off option ("+пенальти"): white when on (E22.o: marked when the player turned it on), teal when off, grey and skipped by the focus when not <see cref="Enabled"/>.
/// Left/right flip it (A moves on, as on every row).</summary>
public sealed class UiToggle : UiElement
{
    public UiToggle(string text, bool on, int x) { Text = text; On = on; X = x; }
    public string Text { get; set; }
    public bool On { get; set; }
    public int X { get; set; }
    public bool Enabled { get; set; } = true;

    public event Action<bool>? Changed;

    public override bool Focusable => Enabled;

    /// <summary>E22.o: the player flipped it on this screen.</summary>
    public bool Picked { get; set; }
    public override void Pick() => Picked = true;

    public override bool Step(int delta) => Flip();

    private bool Flip()
    {
        if (!Enabled) return false;
        On = !On;
        Picked = true;
        Changed?.Invoke(On);
        return true;
    }

    public override void Draw(UiCanvas canvas, bool focused)
    {
        canvas.Text(X, Y, Text, !Enabled ? UiColors.Dim : UiColors.Choice(On, Picked, bright: false));
        if (Enabled && On && Picked) canvas.PickedMark(X, Y, Text);                          // E22.o
        if (Enabled && Text.StartsWith('+')) canvas.Text(X, Y, "+", UiColors.Text);           // E18.g: T358's "+" is white either way
        if (focused) canvas.Marker(X - 8, Y);
    }
}

/// <summary>E22.e: a setting on one line: the label at <see cref="LabelX"/>, the current value at <see cref="ValueX"/> (white; marked
/// when the player changed it, E22.o; grey when not <see cref="Enabled"/>). Left/right step through the values (wrapping). The marker left of the label.</summary>
public sealed class UiValueRow : UiElement
{
    public UiValueRow(string label, IEnumerable<string> values, int selected = 0)
    {
        Label = label;
        Values = (values ?? throw new ArgumentNullException(nameof(values))).ToList();
        if (Values.Count == 0) throw new ArgumentException("A row needs a value.", nameof(values));
        Selected = selected;
    }

    public string Label { get; set; }
    public IReadOnlyList<string> Values { get; }
    public int LabelX { get; set; } = 16;
    public int ValueX { get; set; } = 136;
    public bool Enabled { get; set; } = true;

    private int _selected;
    public int Selected
    {
        get => _selected;
        set => _selected = Math.Clamp(value, 0, Values.Count - 1);
    }

    public event Action<int>? Changed;

    public override bool Focusable => Enabled;

    /// <summary>E22.o: the player changed the value on this screen.</summary>
    public bool Picked { get; set; }
    public override void Pick() => Picked = true;

    public override bool Step(int delta)
    {
        int before = _selected;
        Selected = Cycle(_selected, delta, Values.Count);
        if (before == _selected) return false;
        Picked = true;
        Changed?.Invoke(_selected);
        return true;
    }

    public override void Draw(UiCanvas canvas, bool focused)
    {
        canvas.Text(LabelX, Y, Label, Enabled ? UiColors.Text : UiColors.Dim);
        if (Enabled && focused && Values.Count > 1)
        {
            canvas.Text(ValueX - 8, Y, "◀", UiColors.Tab);
            int right = ValueX + UiCanvas.Measure(Values[_selected]);
            if (right <= canvas.Width - 8) canvas.Text(right, Y, "▶", UiColors.Tab);
        }
        if (Enabled) canvas.Choice(ValueX, Y, Values[_selected], chosen: true, Picked);
        else canvas.Text(ValueX, Y, Values[_selected], UiColors.Dim);
        if (focused) canvas.Marker(LabelX - 8, Y);
    }
}

/// <summary>E22.e: an action on one line (Управление, Назад): A raises <see cref="Chosen"/> and the focus stays.</summary>
public sealed class UiActionRow : UiElement
{
    public UiActionRow(string text) => Text = text;
    public string Text { get; set; }
    public int X { get; set; } = 16;

    /// <summary>A value shown at <see cref="ValueX"/> (a key's name), or null.</summary>
    public string? Value { get; set; }

    /// <summary>E22.o: the player set <see cref="Value"/> on this screen (a key rebound).</summary>
    public bool Picked { get; set; }
    public override void Pick() => Picked = true;
    public int ValueX { get; set; } = 136;
    public event Action? Chosen;

    public override bool Focusable => true;

    public override bool Activate()
    {
        Chosen?.Invoke();
        return true;
    }

    public override void Draw(UiCanvas canvas, bool focused)
    {
        canvas.Text(X, Y, Text, Value == null ? UiColors.Other : UiColors.Text);
        if (Value != null) canvas.Choice(ValueX, Y, Value, chosen: true, Picked);
        if (focused) canvas.Marker(X - 8, Y);
    }
}
