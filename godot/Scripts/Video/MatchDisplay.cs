using System;
using Godot;
using Kunio.Client.Debug;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Game.Core;

namespace Kunio.Client.Video;

/// <summary>One screen per match scene. The runner owns the frame source, its clock and its audio.
/// This class takes at most one picture per host callback, including callbacks with no new ticks.</summary>
internal sealed class MatchDisplay : IDisposable
{
    private readonly TextureRect _screen;
    private readonly Viewport _viewport;
    private readonly ClientSettings _settings;
    private readonly NesPalette? _palette;
    private readonly DebugFrameSource? _debug;
    private readonly ColorRect _backdrop;
    private readonly FillFrame? _border;
    private readonly byte[] _colours = new byte[PpuFrameSource.ExtraColours];
    private byte[] _indices = [];
    private PpuFrameSource _source;
    private readonly ImageTexture _texture;
    private (int Width, int Height)? _windowOverride;

    public MatchFrameBuffer Buffer { get; } = new();
    public Image Picture { get; }
    public bool Blank { get; private set; } = true;
    public bool Fill => _border != null;
    public event Action? TileChanged;

    public MatchDisplay(TextureRect screen, ClientSettings settings, PpuFrameSource source,
        NesPalette? palette, (int Width, int Height)? windowOverride = null)
    {
        _screen = screen;
        _viewport = screen.GetViewport();
        _settings = settings;
        _palette = palette;
        _source = source;
        _windowOverride = windowOverride;
        VideoApplier.ApplyWindow(settings);
        var parent = screen.GetParent();
        if (palette == null) _debug = new DebugFrameSource();
        else if (source.ViewRule == ClassicViewRule.Fill)
        {
            _border = new FillFrame { Visible = false };
            parent.AddChild(_border);
            parent.MoveChild(_border, screen.GetIndex());
            FitCanvas();
        }

        int width = source.Width, height = source.Height;
        Buffer.Arrange(width, height, (0, 0, width, height));
        if (Fill) SetContentRect();
        Picture = Image.CreateEmpty(width, height, false, Image.Format.Rgb8);
        _texture = ImageTexture.CreateFromImage(Picture);
        screen.Texture = _texture;
        VideoApplier.ApplyScreen(settings, screen);
        _backdrop = Backdrop.Create(parent);
        _viewport.SizeChanged += OnResize;
    }

    // The local introduction and the match can run in the same scene.
    public void SwitchSource(PpuFrameSource source)
    {
        _source = source;
        if (Fill) FitCanvas();
    }

    internal void SetWindowOverride((int Width, int Height) size)
    {
        if (!Fill || _windowOverride == size) return;
        _windowOverride = size;
        FitCanvas();
    }

    private void FitCanvas()
    {
        var area = _screen.GetViewportRect().Size;
        var (width, height) = _windowOverride ?? ((int)area.X, (int)area.Y);
        var fit = VideoApplier.FillScale(Math.Max(1, width), Math.Max(1, height));
        _source.SetCanvas(fit.CanvasWidth, fit.CanvasHeight);
    }

    private void OnResize()
    {
        if (Fill) FitCanvas();
        VideoApplier.ApplyScreen(_settings, _screen);
    }

    private void SetContentRect()
    {
        var (x, y, width, height) = Buffer.Content;
        _screen.SetMeta(VideoApplier.FillMeta, new Rect2I(x, y, width, height));
    }

    public bool Present(bool recovering = false, VersusArt? versus = null, long versusFrame = 0, MatchProfile? profile = null,
        bool idleNetworkTick = false)
    {
        if (!_source.PresentFrame(ref _indices, _colours, recovering, idleNetworkTick)) return false;
        var change = Buffer.Arrange(_source.TakenWidth, _source.TakenHeight, _source.TakenContent);
        var (x, y, width, height) = Buffer.Content;
        byte[] rgb = Buffer.Rgb;
        Image? previousTile = _border?.Tile;
        if (_palette != null)
        {
            profile?.Rgb.Start();
            Buffer.Convert(_palette, _indices, _source.HasExtraColours ? _colours : null);
            profile?.Rgb.Stop();
            profile?.Art.Start();
            _source.PaintTakenArt(rgb, width, height, x, y);
            versus?.Draw(rgb, width, height, versusFrame, vehicle: false);
            _backdrop.Color = _source.TakenField || _source.TakenStadium ? Backdrop.Colour
                : Backdrop.FillPillarbox(rgb, width, height, presentation: versus != null);
            if (_border != null)
            {
                _border.Visible = _source.TakenField && _border.UpdateArt(_source, _colours);
            }
            // The vehicle crosses the margins. Paint it after the pillarboxes.
            versus?.DrawVehicle(rgb, width, height);
            profile?.Art.Stop();
        }
        else
        {
            _debug!.Step = _source.Steps;
            _debug.Render(_source.Ram, rgb);
        }
        Blank = _palette != null && SceneTransition.IsBlank(rgb, width, _source.TakenField);

        profile?.ImageData.Start();
        Picture.SetData(width, height, false, Image.Format.Rgb8, rgb);
        profile?.ImageData.Stop();
        profile?.Texture.Start();
        if (change == MatchFrameBuffer.Change.Size) _texture.SetImage(Picture);
        else _texture.Update(Picture);
        profile?.Texture.Stop();
        if (change != MatchFrameBuffer.Change.None)
        {
            if (Fill) SetContentRect();
            VideoApplier.ApplyScreen(_settings, _screen);
        }
        if (previousTile != _border?.Tile) TileChanged?.Invoke();
        return true;
    }

    internal void SavePreview(string path)
    {
        if (_border == null) return;
        var (x, y, width, height) = Buffer.Content;
        using var preview = FillFrame.Preview(Picture, new Rect2I(x, y, width, height),
            Buffer.CanvasWidth, Buffer.CanvasHeight, _border.Tile);
        preview.SavePng(path);
    }

    public void Dispose()
    {
        _viewport.SizeChanged -= OnResize;
        _texture.Dispose();
        Picture.Dispose();
    }
}
