using System;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Debug;
using Kunio.Client.Input;
using Kunio.Game.Core;

namespace Kunio.Client.Loop;

/// <summary>
/// Runs a match in real time: the NES clock (<see cref="NesClock"/>) decides how many console frames are due; every
/// <c>max($05E6, 1)</c> frames (the wait of the original main loop 07:C478 on the NMI counter) Core runs one logic
/// step. After the frames the <see cref="IFrameSource"/> draws the RAM into the <c>Screen</c> texture. The client holds
/// no game logic: it reads RAM and calls Core.
/// </summary>
public partial class MatchRunner : Node
{
    public const int Width = 256, Height = 240;

    private readonly NesClock _clock = new();
    private readonly byte[] _pads = new byte[4];
    private PadReader _reader = null!;
    private int _smokePlayer = -1, _smokeStartX, _smokeRightPolls;
    private readonly byte[] _rgb = new byte[Width * Height * 3];
    private ClassicMatch? _match;
    private IFrameSource _source = new DebugFrameSource();
    private ImageTexture? _texture;
    private Image? _image;
    private Label _status = null!;
    private long _elapsedUsec;
    private int _frameCounter;
    private string? _stopped;

    /// <summary>The picture provider: the RAM debug view (E4.4.d) until the PPU frames (E4.3.n).</summary>
    public IFrameSource Source { get => _source; set => _source = value ?? throw new ArgumentNullException(nameof(value)); }

    public override void _Ready()
    {
        _status = GetNode<Label>("%Status");
        var screen = GetNode<TextureRect>("%Screen");
        _image = Image.CreateEmpty(Width, Height, false, Image.Format.Rgb8);
        _texture = ImageTexture.CreateFromImage(_image);
        screen.Texture = _texture;
        if (KunioSession.Prg is null || KunioSession.StartState is null)
        {
            Stop("No game data or start state: start the match from the boot screen.");
            return;
        }
        _reader = new PadReader(PadBindings.Load());
        _match = new ClassicMatch(KunioSession.Prg, KunioSession.StartState);
        if (KunioSession.SmokeInput)
        {
            // Synthetic Right on pad 0's default key: the same path as a real key press (event -> PadReader -> Core).
            Godot.Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Right, Keycode = Key.Right, Pressed = true });
            _smokePlayer = _match.Ram[0x568];
            if (_smokePlayer < 12) _smokeStartX = _match.Ram[0x314 + _smokePlayer] | _match.Ram[0x327 + _smokePlayer] << 8;
        }
        _elapsedUsec = 0;
    }

    public override void _Process(double delta)
    {
        if (_match is null || _stopped is not null) return;
        // Godot's frame delta: the measured frame time when playing, exactly 1/fps in Movie Maker mode (--write-movie).
        long micros = (long)(delta * 1_000_000);
        _elapsedUsec += micros;
        int frames = _clock.Advance(micros);
        _reader.Sample();
        try
        {
            for (int i = 0; i < frames; i++)
            {
                _frameCounter++;
                int wait = _match.Ram[0x5E6] == 0 ? 1 : _match.Ram[0x5E6];
                if (_frameCounter < wait) continue;
                _frameCounter = 0;
                _reader.Read(_pads);
                if ((_pads[0] & PadBits.Right) != 0) _smokeRightPolls++;
                _match.Step(_pads);
            }
        }
        catch (NotSupportedException e)
        {
            Stop($"Core stopped at step {_match.Steps}: {e.Message}");
            return;
        }
        if (_source is DebugFrameSource debug) debug.Step = _match.Steps;
        _source.Render(_match.Ram, _rgb);
        _image!.SetData(Width, Height, false, Image.Format.Rgb8, _rgb);
        _texture!.Update(_image);
        string text = $"step {_match.Steps}  screen {_match.Ram[0x58]}/{_match.Ram[0x59]:X2}  dropped frames {_clock.Dropped}";
        _status.Text = text;
        GetWindow().Title = "Kunio — " + text;
        if (KunioSession.SmokeMatchSeconds > 0 && _elapsedUsec >= (long)(KunioSession.SmokeMatchSeconds * 1e6))
        {
            double seconds = _elapsedUsec / 1e6;
            if (KunioSession.SmokeInput)
            {
                int x = _smokePlayer < 12 ? _match.Ram[0x314 + _smokePlayer] | _match.Ram[0x327 + _smokePlayer] << 8 : -1;
                bool ok = _smokePlayer < 12 && _smokeRightPolls == _match.Steps && x > _smokeStartX;
                GD.Print($"KUNIO SMOKE INPUT pad0 object {_smokePlayer} x {_smokeStartX} -> {x}, Right in {_smokeRightPolls}/{_match.Steps} polls: {(ok ? "OK" : "FAILED")}");
                if (!ok) { GetTree().Quit(1); return; }
            }
            GD.Print($"KUNIO SMOKE MATCH steps={_match.Steps} seconds={seconds:F2} rate={_match.Steps / seconds:F1}/s dropped={_clock.Dropped}");
            GetTree().Quit(0);
        }
    }

    private void Stop(string message)
    {
        _stopped = message;
        _status.Text = message;
        GD.PrintErr(message);
        if (KunioSession.SmokeMatchSeconds > 0) { GD.PrintErr("KUNIO SMOKE MATCH FAILED: " + message); GetTree().Quit(1); }
    }
}
