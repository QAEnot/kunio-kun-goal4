using System;
using Godot;

namespace Kunio.Client.Input;

/// <summary>
/// "Press a key or a gamepad button" overlay of the Options screen (E4.7.c). While shown it takes the next key press
/// or joypad button press and raises <see cref="Assigned"/>; Escape cancels (<see cref="Cancelled"/>). A key is stored
/// by its physical code (what <see cref="PadReader"/> checks); a joypad button selects that joypad for the pad (the
/// button layout of a joypad is fixed in <see cref="PadReader"/>). A plain Control (not a Window) so it sees the input
/// before the rest of the screen in <see cref="_Input"/>.
/// </summary>
public partial class RebindDialog : PanelContainer
{
    private Label _label = null!;

    /// <summary>A key (physical code) or a joypad slot (index among the connected joypads) was pressed.</summary>
    public event Action<Key?, int?>? Assigned;

    public event Action? Cancelled;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.Center);
        _label = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        var margin = new MarginContainer();
        foreach (string side in new[] { "left", "top", "right", "bottom" }) margin.AddThemeConstantOverride("margin_" + side, 24);
        margin.AddChild(_label);
        AddChild(margin);
        Visible = false;
    }

    /// <summary>Shows the prompt for <paramref name="what"/> (e.g. "Pad 1 · A").</summary>
    public void Open(string what)
    {
        _label.Text = $"{what}\nPress a key or a gamepad button.\nEscape cancels.";
        Visible = true;
        ResetSize();
        Position = (GetViewportRect().Size - Size) / 2;
    }

    public override void _Input(InputEvent e)
    {
        if (!Visible) return;
        if (Feed(e)) GetViewport().SetInputAsHandled();
    }

    /// <summary>Handles one input event while open; returns true when it was consumed (also used by the smoke test).</summary>
    public bool Feed(InputEvent e)
    {
        if (!Visible) return false;
        switch (Interpret(e))
        {
            case (Outcome.Cancel, _, _):
                Visible = false;
                Cancelled?.Invoke();
                return true;
            case (Outcome.Key, Key key, _):
                Visible = false;
                Assigned?.Invoke(key, null);
                return true;
            case (Outcome.Joypad, _, int slot):
                Visible = false;
                Assigned?.Invoke(null, slot);
                return true;
            case (Outcome.Ignore, _, _):
                return e is InputEventKey or InputEventJoypadButton;            // releases, echoes: swallow, keep waiting
        }
        return false;
    }

    public enum Outcome { Ignore, Cancel, Key, Joypad }

    /// <summary>Key press → its physical code (Escape cancels); joypad button press → the slot of its device among
    /// the connected joypads (−1 when it is not connected any more: ignored); anything else is ignored.</summary>
    public static (Outcome, Key?, int?) Interpret(InputEvent e)
    {
        if (e is InputEventKey k && k.Pressed && !k.Echo)
        {
            Key code = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
            if (code == Key.Escape) return (Outcome.Cancel, null, null);
            return code == Key.None ? (Outcome.Ignore, null, null) : (Outcome.Key, code, null);
        }
        if (e is InputEventJoypadButton j && j.Pressed)
        {
            int slot = Godot.Input.GetConnectedJoypads().IndexOf(j.Device);
            return slot < 0 ? (Outcome.Ignore, null, null) : (Outcome.Joypad, null, slot);
        }
        return (Outcome.Ignore, null, null);
    }
}
