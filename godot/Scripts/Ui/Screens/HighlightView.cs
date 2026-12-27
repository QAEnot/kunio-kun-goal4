using System;
using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Boot;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Game.Content.Statistics;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Ui.Screens;

/// <summary>Local results overlay. The room keeps ticking and the results music continues.</summary>
public partial class HighlightView : UiScreenView
{
    private SeriesHighlights _series = null!;
    private HighlightPlayer _player = null!;
    private TextureRect _picture = null!;
    private ImageTexture? _texture;
    private Image? _image;
    private byte[] _rgb = [];
    private (int Clip, int Frame) _shown = (-1, -1);
    protected override byte Tune => 0;
    private SoundMix? _music;

    public override void _EnterTree()
    {
        base._EnterTree();
        if (KunioSession.Prg != null && MenuMusic.Get(this).Mixer is { } mixer)
        {
            _music = mixer;
            mixer.BackgroundMusic = true;
        }
    }

    private void RestoreMusic()
    {
        if (_music == null) return;
        _music.BackgroundMusic = false;
        _music = null;
    }

    public override void _ExitTree()
    {
        RestoreMusic();
        base._ExitTree();
    }

    internal static HighlightView? Open(UiScreenView parent, SeriesHighlights series)
    {
        if (!parent.ReadPads || series.Count == 0) return null;
        parent.ReadPads = false;
        var view = new HighlightView { _series = series, _player = new HighlightPlayer(series) };
        parent.AddChild(view);
        return view;
    }

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        _picture = new TextureRect
        {
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            TextureFilter = TextureFilterEnum.Nearest,
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(_picture);
        return new HighlightScreen(ClientText.For(settings), _player, Close);
    }

    private void Close()
    {
        RestoreMusic();
        ReadPads = false;
        ((UiScreenView)GetParent()).ReadPads = true;
        QueueFree();
    }

    public override void _Process(double delta)
    {
        if (!ReadPads) return;
        if (_series.Count == 0) { Close(); return; }
        if (_texture != null) _player.Advance(delta);
        if (_player.Finished) { Close(); return; }
        base._Process(delta);
        if (!ReadPads) return;
        Rect2 menu = CanvasRect;
        float unit = menu.Size.Y / Canvas.Height;
        _picture.Position = new Vector2(0, menu.Position.Y + 20 * unit);
        _picture.Size = new Vector2(Size.X, 174 * unit);
        if (_shown == (_player.Clip, _player.Frame)) return;
        _shown = (_player.Clip, _player.Frame);
        try
        {
            var p = _series.Read(_player.Clip, _player.Frame, _rgb);
            _rgb = p.Rgb;
            if (_image == null || _image.GetWidth() != p.Width || _image.GetHeight() != p.Height)
            {
                _image = Image.CreateFromData(p.Width, p.Height, false, Image.Format.Rgb8, _rgb);
                _picture.Texture = _texture = ImageTexture.CreateFromImage(_image);
            }
            else
            {
                _image.SetData(p.Width, p.Height, false, Image.Format.Rgb8, _rgb);
                _texture!.Update(_image);
            }
        }
        catch (System.IO.IOException e)
        {
            GD.PrintErr($"Cannot read goal highlights: {e.Message}");
            Close();
        }
    }
}

internal sealed class HighlightScreen : UiScreen
{
    private readonly HighlightPlayer _player;
    private readonly Action _close;

    internal HighlightScreen(Strings text, HighlightPlayer player, Action close) : base(text)
    {
        _player = player;
        _close = close;
        Init();
    }

    protected override void Build() => Elements.Add(new Controls(this, _player));

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & PadBits.B) != 0) _close();
        else if ((pressed & (PadBits.A | PadBits.Start)) != 0) _player.Paused = !_player.Paused;
        else if ((pressed & PadBits.Right) != 0) _player.Move(1);
        else if ((pressed & PadBits.Left) != 0) _player.Move(-1);
        return true;
    }

    private sealed class Controls(HighlightScreen screen, HighlightPlayer player) : UiElement
    {
        public override void Draw(UiCanvas c, bool focused)
        {
            var t = screen.Text;
            var goal = player.Goal;
            string game = t.Format("highlights.game", goal.Game);
            if (goal.Shootout) game += " " + t["highlights.penalties"];
            c.Text(8, 7, game, UiColors.Picked);
            string count = $"{t["highlights.goals"]} {player.Clip + 1}/{player.Count}";
            c.Text(248 - UiCanvas.Measure(count), 7, count, UiColors.Text);
            c.Fill(8, 198, 240, 2, UiColors.Board);
            c.Fill(8, 198, 240 * (player.Frame + 1) / goal.Frames, 2, UiColors.Picked);
            c.Text(8, 207, $"« {t["highlights.goals"]} »", UiColors.Tab);
            c.Centred(207, $"A {(player.Paused ? t["highlights.play"] : t["stats.pause"])}", UiColors.Picked);
            string back = "B " + t["common.back"];
            c.Text(248 - UiCanvas.Measure(back), 207, back, UiColors.Text);
            screen.Arrows(0, 202, 80, 22);
            screen.Click(80, 202, 96, 22, () => screen.Command(PadBits.A));
            screen.Click(176, 202, 80, 22, () => screen.Command(PadBits.B));
        }
    }
}
