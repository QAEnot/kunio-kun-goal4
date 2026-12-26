using System;
using Godot;

namespace Kunio.Client.Input;

/// <summary>
/// Fills the four NES pad bytes from the keyboard and up to four joypads. <see cref="Read"/> is called once per logic
/// step. With <see cref="TapBuffer"/> the current action and direction take priority over
/// the last short tap in each group. Simultaneous opposite directions pass through.
/// </summary>
public sealed class PadReader
{
    public const float StickThreshold = 0.5f;

    private static readonly (JoyButton Button, byte Bit)[] Buttons =
    {
        (JoyButton.A, PadBits.A), (JoyButton.B, PadBits.B), (JoyButton.X, PadBits.B),
        (JoyButton.Start, PadBits.Start), (JoyButton.Back, PadBits.Select),
        (JoyButton.DpadUp, PadBits.Up), (JoyButton.DpadDown, PadBits.Down),
        (JoyButton.DpadLeft, PadBits.Left), (JoyButton.DpadRight, PadBits.Right),
    };

    /// <summary>E25.b: a stick direction held turns off only below this (no chatter of a value hovering at the threshold).</summary>
    public const float StickRelease = 0.3f;

    /// <summary>E25.b: the menu's fixed keys on pad 0 (developer 2026-12-15): arrows, Enter = Start, Space = A; E25.aa: Esc = B
    /// (developer 2026-12-16; it was Backspace).</summary>
    public static readonly (Key Key, byte Bit)[] MenuKeyMap =
    {
        (Key.Up, PadBits.Up), (Key.Down, PadBits.Down), (Key.Left, PadBits.Left), (Key.Right, PadBits.Right),
        (Key.Enter, PadBits.Start), (Key.Space, PadBits.A), (Key.Escape, PadBits.B),
    };

    /// <summary>E25.b: pad 0 also reads <see cref="MenuKeyMap"/>'s keys (UI screens). E25.x: they win over pad 0's own bindings
    /// (Space bound to Start is A here); a key bound on pads 1-3 stays with that pad while it steers the screen (<see cref="Steering"/>).</summary>
    public bool MenuKeys { get; set; }

    /// <summary>E25.aa: bit n: pad n steers the screen (its <c>UiScreen.Owners</c>). A menu key bound on pad 1-3 stays that pad's only
    /// while the pad steers; otherwise the menu key works for pad 0 (developer 2026-12-16: the menu keys always work).</summary>
    public int Steering { get; set; } = 1;

    private readonly byte[] _stick = new byte[PadBindings.Pads];

    private readonly byte[] _latched = new byte[PadBindings.Pads];
    private readonly byte[] _previous = new byte[PadBindings.Pads];
    private readonly byte[] _ignored = new byte[PadBindings.Pads];

    public PadReader(PadBindings bindings) => Bindings = bindings ?? throw new ArgumentNullException(nameof(bindings));

    public PadBindings Bindings { get; private set; }

    // E22.f: while the settings overlay is open every other reader reads released pads (a network match sends a neutral pad); when it
    // closes, each reader ignores what is held then (the press that closed it) and takes the saved bindings if they changed.
    private static bool s_blocked;
    private static int s_epoch;
    private static PadBindings? s_saved;
    private int _epoch;

    /// <summary>E22.f: the settings overlay's own reader: not blocked.</summary>
    public bool Overlay { get; set; }

    /// <summary>E22.f: takes <see cref="PadBindings.Load"/>'s bindings when the overlay closes with new ones (false: the smoke's defaults).</summary>
    public bool FollowSaved { get; set; } = true;

    /// <summary>E22.f: the settings overlay opened (true) or closed (false, with the bindings it saved, or null).</summary>
    public static void Block(bool blocked, PadBindings? saved = null)
    {
        s_blocked = blocked;
        if (blocked) return;
        s_saved = saved;
        s_epoch++;
    }

    /// <summary>E22.f: other readers are blocked by the settings overlay.</summary>
    public static bool Blocked => s_blocked;

    /// <summary>Counts short presses between polls (see the class summary). Default false.</summary>
    public bool TapBuffer { get; set; }

    private bool _smoothMotion;

    // Keep the user's separate tap preference intact when switching back to Current.
    internal void ConfigureMatch(bool tapBuffer, bool smoothMotion)
    {
        bool active = tapBuffer || smoothMotion;
        if (_smoothMotion != smoothMotion || TapBuffer != active) ClearTaps();
        _smoothMotion = smoothMotion;
        TapBuffer = active;
    }

    // Godot can deliver both edges before the next _Process. Sample on dispatch as well,
    // without consuming the latch until a player step really takes it.
    internal void OnMatchInput(InputEvent e, int count)
    {
        if (!TapBuffer || s_blocked || e is not (InputEventKey { Echo: false } or InputEventJoypadButton or InputEventJoypadMotion))
            return;
        for (int pad = 0; pad < count; pad++)
        {
            // Reconstruct button transitions in event order. The live state returned by
            // Current can already include a later release or another press in this batch.
            byte held = Current(pad), changed = 0;
            if (e is InputEventKey key && key.PhysicalKeycode != Key.None)
            {
                for (int i = 0; i < PadBits.All.Length; i++)
                    if (Bindings.Keys[pad, i] == key.PhysicalKeycode) changed |= PadBits.All[i].Bit;
            }
            else if (e is InputEventJoypadButton button && Bindings.Joypad[pad] >= 0)
            {
                var devices = Godot.Input.GetConnectedJoypads();
                int slot = Bindings.Joypad[pad];
                if (slot < devices.Count && devices[slot] == button.Device)
                    foreach (var binding in Buttons)
                        if (binding.Button == button.ButtonIndex) changed |= binding.Bit;
            }
            if (e is not InputEventJoypadMotion)
            {
                if (changed == 0) continue;
                held = (byte)(e.IsPressed() ? _previous[pad] | changed : _previous[pad] & ~changed);
            }
            Buffer(pad, (byte)(held & ~_ignored[pad]));
        }
    }

    internal byte ReadOne(int pad, bool paused = false) => Consume(pad, Current(pad), paused);

    internal byte Consume(int pad, byte held, bool paused)
    {
        byte value = Buffer(pad, held);
        _latched[pad] = 0;
        // While paused only Start can be used as a short tap. A released action
        // during the countdown must not turn into a kick on the resume step.
        if (_smoothMotion && paused) value &= (byte)(held | PadBits.Start);
        return value;
    }

    /// <summary>Call every rendered frame: latches what is held for the tap buffer.</summary>
    public void Sample()
    {
        if (!TapBuffer) return;
        for (int pad = 0; pad < PadBindings.Pads; pad++) Buffer(pad, Current(pad));
    }

    // A render frame can poll the network without taking a simulation step.
    // Keep its presses until that step, but never carry them across the overlay.
    internal byte Buffer(int pad, byte held)
    {
        if (!TapBuffer || (!Overlay && s_blocked))
        {
            _previous[pad] = _latched[pad] = 0;
            return held;
        }
        // E42.j.1, following Hockey8 Smooth. Remember a real combination on its rising
        // edge. OR across samples would turn A, release, B into a synthetic jump.
        const byte actions = PadBits.A | PadBits.B;
        const byte directions = PadBits.Up | PadBits.Down | PadBits.Left | PadBits.Right;
        int pressed = held & ~_previous[pad];
        _previous[pad] = held;
        int saved = _latched[pad] | (pressed & (PadBits.Start | PadBits.Select));
        if ((pressed & actions) != 0) saved = (saved & ~actions) | (held & actions);
        if ((pressed & directions) != 0) saved = (saved & ~directions) | (held & directions);
        _latched[pad] = (byte)saved;
        if ((held & actions) != 0) saved &= ~actions;
        if ((held & directions) != 0) saved &= ~directions;
        return (byte)(saved | held);
    }

    internal void ClearTaps()
    {
        Array.Clear(_latched);
        Array.Clear(_previous);
    }

    /// <summary>The pad bytes for this logic step (4 bytes), then clears the latches.</summary>
    public void Read(Span<byte> pads, bool paused = false)
    {
        if (pads.Length != PadBindings.Pads) throw new ArgumentException("Four pad bytes are required.", nameof(pads));
        for (int pad = 0; pad < PadBindings.Pads; pad++) pads[pad] = ReadOne(pad, paused);
    }

    /// <summary>
    /// A new screen or match calls this when it opens: the buttons held now read as released until they are let go, so the press that
    /// closed the previous screen (Start, A) does not act again on this one (developer 2026-12-02: Start skipped the weather screen).
    /// </summary>
    public void IgnoreHeld()
    {
        ClearTaps();
        for (int pad = 0; pad < PadBindings.Pads; pad++) _ignored[pad] = Held(pad);
    }

    /// <summary>The bits held right now on <paramref name="pad"/> (keyboard OR its joypad), without those <see cref="IgnoreHeld"/> still
    /// masks.</summary>
    public byte Current(int pad)
    {
        if (!Overlay)
        {
            if (s_blocked) return 0;
            if (_epoch != s_epoch)
            {
                _epoch = s_epoch;
                if (FollowSaved && s_saved != null) Bindings = s_saved;
                IgnoreHeld();
            }
        }
        byte held = Held(pad);
        _ignored[pad] &= held;
        return (byte)(held & ~_ignored[pad]);
    }

    private byte Held(int pad)
    {
        byte bits = 0;
        bool menu = MenuKeys && pad == 0;
        for (int i = 0; i < 8; i++)
        {
            Key key = Bindings.Keys[pad, i];
            if (key == Key.None || (menu && IsMenuKey(key))) continue;      // E25.x: on pad 0 a menu key means only its menu bit
            if (Godot.Input.IsPhysicalKeyPressed(key)) bits |= PadBits.All[i].Bit;
        }
        if (menu)
            foreach ((Key key, byte bit) in MenuKeyMap)
                if (!BoundElsewhere(key) && Godot.Input.IsPhysicalKeyPressed(key)) bits |= bit;
        int slot = Bindings.Joypad[pad];
        Godot.Collections.Array<int> connected = Godot.Input.GetConnectedJoypads();
        if (slot >= 0 && slot < connected.Count)
        {
            int device = connected[slot];
            foreach (var binding in Buttons)
                if (Godot.Input.IsJoyButtonPressed(device, binding.Button)) bits |= binding.Bit;
            float x = Godot.Input.GetJoyAxis(device, JoyAxis.LeftX), y = Godot.Input.GetJoyAxis(device, JoyAxis.LeftY);
            byte stick = (byte)(Axis(pad, PadBits.Up, -y) | Axis(pad, PadBits.Down, y) | Axis(pad, PadBits.Left, -x) | Axis(pad, PadBits.Right, x));
            _stick[pad] = stick;
            bits |= stick;
        }
        else _stick[pad] = 0;
        return bits;
    }

    // E25.b: on at StickThreshold, off below StickRelease (developer 2026-12-15: some gamepads acted like turbo on the d-pad).
    private byte Axis(int pad, byte bit, float value) =>
        value >= ((_stick[pad] & bit) != 0 ? StickRelease : StickThreshold) ? bit : (byte)0;

    private static bool IsMenuKey(Key key)
    {
        foreach ((Key menuKey, byte _) in MenuKeyMap)
            if (menuKey == key) return true;
        return false;
    }

    // E25.x: a menu key bound on pads 1-3 stays theirs (two players in the team select); pad 0's own bindings give way to it.
    // E25.aa: only on a screen that pad steers.
    private bool BoundElsewhere(Key key)
    {
        for (int p = 1; p < PadBindings.Pads; p++)
            for (int i = 0; i < 8 && (Steering >> p & 1) != 0; i++)
                if (Bindings.Keys[p, i] == key) return true;
        return false;
    }
}
