using System;
using System.Collections.Generic;
using Kunio.Client.Boot;
using Kunio.Client.Input;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Ui;

/// <summary>Modal progress at menu resolution. Keep the underlying view alive and dim its finished picture, including sprites.</summary>
internal sealed class BusyPanel
{
    private const int Width = 208, Height = 88;
    private readonly UiCanvas _panel;
    private readonly byte[] _rgb = new byte[Width * Height * 3];
    private readonly List<ObjectPixel> _pixels = new();
    private readonly WaitingBall? _ball;
    private readonly string _cancelLabel;
    private readonly Action? _cancel;
    private readonly int _x, _y;
    private double _time;

    internal BusyPanel(UiCanvas canvas, string cancelLabel, Action? cancel)
    {
        _panel = new UiCanvas(canvas.Font, Width, Height);
        _x = (canvas.Width - Width) / 2;
        _y = (canvas.Height - Height) / 2;
        _cancelLabel = cancelLabel;
        _cancel = cancel;
        if (KunioSession.Prg is { } rom && KunioSession.Chr is { } chr)
        {
            try { _ball = new WaitingBall(rom, chr); }
            catch (NotSupportedException) { } // Animate the chevrons around the font's ball instead.
        }
    }

    internal string Message { get; set; } = "";
    internal void Advance(double delta) => _time += delta;
    internal bool Handle(byte pad)
    {
        if (_cancel == null || (pad & (PadBits.B | PadBits.A | PadBits.Start)) == 0) return false;
        _cancel();
        return true;
    }

    private PixelBox Button => new((Width - UiCanvas.Measure(_cancelLabel)) / 2 - 8, 63, UiCanvas.Measure(_cancelLabel) + 16, 16);

    internal bool Pointer(int x, int y, bool click)
    {
        PixelBox b = Button;
        if (click && x >= _x + b.X && x < _x + b.Right && y >= _y + b.Y && y < _y + b.Bottom) _cancel?.Invoke();
        return true;
    }

    internal void Draw(byte[] picture, int stride, Video.NesPalette palette, byte[] extra)
    {
        for (int i = 0; i < picture.Length; i++) picture[i] >>= 1;
        _panel.Clear();
        _panel.Frame(0, 0, Width, Height, UiColors.Tab);
        _panel.Frame(2, 2, Width - 4, Height - 4, UiColors.Stat);
        int cy = _cancel == null ? 33 : 25;
        DrawBall(Width / 2, cy);
        _panel.Centred(cy + 21, Message, UiColors.Text);
        if (_cancel != null)
        {
            PixelBox b = Button;
            _panel.Frame(b.X, b.Y, b.Width, b.Height, UiColors.Tab);
            _panel.Centred(b.Y + 4, _cancelLabel, UiColors.Picked);
        }
        palette.ToRgb(_panel.Pixels, _rgb, extra);
        for (int y = 0; y < Height; y++)
            Buffer.BlockCopy(_rgb, 3 * y * Width, picture, 3 * ((_y + y) * stride + _x), 3 * Width);
    }

    private void DrawBall(int cx, int cy)
    {
        long frame = (long)(_time * 60);
        int step = _ball?.Step(frame) ?? (int)(_time * 10) % WaitingBall.Frames;
        // The same inward chase as the scene transition, with a pause on the fourth step.
        for (int i = 0; i < 3; i++)
        {
            byte ink = i == step ? UiColors.Text : UiColors.Tab;
            for (int y = -4; y <= 4; y++)
            {
                int dx = 39 - i * 8 + Math.Abs(y);
                _panel.Fill(cx - dx - 2, cy + y, 2, 1, ink);
                _panel.Fill(cx + dx, cy + y, 2, 1, ink);
            }
        }
        if (_ball == null) { _panel.Centred(cy - 4, UiHeader.Ball, UiColors.Text); return; }
        _ball.Pixels(frame, _pixels);
        PixelBox box = _ball.Box;
        foreach (ObjectPixel p in _pixels)
            _panel.Fill(cx + 2 * (p.X - box.X) - box.Width, cy + 2 * (p.Y - box.Y) - box.Height, 2, 2, p.Colour);
    }
}
