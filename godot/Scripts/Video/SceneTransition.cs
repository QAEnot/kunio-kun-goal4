using System;
using System.Collections.Generic;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Loop;
using Kunio.Client.Net;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Video;

/// <summary>Cover only the gap between pictures. The root layer survives scene changes, below settings and dialogs.
/// The intro, versus and stadium fades can also go black without changing Godot scenes.</summary>
public partial class SceneTransition : Control
{
    private static SceneTransition? s_instance;
    private readonly List<ObjectPixel> _pixels = new();
    private WaitingBall? _ball;
    private double _time;
    private int _step = -1;

    internal static bool Showing => s_instance is { Visible: true };

    public static void Install(SceneTree tree)
    {
        if (s_instance != null) return;
        var layer = new CanvasLayer { Name = "SceneTransition", Layer = 1 };
        s_instance = new SceneTransition { Visible = false, MouseFilter = MouseFilterEnum.Ignore, ProcessPriority = 100 };
        layer.AddChild(s_instance);
        tree.Root.CallDeferred(Node.MethodName.AddChild, layer);
    }

    // The modern HUD stays lit while the pitch fades out. Ignore its band when testing the last picture.
    internal static bool IsBlank(ReadOnlySpan<byte> rgb, int width, bool field = false)
    {
        if (field)
        {
            int band = width == ModernView.ClassicWidth
                ? ModernView.ClassicHeight - Kunio.Game.Presentation.ClassicPresentation.FieldLines : Hud.Height;
            rgb = rgb[..^(width * 3 * band)];
        }
        return !rgb.ContainsAnyExcept((byte)0);
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        GetTree().SceneChanged += WatchScene;
        WatchScene();
    }

    public override void _ExitTree()
    {
        GetTree().SceneChanged -= WatchScene;
        s_instance = null;
    }

    private void WatchScene()
    {
        if (GetTree().CurrentScene is { } scene) scene.TreeExiting += BetweenScenes;
        Refresh();
    }

    private void BetweenScenes() => Visible = true;

    private void Refresh()
    {
        bool blank = GetTree().CurrentScene switch
        {
            null => true,
            RomPicker boot => boot.Loading,
            IntroView intro => intro.BlankFrame,
            LobbyScreen lobby => lobby.ShownView == null,
            MatchRunner match => match.BlankFrame,
            NetMatchRunner net => net.BlankFrame,
            _ => false,
        };
        if (Visible != blank) Visible = blank;
    }

    public override void _Process(double delta)
    {
        Refresh();
        if (!Visible) { _time = 0; return; }
        _time += delta;
        int step = _ball?.Step((long)(_time * 60)) ?? (int)(_time * 10) % WaitingBall.Frames;
        if (_step == step) return;
        _step = step;
        QueueRedraw();
    }

    private static Color Ink(byte[] palette, int i = 0) => Color.Color8(palette[i], palette[i + 1], palette[i + 2]);

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Ink(UiColors.BackgroundRgb));
        int scale = Math.Max(1, (int)Size.Y / UiCanvas.DefaultHeight);
        var centre = (Size / 2).Floor();
        void Pixel(int x, int y, int w, int h, Color colour) =>
            DrawRect(new Rect2(centre + new Vector2(x, y) * scale, new Vector2(w, h) * scale), colour);

        // Two banks of moving chevrons in the menu colours. These also animate without a content pack.
        for (int i = 0; i < 3; i++)
        {
            Color colour = i == _step ? Colors.White : Ink(UiColors.TabRgb);
            for (int y = -4; y <= 4; y++)
            {
                int offset = 23 + i * 8 + Math.Abs(y);
                Pixel(-offset - 2, y, 2, 1, colour);
                Pixel(offset, y, 2, 1, colour);
            }
        }
        if (KunioSession.Palette is not { } palette) return;
        if (_ball == null && KunioSession.Prg is { } rom && KunioSession.Chr is { } chr)
        {
            try { _ball = new WaitingBall(rom, chr); }
            catch (NotSupportedException) { return; }
        }
        if (_ball == null) return;
        _ball.Pixels((long)(_time * 60), _pixels);
        PixelBox box = _ball.Box;
        foreach (ObjectPixel p in _pixels)
            Pixel(2 * (p.X - box.X) - box.Width, 2 * (p.Y - box.Y) - box.Height, 2, 2, Ink(palette, 3 * (p.Colour & 63)));
    }
}
