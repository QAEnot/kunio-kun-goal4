using System;
using System.Collections.Generic;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Ui;

/// <summary>
/// Base of the new screens (E14.a): elements at fixed lines, the focus, and pad navigation. Plain C#: the host feeds the four pad bytes
/// (<see cref="PadBits"/>) once a frame with <see cref="Update"/> and draws with <see cref="Render"/>.
/// <list type="bullet">
/// <item>Up/down move the focus over the focusable elements (wrapping); left/right change the focused row's value.</item>
/// <item>B goes back (developer 2026-12-02): to the previous setting, and on the first one to the previous screen (<see cref="Back"/>).</item>
/// <item>A moves on (developer 2026-12-02): unless the focused element uses it (<see cref="UiElement.Activate"/>), the focus goes to the next
/// setting, and on the last one the screen is done as with Start.</item>
/// <item>Only the pads in <see cref="Owners"/> steer: a general screen follows player 1 (pad 0); a team's own screen its captain (developer:
/// 1© team 1, 2© team 2), which the subclass sets.</item>
/// <item>A press acts once. A held direction repeats after one third of a second and then every 100 ms.</item>
/// <item>E22.h: every press of a steering pad asks for the original menus' sound (<see cref="Sound"/>), by button as 05:817E/83F4 does:
/// Start or A <see cref="ChooseSound"/> $33, B <see cref="CancelSound"/> $34, a direction (also a repeat) <see cref="MoveSound"/> $32,
/// Select none; also on screens with their own input (<see cref="Handle"/>).</item>
/// </list>
/// </summary>
public abstract partial class UiScreen
{
    // Keep the original menu cadence of 20 and 6 frames at 60 Hz even when rendering is uncapped.
    private const double RepeatDelay = 20.0 / 60, RepeatEvery = 6.0 / 60;

    /// <summary>E22.h: the original's menu sounds (requests to 07:C002 from bank 05): cursor 05:844A, choose 05:8403/840E, back 05:843D.</summary>
    public const byte MoveSound = 0x32, ChooseSound = 0x33, CancelSound = 0x34;
    private const byte Directions = PadBits.Up | PadBits.Down | PadBits.Left | PadBits.Right;

    private readonly byte[] _previous = new byte[PadBindings.Pads];
    private readonly double[] _untilRepeat = new double[PadBindings.Pads];

    protected UiScreen(Strings text) => Text = text ?? throw new ArgumentNullException(nameof(text));

    /// <summary>The strings of the player's language (E15.a); a screen has no text of its own.</summary>
    public Strings Text { get; private set; }

    public List<UiElement> Elements { get; } = new();

    /// <summary>Index in <see cref="Elements"/> of the focused element, -1 for none.</summary>
    public int Focus { get; set; } = -1;

    public UiElement? Focused => Focus >= 0 && Focus < Elements.Count ? Elements[Focus] : null;

    /// <summary>Bit n: pad n steers this screen. Default: player 1.</summary>
    public int Owners { get; set; } = 1;

    /// <summary>A pressed (on the focused element, by <paramref name="pad"/>), before the focus moves on.</summary>
    public event Action<int>? Confirmed;

    /// <summary>B pressed by <paramref name="pad"/> on the first setting: leave the screen.</summary>
    public event Action<int>? Back;

    /// <summary>E22.h: the sound of a press (<see cref="MoveSound"/>, <see cref="ChooseSound"/> or <see cref="CancelSound"/>).</summary>
    public event Action<byte>? Sound;

    /// <summary>Start pressed by <paramref name="pad"/> (the screen is done).</summary>
    public event Action<int>? Started;

    /// <summary>Builds the elements in the current language; called again by <see cref="Relabel"/>.</summary>
    protected abstract void Build();

    /// <summary>Call once after construction (subclasses set their fields first).</summary>
    public void Init()
    {
        _regions.Clear();
        _targets.Clear();
        ClearPointer();
        Elements.Clear();
        Build();
        if (Focused?.Focusable != true) Focus = Next(-1, 1);
    }

    /// <summary>The same screen in another language: rebuilt, keeping the focus (values are kept by the subclass's own state).</summary>
    public void Relabel(Strings text)
    {
        Text = text ?? throw new ArgumentNullException(nameof(text));
        int focus = Focus;
        _regions.Clear();
        _targets.Clear();
        ClearPointer();
        Elements.Clear();
        Build();
        Focus = focus;
        if (Focused?.Focusable != true) Focus = Next(-1, 1);
    }

    /// <summary>Sample all four pads. Synthetic input defaults to a 60 Hz clock.</summary>
    public void Update(ReadOnlySpan<byte> pads, double delta = 1.0 / 60)
    {
        if (pads.Length < PadBindings.Pads) throw new ArgumentException("Four pad bytes are required.", nameof(pads));
        for (int pad = 0; pad < PadBindings.Pads; pad++)
        {
            byte held = pads[pad], previous = _previous[pad], pressed = (byte)(held & ~previous);
            _previous[pad] = held;
            bool steering = (Owners >> pad & 1) != 0;
            if (!steering || (held & Directions) == 0 || (held & Directions) != (previous & Directions) || pressed != 0)
                _untilRepeat[pad] = RepeatDelay;
            else
            {
                _untilRepeat[pad] -= delta;
                if (_untilRepeat[pad] <= 1e-9) // tolerate rounding at an exact repeat boundary
                {
                    pressed = (byte)(held & Directions);
                    // Keep fractional frame overshoot, but discard missed repeats after a stall.
                    _untilRepeat[pad] = delta >= RepeatEvery ? RepeatEvery : _untilRepeat[pad] + RepeatEvery;
                }
            }
            if (steering) Press(pad, pressed);
        }
    }

    /// <summary>E22.e: while true the pads only reach <see cref="Handle"/>, without a sound or the default navigation.</summary>
    protected virtual bool Muted => false;

    /// <summary>A screen with its own input (two cursors): return true to skip the default navigation for this press.</summary>
    protected virtual bool Handle(int pad, byte pressed) => false;

    private void Press(int pad, byte pressed)
    {
        if (pressed == 0) return;
        if (GestureOwner.Holding) { GestureOwner.CancelGesture(); return; }
        ClearPointer();
        if (Muted) { Handle(pad, pressed); return; }                         // E22.e: e.g. a key being rebound
        if ((pressed & (PadBits.A | PadBits.Start)) != 0) Sound?.Invoke(ChooseSound);
        else if ((pressed & PadBits.B) != 0) Sound?.Invoke(CancelSound);
        else if ((pressed & Directions) != 0) Sound?.Invoke(MoveSound);
        if (Handle(pad, pressed)) return;
        if ((pressed & PadBits.Start) != 0 && Started == null) pressed |= PadBits.A;   // E25.x: Start (Enter) confirms a row where it has no use of its own
        if ((pressed & PadBits.Up) != 0) Move(-1);
        if ((pressed & PadBits.Down) != 0) Move(1);
        if ((pressed & PadBits.Left) != 0) Change(-1);
        if ((pressed & PadBits.Right) != 0) Change(1);
        if ((pressed & PadBits.A) != 0 && Focused?.Activate() != true)
        {
            Focused?.Pick();                                                     // E25.a: a confirmed default is picked too
            Confirmed?.Invoke(pad);
            OnConfirm(pad);
            int next = Following(Focus);
            if (next >= 0) Focus = next;
            else Started?.Invoke(pad);
        }
        if ((pressed & PadBits.B) != 0 && Focused?.Cancel() != true)
        {
            int previous = Preceding(Focus);
            if (previous >= 0) Focus = previous;                                 // B: back to the previous setting
            else { Back?.Invoke(pad); OnBack(pad); }                            // on the first one: the previous screen
        }
        if ((pressed & PadBits.Start) != 0) Started?.Invoke(pad);
    }

    protected virtual void OnConfirm(int pad) { }



    /// <summary>E25.aa: a menu sound outside <see cref="Update"/> (a mouse click).</summary>
    protected void PlaySound(byte sound) => Sound?.Invoke(sound);

    protected virtual void OnBack(int pad) { }

    // The previous focusable element before <from>, without wrapping; -1 at the first one.
    private int Preceding(int from)
    {
        for (int j = from - 1; j >= 0; j--)
            if (Elements[j].Focusable) return j;
        return -1;
    }

    // The next focusable element after <from>, without wrapping; -1 at the last one.
    private int Following(int from)
    {
        for (int j = from + 1; j < Elements.Count; j++)
            if (Elements[j].Focusable) return j;
        return -1;
    }

    /// <summary>Moves the focus to the next focusable element in <paramref name="direction"/> (wrapping).</summary>
    public void Move(int direction)
    {
        int next = Next(Focus, direction);
        if (next >= 0) Focus = next;
    }

    private int Next(int from, int direction)
    {
        for (int i = 1; i <= Elements.Count; i++)
        {
            int j = ((from + direction * i) % Elements.Count + Elements.Count) % Elements.Count;
            if (Elements[j].Focusable) return j;
        }
        return -1;
    }

    /// <summary>Changes the focused row's value.</summary>
    public void Change(int delta) => Focused?.Step(delta);

    /// <summary>E18.f: the side whose marker shows the focus: pad 0 plays the left side, pad 1 the right one (LockerRoomView.Captains), so
    /// the lowest steering pad's parity.</summary>
    public virtual int MarkerSide
    {
        get
        {
            for (int pad = 0; pad < PadBindings.Pads; pad++)
                if ((Owners >> pad & 1) != 0) return pad & 1;
            return 0;
        }
    }

    public void Render(UiCanvas canvas)
    {
        if (canvas is null) throw new ArgumentNullException(nameof(canvas));
        _regions.Clear();
        _targets.Clear();
        canvas.Clear();
        canvas.Side = MarkerSide;
        for (int i = 0; i < Elements.Count; i++) Elements[i].Draw(canvas, i == Focus);
        DrawPointer(canvas);
        DrawGesture(canvas);
    }
}
