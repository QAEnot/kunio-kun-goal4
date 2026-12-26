using System;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Client.Video;

namespace Kunio.Client.Ui;

/// <summary>
/// Shows a <see cref="UiScreen"/> (E14.a): the canvas in NES colours of the pack's palette (and T358's navy background, E18.f), the hack's
/// menu objects over it (<see cref="MenuSprites"/>, E18.f), scaled to the window (by a whole number with integer scaling, else to fit)
/// and centred on the shared menu background. The pads (keyboard or gamepads, <see cref="PadReader"/>) drive it once a frame. No Godot theme or font: all text is the pack font.
/// Subclasses create the screen in <see cref="CreateScreen"/>.
/// </summary>
public abstract partial class UiScreenView : Control
{
    private HBoxContainer? _commands;
    private GameButton? _backKey, _startKey;
    private int _topMargin;
    internal void ReserveTop(int height)
    {
        if (_topMargin == height) return;
        _topMargin = height;
        Layout();
    }

    private bool CanPoint => (ReadPads || Screen is Screens.JoinMenuScreen { Editing: >= 0 }) && (Overlay || !PadReader.Blocked);

    private void AddCommands()
    {
        // These screens already expose every action on the canvas, including summary pagination.
        if (Screen is BootMenuScreen or Screens.IntroScreen or Screens.WaitingScreen or UiDemoScreen
            or Screens.InformationScreen or Screens.ForecastScreen or Screens.RoomInfoScreen or Screens.ResultsScreen or Screens.HighlightScreen) return;
        _commands = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _commands.AddThemeConstantOverride("separation", 4);
        AddChild(_commands);
        GameButton Key(string label, byte bits)
        {
            var key = new GameButton { Caption = label, PlayClick = false };
            key.Pressed += () =>
            {
                if (CanPoint && !Busy) Screen.Command(bits);
            };
            _commands.AddChild(key);
            return key;
        }
        Key("◀", PadBits.Left);
        Key("▶", PadBits.Right);
        bool readOnly = Screen is Screens.RoomSettingsScreen { ReadOnly: true };
        if (!readOnly)
        {
            Key("▲", PadBits.Up);
            Key("▼", PadBits.Down);
        }
        _backKey = Key(Screen.Text["common.back"], PadBits.B);
        if (!readOnly) Key("OK", PadBits.A);
        if (Screen is Screens.DraftScreen or Screens.MusicScreen or Screens.StatisticsScreen
            or Screens.CareerScreen or Net.CoopScreen) Key("SELECT", PadBits.Select);
        if (Screen is Screens.RoomSettingsScreen && !readOnly)
            _startKey = Key(Screen.Text["ui.apply"], PadBits.Start);
        else if (!readOnly && Screen is not (Screens.SettingsMenuScreen or Screens.JoinMenuScreen or Screens.StatisticsScreen))
            Key("START", PadBits.Start);
        AddExtraCommands(_commands);
        _commands.MinimumSizeChanged += Layout;
    }

    protected virtual void AddExtraCommands(HBoxContainer bar) { }

    private UiCanvas _canvas = null!;
    private PadReader _reader = null!;
    private NesPalette _palette = null!;
    private TextureRect _rect = null!;
    private ColorRect _backdrop = null!;
    protected virtual Color BackgroundColour => Backdrop.Colour;
    private Image _image = null!;
    private ImageTexture _texture = null!;
    private byte[] _rgb = Array.Empty<byte>();
    private byte[] _dragLabel = Array.Empty<byte>();
    private readonly byte[] _extra = new byte[192 * 3];                     // E18.f: RGB of the indices 64-255 (the navy background)
    private MenuSprites? _sprites;
    private readonly byte[] _pads = new byte[PadBindings.Pads];

    public UiScreen Screen { get; private set; } = null!;
    public ClientSettings Settings { get; private set; } = null!;
    internal (ClientSettings Settings, PadBindings Bindings)? InitialSettings { get; init; }

    /// <summary>False in the smoke test: the pads are not read (the test feeds <see cref="UiScreen.Update"/>).</summary>
    public bool ReadPads { get; set; } = true;

    private bool _reading;
    private ulong _readyStarted, _readyEnded;
    private BusyPanel? _busy;
    internal bool Busy => _busy != null;

    internal void SetBusy(string? message, Action? cancel = null)
    {
        if (message == null)
        {
            if (_busy != null) _reader.IgnoreHeld();
            _busy = null;
            return;
        }
        if (_busy == null)
        {
            _reader.IgnoreHeld();
            _busy = new BusyPanel(_canvas, Screen.Text["net.cancel_wait"], cancel);
        }
        _busy.Message = message;
    }

    // E25.aa: the menu screens shown (not the settings overlay): Esc is their B there, not the settings (SettingsOverlay).
    private static readonly System.Collections.Generic.List<UiScreenView> s_views = new();

    /// <summary>E25.aa: a menu screen (not the settings overlay) reads its pads and is visible: Esc is B there.</summary>
    public static bool MenuShown
    {
        get
        {
            foreach (UiScreenView view in s_views)
                if (view.ReadPads && !view.Overlay && view.IsInsideTree() && view.IsVisibleInTree()) return true;
            return false;
        }
    }

    public override void _EnterTree() => s_views.Add(this);

    public override void _ExitTree() => s_views.Remove(this);

    /// <summary>E22.f: the settings overlay: its pads are read while every other reader is blocked (<see cref="PadReader.Block"/>).</summary>
    public bool Overlay { get; set; }

    protected abstract UiScreen CreateScreen(ClientSettings settings);

    /// <summary>E14.o: the menu tune of this screen (<see cref="Kunio.Client.Audio.MenuMusic"/>); 0: the one playing goes on.</summary>
    protected virtual string MusicKey => Audio.Soundtrack.Assigned(Tune switch
    {
        Audio.MenuMusic.Title => "title", Audio.MenuMusic.Results => "results", _ => "menu"
    });

    protected virtual byte Tune => Kunio.Client.Audio.MenuMusic.Menu;

    public override void _Ready()
    {
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "--startup-log") >= 0) _readyStarted = Time.GetTicksUsec();
        static (ClientSettings, PadBindings) LoadSettings()
        {
            ClientSettings settings = new SettingsStore().Load(out var config);
            return (settings, PadBindings.FromConfig(config));
        }
        (Settings, var bindings) = InitialSettings ?? LoadSettings();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);                     // E22.n: also when added from code (the lobby's screens)
        _backdrop = Backdrop.Create(this);
        _canvas = new UiCanvas(ClientText.Font());
        _palette = new NesPalette(KunioSession.Palette ?? FallbackPalette());
        UiColors.BackgroundRgb.CopyTo(_extra, (UiColors.Background - 64) * 3);
        UiColors.BoardRgb.CopyTo(_extra, (UiColors.Board - 64) * 3);
        UiColors.TabRgb.CopyTo(_extra, (UiColors.Tab - 64) * 3);
        UiColors.CardRgb.CopyTo(_extra, (UiColors.Stat - 64) * 3);
        UiColors.TitleRgb.CopyTo(_extra, (UiColors.TitleBlue - 64) * 3);      // E18.p
        _sprites = MenuSprites.Create(KunioSession.SpriteImage);              // E18.f: the hack's markers and figures
        _canvas.Sprites = _sprites != null;
        _reader = new PadReader(bindings) { Overlay = Overlay, MenuKeys = true };
        _reader.IgnoreHeld();                                                   // the press that opened this screen
        _rgb = new byte[_canvas.Width * _canvas.Height * 3];
        _image = Image.CreateEmpty(_canvas.Width, _canvas.Height, false, Image.Format.Rgb8);
        _texture = ImageTexture.CreateFromImage(_image);
        _rect = new TextureRect { Texture = _texture, StretchMode = TextureRect.StretchModeEnum.Scale, TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore };
        AddChild(_rect);
        Screen = CreateScreen(Settings);
        AddCommands();
        MouseExited += () => Screen.GestureOwner.ClearPointer();
        GetWindow().FocusExited += CancelMouse;
        TreeExiting += () => GetWindow().FocusExited -= CancelMouse;
        Screen.Sound += sound => Kunio.Client.Audio.MenuMusic.Effect(this, sound);   // E22.h
        if (Tune != 0 && ReadPads) Kunio.Client.Audio.MenuMusic.Want(this, Tune, MusicKey);
        Redraw();
        Resized += Layout;
        Layout();
        if (_readyStarted != 0) _readyEnded = Time.GetTicksUsec();
    }

    private void CancelMouse()
    {
        Screen.GestureOwner.CancelGesture();
        MouseDefaultCursorShape = CursorShape.Arrow;
    }

    public override void _Process(double delta)
    {
        if (!CanPoint || Busy || !IsVisibleInTree()) Screen.GestureOwner.CancelGesture();
        else Screen.GestureOwner.AdvanceGesture(delta);
        if (_readyEnded != 0)
        {
            GD.Print($"KUNIO STARTUP menu={Name} setupUs={_readyEnded - _readyStarted} toProcessUs={Time.GetTicksUsec() - _readyEnded}");
            _readyEnded = 0;
        }
        if (_commands != null)
        {
            _commands.Visible = CanPoint && !Busy && Screen.PointerPad >= 0;
            _backKey!.Caption = Screen.Text["common.back"];
            if (_startKey != null) _startKey.Caption = Screen.Text["ui.apply"];
        }
        _busy?.Advance(delta);
        if (ReadPads)
        {
            if (!_reading) _reader.IgnoreHeld();                                // E25.aa: e.g. Esc or Enter that ended a text edit
            _reader.Steering = Screen.Owners;                                   // E25.aa: menu keys bound on pads that do not steer are the menu's
            for (int pad = 0; pad < PadBindings.Pads; pad++) _pads[pad] = _reader.Current(pad);
            if (_busy == null) Screen.Update(_pads, delta);
            else if (_busy.Handle(_pads[0])) return;
        }
        _reading = ReadPads;
        Redraw();
    }

    /// <summary>E25.aa: the mouse on the picture: the screen gets the canvas pixel under it (<see cref="UiScreen.Pointer"/>); a left
    /// click chooses.</summary>
    public override void _GuiInput(InputEvent e)
    {
        if (!CanPoint || e is not InputEventMouse mouse) return;
        var owner = Screen.GestureOwner;
        if (mouse is InputEventMouseButton { Pressed: true } button && button.ButtonIndex != MouseButton.Left)
        {
            if (Busy) return;
            if (owner.Holding) { CancelMouse(); AcceptEvent(); return; }
            byte key = button.ButtonIndex switch
            {
                MouseButton.Right => PadBits.B,
                MouseButton.WheelUp => PadBits.Up,
                MouseButton.WheelDown => PadBits.Down,
                MouseButton.WheelLeft => PadBits.Left,
                MouseButton.WheelRight => PadBits.Right,
                _ => 0
            };
            if (key != 0) { Screen.Command(key); AcceptEvent(); }
            return;
        }
        if (_rect.Size.X <= 0 || _rect.Size.Y <= 0) return;
        Vector2 at = mouse.Position - _rect.Position;
        int x = (int)Math.Floor(at.X * _canvas.Width / _rect.Size.X);
        int y = (int)Math.Floor(at.Y * _canvas.Height / _rect.Size.Y);
        bool inside = x >= 0 && y >= 0 && x < _canvas.Width && y < _canvas.Height;
        if (mouse is InputEventMouseButton { ButtonIndex: MouseButton.Left } left)
        {
            if (left.Pressed && inside)
            {
                if (_busy != null) _busy.Pointer(x, y, true);
                else owner.BeginGesture(x, y);
            }
            else if (!left.Pressed && owner.Holding) owner.EndGesture(x, y);
            else return;
            MouseDefaultCursorShape = CursorShape.Arrow;
            AcceptEvent();
            return;
        }
        if (mouse is not InputEventMouseMotion motion) return;
        if (owner.Holding && (motion.ButtonMask & MouseButtonMask.Left) == 0) owner.CancelGesture();
        if (owner.Holding)
        {
            bool valid = owner.MoveGesture(x, y);
            MouseDefaultCursorShape = !owner.Dragging ? CursorShape.PointingHand : valid ? CursorShape.CanDrop : CursorShape.Forbidden;
            AcceptEvent();
            return;
        }
        if (!inside)
        {
            owner.ClearPointer();
            MouseDefaultCursorShape = CursorShape.Arrow;
            return;
        }
        bool active = _busy?.Pointer(x, y, false) ?? Screen.Pointer(x, y, false);
        bool drag = !Busy && owner.DraggableAt(x, y);
        MouseDefaultCursorShape = drag ? CursorShape.Drag : active ? CursorShape.PointingHand : CursorShape.Arrow;
        if (active || drag) AcceptEvent();
    }

    /// <summary>E25.aa: what is held now reads as released until let go (a key that a rebind took, Esc that left a page).</summary>
    protected void IgnoreHeldPads() => _reader.IgnoreHeld();

    /// <summary>E22.o: the pack's font, palette and menu objects taken again (the boot screen is made before the pack loads; the
    /// built-in font has no Cyrillic, so the texts were boxes).</summary>
    public void ReloadContent()
    {
        _canvas = new UiCanvas(ClientText.Font(), _canvas.Width, _canvas.Height) { Side = _canvas.Side };
        _palette = new NesPalette(KunioSession.Palette ?? FallbackPalette());
        _sprites = MenuSprites.Create(KunioSession.SpriteImage);
        _canvas.Sprites = _sprites != null;
        Redraw();
    }

    /// <summary>E22.e: the pads read again from the saved bindings, keys held now ignored until released (after a rebind).</summary>
    protected void ReloadPads()
    {
        _reader = new PadReader(PadBindings.Load()) { Overlay = Overlay, MenuKeys = true };
        _reader.IgnoreHeld();
    }

    /// <summary>Renders the screen into the texture (also for the smoke test).</summary>
    public void Redraw()
    {
        Screen.Render(_canvas);
        Recolour(_extra);
        _palette.ToRgb(_canvas.Pixels, _rgb, _extra);
        // The carried label must stay above player sprites, including the face at the drop site.
        var label = Screen.GestureOwner.DragLabel;
        int stride = label.Width * 3;
        if (_dragLabel.Length < stride * label.Height) _dragLabel = new byte[stride * label.Height];
        for (int i = 0; i < label.Height; i++)
            Buffer.BlockCopy(_rgb, ((label.Y + i) * _canvas.Width + label.X) * 3, _dragLabel, i * stride, stride);
        _sprites?.Draw(_rgb, _canvas.Width, _canvas.Height, _canvas.Objects);
        for (int i = 0; i < label.Height; i++)
            Buffer.BlockCopy(_dragLabel, i * stride, _rgb, ((label.Y + i) * _canvas.Width + label.X) * 3, stride);
        Finish(_rgb);
        _busy?.Draw(_rgb, _canvas.Width, _palette, _extra);
        // BusyPanel halves the picture brightness behind its dialog, including the surrounding margins.
        _backdrop.Color = Busy ? BackgroundColour.Darkened(0.5f) : BackgroundColour;
        _image.SetData(_canvas.Width, _canvas.Height, false, Image.Format.Rgb8, _rgb);
        _texture.Update(_image);
    }

    public UiCanvas Canvas => _canvas;
    protected Rect2 CanvasRect => _rect.GetRect();

    /// <summary>E18.q: sets this frame's RGB of canvas indices 64-255 (<paramref name="extra"/>: 3 bytes each from index 64) before the
    /// canvas is coloured; the fixed ones (<see cref="UiColors"/>) are already there.</summary>
    protected virtual void Recolour(byte[] extra) { }

    /// <summary>E18.q: changes the finished picture (RGB, sprites included) before it is shown, e.g. the hack's fades.</summary>
    protected virtual void Finish(byte[] rgb) { }

    /// <summary>Saves the last drawn picture (development and smoke screenshots).</summary>
    public void SavePng(string path) => _image.SavePng(path);

    private void Layout()
    {
        Vector2 size = Size;
        if (_commands != null)
        {
            Vector2 bar = _commands.GetCombinedMinimumSize();
            _commands.Size = bar;
            float k = Math.Min(1, size.X / Math.Max(1, bar.X));
            _commands.Scale = Vector2.One * k;
            _commands.Position = new Vector2((size.X - bar.X * k) / 2, size.Y - bar.Y * k - 3).Floor();
            size.Y -= bar.Y * k + 6;
        }
        size.Y -= _topMargin;
        float fit = Math.Min(size.X / _canvas.Width, size.Y / _canvas.Height);
        float scale = Settings.IntegerScaling && fit >= 1 ? (int)fit : Math.Max(fit, 0.25f);
        var shown = new Vector2(_canvas.Width * scale, _canvas.Height * scale).Floor();
        _rect.Size = shown;
        _rect.Position = ((size - shown) / 2).Floor() + Vector2.Down * _topMargin;
    }

    // Without a pack palette (the ROM developer option): grey levels by the NES brightness row, enough to read the screen.
    private static byte[] FallbackPalette()
    {
        var rgb = new byte[NesPalette.Bytes];
        for (int i = 0; i < 64; i++)
        {
            byte v = (i & 0x0F) >= 0x0D ? (byte)0 : (byte)(48 + 64 * (i >> 4));
            rgb[3 * i] = rgb[3 * i + 1] = rgb[3 * i + 2] = v;
        }
        return rgb;
    }
}
