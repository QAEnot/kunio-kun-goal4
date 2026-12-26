using System;
using Godot;

namespace Kunio.Client.Settings;

/// <summary>
/// Applies the video options of <see cref="ClientSettings"/> (E4.7.b): window mode and size, VSync, filter
/// and screen layout (integer scaling, 8:7 aspect, letterbox). Call again after a change.
/// <para>Window modes: <see cref="WindowMode.Fullscreen"/> is Godot's exclusive fullscreen (the display mode may change,
/// cheapest for weak PCs); <see cref="WindowMode.Borderless"/> is Godot's non-exclusive fullscreen (a borderless window
/// over the whole screen). Headless runs (smoke tests) have no window: only the engine options and the layout apply.</para>
/// </summary>
public static class VideoApplier
{
    public const int NesWidth = 256, NesHeight = 240;
    private static (WindowMode Mode, ScreenFormat Screen, int W, int H)? s_lastGeometry;

    /// <summary>Window mode, size and VSync. Rendering has no separate frame cap.</summary>
    public static void ApplyWindow(ClientSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Engine.MaxFps = 0;
        RenderingServer.SetDefaultClearColor(Kunio.Client.Video.Backdrop.Colour);
        if (DisplayServer.GetName() == "headless") return;
        DisplayServer.WindowSetVsyncMode(settings.VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        // Attaching another scene and changing VSync both reapply the same options.
        // A manual resize, move or maximize must survive these calls.
        var geometry = (settings.WindowMode, settings.Screen, settings.WindowWidth, settings.WindowHeight);
        if (s_lastGeometry == geometry) return;
        s_lastGeometry = geometry;
        switch (settings.WindowMode)
        {
            case WindowMode.Fullscreen:
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.ExclusiveFullscreen);
                break;
            case WindowMode.Borderless:
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
                break;
            default:
                if (DisplayServer.WindowGetMode() != DisplayServer.WindowMode.Windowed)
                    DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                var (width, height) = WindowSize(settings.Screen, settings.WindowWidth, settings.WindowHeight);
                var size = new Vector2I(width, height);
                DisplayServer.WindowSetSize(size);
                int screen = DisplayServer.WindowGetCurrentScreen();
                DisplayServer.WindowSetPosition(DisplayServer.ScreenGetPosition(screen) + (DisplayServer.ScreenGetSize(screen) - size) / 2);
                break;
        }
    }

    /// <summary>Keep the selected height when switching formats. Fill retains the player's free window size.</summary>
    public static (int W, int H) WindowSize(ScreenFormat screen, int width, int height)
    {
        if (screen == ScreenFormat.Fill) return (width, height);
        var (w, h) = screen == ScreenFormat.Classic ? (4, 3) : (16, 9);
        height = Math.Min(height, ClientSettings.MaxSize * h / w);
        return ((height * w + h / 2) / h, height);
    }

    /// <summary>The picture size for the settings: 416 × 234 in 16:9, 256 × 240 in 4:3 (E11.e).</summary>
    public static (int Width, int Height) Picture(ClientSettings settings) =>
        settings.Screen is ScreenFormat.Wide or ScreenFormat.Fill ? (WideWidth, WideHeight) : (NesWidth, NesHeight);

    /// <summary>Meta of a <see cref="TextureRect"/> that shows a fill canvas (E19.g): a <see cref="Rect2I"/>, the part of the canvas the
    /// picture holds (E19.h: the drawn rectangle; the frame node behind it draws the rest). <see cref="ApplyScreen"/> places the
    /// picture there by <see cref="FillScale"/> and the sibling <see cref="Kunio.Client.Video.FillFrame"/> over the whole canvas. The
    /// match runner sets it only for a fill match (not for the RAM debug view).</summary>
    public const string FillMeta = "kunio_fill";

    /// <summary>
    /// The fill canvas for a <paramref name="width"/> × <paramref name="height"/> window (E19.a §2): k = the largest integer with
    /// W/k ≥ 416 and H/k ≥ 234, canvas ceil(W/k) × ceil(H/k) drawn at scale k and centred; the overflow (less than k pixels) is
    /// cropped by the window, so X and Y may be negative. A window below 416 × 234 has k = 0: a 416 × 234 canvas fitted
    /// fractionally, as <see cref="Layout(int, int, bool, bool, int, int)"/> fits 16:9. Square pixels.
    /// </summary>
    public static (int K, int CanvasWidth, int CanvasHeight, int X, int Y, int Width, int Height) FillScale(int width, int height)
    {
        int k = Kunio.Game.Presentation.Modern.ModernView.FillScale(width, height);
        (int cw, int ch) = Kunio.Game.Presentation.Modern.ModernView.FillCanvas(width, height);
        if (k == 0)
        {
            (int x, int y, int w, int h) = Layout(width, height, false, false, cw, ch);
            return (0, cw, ch, x, y, w, h);
        }
        return (k, cw, ch, (width - cw * k) >> 1, (height - ch * k) >> 1, cw * k, ch * k);
    }

    public const int WideWidth = 416, WideHeight = 234;

    /// <summary>Filter and layout of the NES picture in a full-window <see cref="TextureRect"/>; re-applied on resize
    /// by <see cref="Attach"/>. The picture is the texture's size (<see cref="Picture"/> when there is none yet). 8:7
    /// pixels apply only to the 256-wide picture: 16:9 has square pixels, so it is exactly 16:9.</summary>
    public static void ApplyScreen(ClientSettings settings, TextureRect screen)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(screen);
        screen.TextureFilter = settings.Filter == ScreenFilter.Linear ? CanvasItem.TextureFilterEnum.Linear : CanvasItem.TextureFilterEnum.Nearest;
        screen.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        screen.StretchMode = TextureRect.StretchModeEnum.Scale;
        screen.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        Vector2 area = screen.GetViewportRect().Size;
        if (screen.HasMeta(FillMeta))
        {
            var fill = FillScale((int)area.X, (int)area.Y);
            Rect2I content = screen.GetMeta(FillMeta).AsRect2I();
            float sx = fill.Width / (float)fill.CanvasWidth, sy = fill.Height / (float)fill.CanvasHeight;
            screen.Position = new Vector2(fill.X + content.Position.X * sx, fill.Y + content.Position.Y * sy);
            screen.Size = new Vector2(content.Size.X * sx, content.Size.Y * sy);
            if (screen.GetParent()?.GetNodeOrNull<Kunio.Client.Video.FillFrame>(Kunio.Client.Video.FillFrame.NodeName) is { } frame)
                frame.Place(fill.X, fill.Y, fill.Width, fill.Height, fill.CanvasWidth, fill.CanvasHeight);
            return;
        }
        (int pw, int ph) = screen.Texture is { } t ? (t.GetWidth(), t.GetHeight()) : Picture(settings);
        bool nes8x7 = settings.Aspect == AspectMode.Nes8x7 && pw == NesWidth;
        (int x, int y, int w, int h) = Layout((int)area.X, (int)area.Y, settings.IntegerScaling, nes8x7, pw, ph);
        screen.Position = new Vector2(x, y);
        screen.Size = new Vector2(w, h);
    }

    /// <summary>Applies everything and keeps the layout right when the window size changes.</summary>
    public static void Attach(ClientSettings settings, TextureRect screen)
    {
        ApplyWindow(settings);
        ApplyScreen(settings, screen);
        screen.GetViewport().SizeChanged += () => { if (GodotObject.IsInstanceValid(screen)) ApplyScreen(settings, screen); };
    }

    /// <summary>
    /// The picture rectangle in an area of <paramref name="width"/> × <paramref name="height"/>, centred (the rest is
    /// the black clear colour). Integer scaling: the largest k ≥ 1 with 256·k (8:7: round(256·k·8/7)) × 240·k inside
    /// the area; when even k = 1 does not fit, the fitted size. Otherwise the largest size with the picture's aspect
    /// (256:240, or 8:7 pixels: 2048:1680) that fits.
    /// </summary>
    public static (int X, int Y, int Width, int Height) Layout(int width, int height, bool integer, bool nes8x7) =>
        Layout(width, height, integer, nes8x7, NesWidth, NesHeight);

    /// <summary><see cref="Layout(int, int, bool, bool)"/> for a <paramref name="pictureWidth"/> × <paramref name="pictureHeight"/> picture.</summary>
    public static (int X, int Y, int Width, int Height) Layout(int width, int height, bool integer, bool nes8x7, int pictureWidth, int pictureHeight)
    {
        if (width <= 0 || height <= 0) return (0, 0, 0, 0);
        int w, h;
        if (integer && width >= Wide(1, nes8x7, pictureWidth) && height >= pictureHeight)
        {
            int k = Math.Min(height / pictureHeight, width / pictureWidth);
            while (k > 1 && Wide(k, nes8x7, pictureWidth) > width) k--;
            w = Wide(k, nes8x7, pictureWidth);
            h = pictureHeight * k;
        }
        else
        {
            double aspect = (nes8x7 ? pictureWidth * 8.0 / 7.0 : pictureWidth) / pictureHeight;
            if (width >= height * aspect) { h = height; w = (int)Math.Round(height * aspect); }
            else { w = width; h = (int)Math.Round(width / aspect); }
        }
        return ((width - w) / 2, (height - h) / 2, w, h);
    }

    private static int Wide(int k, bool nes8x7, int pictureWidth) => nes8x7 ? (int)Math.Round(pictureWidth * k * 8.0 / 7.0) : pictureWidth * k;

    /// <summary>Headless self-check of <see cref="Layout"/> for the smoke test; throws on a wrong rectangle.</summary>
    public static void Smoke()
    {
        if (WindowSize(ScreenFormat.Classic, 1280, 720) != (960, 720)
            || WindowSize(ScreenFormat.Wide, 1024, 720) != (1280, 720)
            || WindowSize(ScreenFormat.Fill, 1024, 720) != (1024, 720))
            throw new InvalidOperationException("Window format mismatch.");
        Expect(Layout(1024, 720, true, true), (73, 0, 878, 720));         // k = 3: round(3·256·8/7 = 877.7)
        Expect(Layout(1024, 720, true, false), (128, 0, 768, 720));
        Expect(Layout(1920, 1080, true, true), (375, 60, 1170, 960));     // k = 4: round(1170.3)
        Expect(Layout(1920, 1080, false, true), (301, 0, 1317, 1080));    // 1080·(2048/1680) = 1316.6
        Expect(Layout(200, 200, true, false), (0, 6, 200, 188));          // smaller than k = 1: fitted
        Expect(Layout(1920, 1080, true, false, WideWidth, WideHeight), (128, 72, 1664, 936));   // 16:9, k = 4
        Expect(Layout(2560, 1440, true, false, WideWidth, WideHeight), (32, 18, 2496, 1404));   // k = 6
        Expect(Layout(1920, 1080, false, false, WideWidth, WideHeight), (0, 0, 1920, 1080));    // fills a 16:9 screen
        Expect(Layout(1024, 720, true, false, WideWidth, WideHeight), (96, 126, 832, 468));     // k = 2
        // E19.a §3: fill canvases (k, canvas, placement); the overflow of ceil(W/k)·k is centred and cropped.
        ExpectFill(FillScale(1280, 720), (3, 427, 240, -1, 0, 1281, 720));
        ExpectFill(FillScale(1366, 768), (3, 456, 256, -1, 0, 1368, 768));
        ExpectFill(FillScale(1600, 900), (3, 534, 300, -1, 0, 1602, 900));
        ExpectFill(FillScale(1920, 1080), (4, 480, 270, 0, 0, 1920, 1080));
        ExpectFill(FillScale(1920, 1200), (4, 480, 300, 0, 0, 1920, 1200));
        ExpectFill(FillScale(2560, 1440), (6, 427, 240, -1, 0, 2562, 1440));
        ExpectFill(FillScale(3840, 2160), (9, 427, 240, -2, 0, 3843, 2160));
        ExpectFill(FillScale(2560, 1080), (4, 640, 270, 0, 0, 2560, 1080));
        ExpectFill(FillScale(3440, 1440), (6, 574, 240, -2, 0, 3444, 1440));
        ExpectFill(FillScale(5120, 1440), (6, 854, 240, -2, 0, 5124, 1440));
        ExpectFill(FillScale(1024, 768), (2, 512, 384, 0, 0, 1024, 768));
        ExpectFill(FillScale(1280, 1024), (3, 427, 342, -1, -1, 1281, 1026));
        ExpectFill(FillScale(800, 600), (1, 800, 600, 0, 0, 800, 600));
        ExpectFill(FillScale(400, 300), (0, 416, 234, 0, 37, 400, 225));                    // below 416 × 234: fitted
        GD.Print("KUNIO SMOKE VIDEO ok");
    }

    private static void ExpectFill((int, int, int, int, int, int, int) got, (int, int, int, int, int, int, int) want)
    {
        if (got != want) throw new InvalidOperationException($"VideoApplier.FillScale: got {got}, expected {want}.");
    }

    private static void Expect((int, int, int, int) got, (int, int, int, int) want)
    {
        if (got != want) throw new InvalidOperationException($"VideoApplier.Layout: got {got}, expected {want}.");
    }
}
