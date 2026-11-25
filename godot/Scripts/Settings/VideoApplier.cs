using System;
using Godot;

namespace Kunio.Client.Settings;

/// <summary>
/// Applies the video options of <see cref="ClientSettings"/> (E4.7.b): window mode and size, VSync, FPS cap, filter,
/// and the screen layout (integer scaling, 8:7 aspect, black letterbox). The sprite-per-line limit is a PPU option
/// (<c>PpuState.SpriteLimit</c>) that the match runner sets. Takes effect immediately; call again after a change.
/// <para>Window modes: <see cref="WindowMode.Fullscreen"/> is Godot's exclusive fullscreen (the display mode may change,
/// cheapest for weak PCs); <see cref="WindowMode.Borderless"/> is Godot's non-exclusive fullscreen (a borderless window
/// over the whole screen). Headless runs (smoke tests) have no window: only the engine options and the layout apply.</para>
/// </summary>
public static class VideoApplier
{
    public const int NesWidth = 256, NesHeight = 240;

    /// <summary>Window mode, size, VSync and FPS cap.</summary>
    public static void ApplyWindow(ClientSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Engine.MaxFps = settings.FpsCap;
        RenderingServer.SetDefaultClearColor(Colors.Black);
        if (DisplayServer.GetName() == "headless") return;
        DisplayServer.WindowSetVsyncMode(settings.VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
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
                var size = new Vector2I(settings.WindowWidth, settings.WindowHeight);
                DisplayServer.WindowSetSize(size);
                int screen = DisplayServer.WindowGetCurrentScreen();
                DisplayServer.WindowSetPosition(DisplayServer.ScreenGetPosition(screen) + (DisplayServer.ScreenGetSize(screen) - size) / 2);
                break;
        }
    }

    /// <summary>Filter and layout of the NES picture in a full-window <see cref="TextureRect"/>; re-applied on resize
    /// by <see cref="Attach"/>.</summary>
    public static void ApplyScreen(ClientSettings settings, TextureRect screen)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(screen);
        screen.TextureFilter = settings.Filter == ScreenFilter.Linear ? CanvasItem.TextureFilterEnum.Linear : CanvasItem.TextureFilterEnum.Nearest;
        screen.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        screen.StretchMode = TextureRect.StretchModeEnum.Scale;
        screen.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        Vector2 area = screen.GetViewportRect().Size;
        (int x, int y, int w, int h) = Layout((int)area.X, (int)area.Y, settings.IntegerScaling, settings.Aspect == AspectMode.Nes8x7);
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
    public static (int X, int Y, int Width, int Height) Layout(int width, int height, bool integer, bool nes8x7)
    {
        if (width <= 0 || height <= 0) return (0, 0, 0, 0);
        int w, h;
        if (integer && width >= Wide(1, nes8x7) && height >= NesHeight)
        {
            int k = Math.Min(height / NesHeight, width / NesWidth);
            while (k > 1 && Wide(k, nes8x7) > width) k--;
            w = Wide(k, nes8x7);
            h = NesHeight * k;
        }
        else
        {
            double aspect = (nes8x7 ? NesWidth * 8.0 / 7.0 : NesWidth) / NesHeight;
            if (width >= height * aspect) { h = height; w = (int)Math.Round(height * aspect); }
            else { w = width; h = (int)Math.Round(width / aspect); }
        }
        return ((width - w) / 2, (height - h) / 2, w, h);
    }

    private static int Wide(int k, bool nes8x7) => nes8x7 ? (int)Math.Round(NesWidth * k * 8.0 / 7.0) : NesWidth * k;

    /// <summary>Headless self-check of <see cref="Layout"/> for the smoke test; throws on a wrong rectangle.</summary>
    public static void Smoke()
    {
        Expect(Layout(1024, 720, true, true), (73, 0, 878, 720));         // k = 3: round(3·256·8/7 = 877.7)
        Expect(Layout(1024, 720, true, false), (128, 0, 768, 720));
        Expect(Layout(1920, 1080, true, true), (375, 60, 1170, 960));     // k = 4: round(1170.3)
        Expect(Layout(1920, 1080, false, true), (301, 0, 1317, 1080));    // 1080·(2048/1680) = 1316.6
        Expect(Layout(200, 200, true, false), (0, 6, 200, 188));          // smaller than k = 1: fitted
        GD.Print("KUNIO SMOKE VIDEO ok");
    }

    private static void Expect((int, int, int, int) got, (int, int, int, int) want)
    {
        if (got != want) throw new InvalidOperationException($"VideoApplier.Layout: got {got}, expected {want}.");
    }
}
