using System;
using System.Collections.Generic;
using Kunio.Game.Core;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>
    /// The modern frame (E11.d, research/notes/MODERN_VIEW.md §2), NES colour indices at NES pixel scale:
    /// <list type="bullet">
    /// <item><b>16:9</b> (<see cref="ClassicViewRule.Wide"/>): 416 × 234. Field lines 0-183 = the field view with sprites
    /// and weather (<see cref="ClassicPresentation.ViewPixels"/>, view left <see cref="WideView.Left"/>); lines 184-233 =
    /// the HUD panel: the classic status bar (frame lines 184-233) centred, the sides black, until the new
    /// HUD (E14.f) replaces it (the sides are black, NES colour $0F). Screens without a field view (menus, score sub-screens) are the console frame centred
    /// (pillarbox), lines 3-236.</item>
    /// <item><b>4:3</b> (<see cref="ClassicViewRule.Classic"/>): 256 × 240, the same layers through the original window:
    /// field lines from <see cref="ClassicPresentation.ViewPixels"/>, the compact HUD centred below them.</item>
    /// </list>
    /// Sprites keep their size: one canvas pixel is one NES pixel in both formats.
    /// </summary>
    public static class ModernView
    {
        public const int WideWidth = WideView.Width, WideHeight = 234, HudLines = WideHeight - ClassicPresentation.FieldLines;
        public const int ClassicWidth = PpuFrame.Width, ClassicHeight = PpuFrame.Height;

        /// <summary>The console frame lines dropped above the pillarboxed 240-line frame in 16:9 (6 lines in all).</summary>
        public const int PillarboxTop = (PpuFrame.Height - WideHeight) / 2;

        /// <summary>Lets <paramref name="hud"/>'s map follow the field <paramref name="presentation"/> renders (null detaches).</summary>
        public static void Attach(ClassicPresentation presentation, Hud? hud)
        {
            if (presentation is null) throw new ArgumentNullException(nameof(presentation));
            presentation.FieldRendered = hud == null ? null : new Action<FieldLayer, PpuState>(hud.Follow);
        }

        public static int Width(ClassicViewRule rule) => rule == ClassicViewRule.Wide ? WideWidth : ClassicWidth;

        public static int Height(ClassicViewRule rule) => rule == ClassicViewRule.Wide ? WideHeight : ClassicHeight;

        /// <summary>Composes the frame just rendered by <paramref name="presentation"/> into <paramref name="canvas"/>
        /// (<see cref="Width"/> × <see cref="Height"/> indices). Call it from the frame callback.</summary>
        public static void Compose(ClassicPresentation presentation, PpuFrame frame, Span<byte> canvas) => Compose(presentation, frame, canvas, null);

        /// <summary>As above; with a <paramref name="hud"/> the panel under the field is the new HUD (E14.f) instead of the
        /// original's status bar. Its map follows the field through <see cref="Attach"/>.</summary>
        public static void Compose(ClassicPresentation presentation, PpuFrame frame, Span<byte> canvas, Hud? hud)
        {
            if (presentation is null) throw new ArgumentNullException(nameof(presentation));
            if (frame is null) throw new ArgumentNullException(nameof(frame));
            ClassicViewRule rule = presentation.StepState.ViewRule;
            int width = Width(rule), height = Height(rule);
            if (canvas.Length < width * height) throw new ArgumentException("The canvas is too small.", nameof(canvas));
            bool field = ComposedField(presentation);
            const byte backdrop = 0x0F;                                         // black around the HUD and the 4:3 frames
            if (rule != ClassicViewRule.Wide && !field)
            {
                frame.Pixels.AsSpan(0, width * height).CopyTo(canvas);
                GoalBand(presentation, canvas.Slice(StadiumArt.BandTop * width), width, height - StadiumArt.BandTop);
                return;
            }

            int side = (width - PpuFrame.Width) / 2;
            if (!field)
            {
                if (presentation.StadiumRendered) { Stadium(presentation, frame, canvas, width, 0, 0, width, height, side, -PillarboxTop); return; }
                canvas.Slice(0, width * height).Fill(backdrop);
                for (int y = 0; y < height; y++)
                    frame.Pixels.AsSpan((y + PillarboxTop) * PpuFrame.Width, PpuFrame.Width).CopyTo(canvas.Slice(y * width + side, PpuFrame.Width));
                return;
            }

            presentation.ViewPixels.AsSpan().CopyTo(canvas);
            if (hud != null)
            {
                int padding = (height - WideHeight) / 2;
                canvas.Slice(ClassicPresentation.FieldLines * width, padding * width).Fill(backdrop);
                hud.Render(presentation.FrameRam, presentation.StepState, canvas, width, ClassicPresentation.FieldLines + padding,
                    presentation.Stadium, presentation.GoalBandFrame);
                canvas.Slice((height - padding) * width, padding * width).Fill(backdrop);
                return;
            }
            else
                for (int y = ClassicPresentation.FieldLines; y < height; y++)
                {
                    Span<byte> line = canvas.Slice(y * width, width);
                    line.Fill(backdrop);
                    frame.Pixels.AsSpan(y * PpuFrame.Width, PpuFrame.Width).CopyTo(line.Slice(side, PpuFrame.Width));
                }
            GoalBand(presentation, canvas.Slice(ClassicPresentation.FieldLines * width), width, height - ClassicPresentation.FieldLines);
        }

        // E22.c: T358's "GOAL!" band over the HUD lines (the panel's first line = screen line 184).
        private static void GoalBand(ClassicPresentation presentation, Span<byte> panel, int width, int lines)
        {
            if (presentation.GoalBandFrame > 0 && presentation.Stadium is { } art)
                art.RenderBand(presentation.GoalBandFrame, panel, width, 0, Min(lines, StadiumArt.BandLines));
        }

        // E22.c: a stadium sub-screen filling w × h of the canvas at (x0, y0): the name tables around the console frame, whose pixel
        // (0, 0) lies at canvas (frameX, frameY), then the frame itself (its sprites) where it lies inside.
        private static void Stadium(ClassicPresentation presentation, PpuFrame frame, Span<byte> canvas, int canvasWidth, int x0, int y0, int w, int h,
            int frameX, int frameY)
        {
            StadiumArt.RenderWide(presentation.State, presentation.Stadium, presentation.StadiumScrollX, presentation.StadiumScrollY,
                canvas, canvasWidth, x0, y0, w, h, frameX, frameY);
            int top = y0 > frameY ? y0 : frameY, bottom = Min(y0 + h, frameY + PpuFrame.Height);
            int edge = frameX + (presentation.Stadium == null ? 8 : 0);       // the original hides the frame's left 8 pixels: the name table there
            int left = x0 > edge ? x0 : edge, right = Min(x0 + w, frameX + PpuFrame.Width);
            for (int y = top; y < bottom; y++)
                frame.Pixels.AsSpan((y - frameY) * PpuFrame.Width + left - frameX, right - left).CopyTo(canvas.Slice(y * canvasWidth + left, right - left));
        }

        // ---------------------------------------------------------------- Fill canvas (E19.f, E19.a NOTES §2)

        /// <summary>Canvas index of the decorative frame around the drawn column (not a NES colour; the client paints it, E19.h).</summary>
        public const byte FrameIndex = 0xFF;

        /// <summary>Lines of the HUD band under the field (the 16:9 panel's height).</summary>
        public const int HudBand = HudLines;

        /// <summary>The integer scale for a window: the largest k ≥ 1 with W/k ≥ 416 and H/k ≥ 234 (floor), or 0 when the window
        /// is smaller than 416 × 234 (the client then fits a 416 × 234 canvas fractionally).</summary>
        public static int FillScale(int windowWidth, int windowHeight)
        {
            if (windowWidth < WideWidth || windowHeight < WideHeight) return 0;
            int k = Min(windowWidth / WideWidth, windowHeight / WideHeight);
            return k;
        }

        /// <summary>The canvas for a window: ceil(W/k) × ceil(H/k), or 416 × 234 when <see cref="FillScale"/> is 0.</summary>
        public static (int Width, int Height) FillCanvas(int windowWidth, int windowHeight)
        {
            int k = FillScale(windowWidth, windowHeight);
            if (k == 0) return (WideWidth, WideHeight);
            return ((windowWidth + k - 1) / k, (windowHeight + k - 1) / k);
        }

        /// <summary>Where things go in a fill canvas of <paramref name="canvasWidth"/> × <paramref name="canvasHeight"/> (at least
        /// 416 × 234). Fill: the drawn field <c>dw × dh</c> = min(cw, 640) × min(ch − 50, 256) with the HUD band <c>dw × 50</c> under
        /// it, the column centred. Wide and Classic (a Fill client in such a match): their whole 416 × 234 or 256 × 240 frame,
        /// centred. The rest of the canvas is the frame.</summary>
        public static FillLayout Layout(int canvasWidth, int canvasHeight, ClassicViewRule rule)
        {
            if (canvasWidth < WideWidth || canvasHeight < WideHeight)
                throw new ArgumentOutOfRangeException(nameof(canvasWidth), "A fill canvas is at least 416 x 234.");
            int w, h, field;
            switch (rule)
            {
                case ClassicViewRule.Fill:
                    w = Min(canvasWidth, FillView.Width);
                    field = Min(canvasHeight - HudBand, FillView.Height);
                    h = field + HudBand;
                    break;
                case ClassicViewRule.Wide: w = WideWidth; h = WideHeight; field = ClassicPresentation.FieldLines; break;
                default: w = ClassicWidth; h = Min(ClassicHeight, canvasHeight); field = ClassicPresentation.FieldLines; break;
            }
            return new FillLayout(canvasWidth, canvasHeight, rule, (canvasWidth - w) / 2, (canvasHeight - h) / 2, w, h, field);
        }

        /// <summary>The drawn area's top-left field pixel for the camera: centred on the original window's centre
        /// (camX + 128, camY + 92) and clamped into the field data, as <see cref="FillView"/> is, so it lies inside R.</summary>
        public static (int Left, int Top) DrawnOrigin(int cameraX, int cameraY, int width, int height)
        {
            int left = cameraX + 128 - width / 2, top = cameraY + 92 - height / 2;
            left = left < 0 ? 0 : left > WideView.FieldWidth - width ? WideView.FieldWidth - width : left;
            top = top < 0 ? 0 : top > FillView.FieldHeight - height ? FillView.FieldHeight - height : top;
            return (left, top);
        }

        private static int Min(int a, int b) => a < b ? a : b;

        [ThreadStatic] private static byte[]? _scratch;

        private static byte[] Scratch(int size)
        {
            if (_scratch == null || _scratch.Length < size) _scratch = new byte[size];
            return _scratch;
        }

        /// <summary>Composes the frame just rendered into a fill canvas (<paramref name="canvasWidth"/> × <paramref name="canvasHeight"/>
        /// indices, see <see cref="Layout"/>); frame pixels get <see cref="FrameIndex"/>. Screens without a field view: the console
        /// frame pillarboxed (256 × 234) in the centre.</summary>
        public static void Compose(ClassicPresentation presentation, PpuFrame frame, Span<byte> canvas, int canvasWidth, int canvasHeight, Hud? hud)
        {
            if (presentation is null) throw new ArgumentNullException(nameof(presentation));
            if (frame is null) throw new ArgumentNullException(nameof(frame));
            if (canvas.Length < canvasWidth * canvasHeight) throw new ArgumentException("The canvas is too small.", nameof(canvas));
            ClassicViewRule rule = presentation.StepState.ViewRule;
            FillLayout l = Layout(canvasWidth, canvasHeight, rule);
            canvas.Slice(0, canvasWidth * canvasHeight).Fill(FrameIndex);
            bool field = FillField(presentation);
            if (rule != ClassicViewRule.Fill)
            {
                int w = Width(rule), h = Height(rule);
                byte[] own = Scratch(w * h);
                Compose(presentation, frame, own.AsSpan(0, w * h), hud);
                int skip = (h - l.Height) / 2;                                  // 4:3 in a 234-line canvas: the middle lines
                Blit(own, w, 0, skip, l.Width, l.Height, canvas, canvasWidth, l.X, l.Y);
                return;
            }
            if (!field && presentation.StadiumRendered)
            {
                // E22.c: the stadium fills the drawn column; the console frame's 240 lines centred in it.
                Stadium(presentation, frame, canvas, canvasWidth, l.X, l.Y, l.Width, l.Height, l.X + (l.Width - PpuFrame.Width) / 2,
                    l.Y + (l.Height - PpuFrame.Height) / 2);
                return;
            }
            if (!field)
            {
                int x = (canvasWidth - PpuFrame.Width) / 2, y = (canvasHeight - WideHeight) / 2;
                Blit(frame.Pixels, PpuFrame.Width, 0, PillarboxTop, PpuFrame.Width, WideHeight, canvas, canvasWidth, x, y);
                return;
            }
            int cameraX = presentation.FrameRam[0xEC] | presentation.FrameRam[0xED] << 8;
            int cameraY = presentation.FrameRam[0xEE] | presentation.FrameRam[0xEF] << 8;
            (int left, int top) = DrawnOrigin(cameraX, cameraY, l.Width, l.FieldHeight);
            Blit(presentation.ViewPixels, FillView.Width, left - presentation.FieldViewX, top - presentation.FieldViewY,
                l.Width, l.FieldHeight, canvas, canvasWidth, l.X, l.Y);
            int band = l.Y + l.FieldHeight;
            byte[] hudPixels = Scratch(l.Width * HudBand);
            Span<byte> panel = hudPixels.AsSpan(0, l.Width * HudBand);
            if (hud != null) hud.Render(presentation.FrameRam, presentation.StepState, panel, l.Width, 0,
                presentation.Stadium, presentation.GoalBandFrame);
            else
            {
                const byte backdrop = 0x0F;
                panel.Fill(backdrop);
                int side = (l.Width - PpuFrame.Width) / 2;
                for (int y = 0; y < HudBand; y++)
                    frame.Pixels.AsSpan((ClassicPresentation.FieldLines + y) * PpuFrame.Width, PpuFrame.Width).CopyTo(panel.Slice(y * l.Width + side, PpuFrame.Width));
            }
            if (hud == null) GoalBand(presentation, panel, l.Width, HudBand);
            Blit(hudPixels, l.Width, 0, 0, l.Width, HudBand, canvas, canvasWidth, l.X, band);
        }

        /// <summary>The rectangle of a fill canvas that <see cref="Compose(ClassicPresentation, PpuFrame, Span{byte}, int, int, Hud?)"/>
        /// draws for the frame just rendered; the rest is the frame. The client paints the frame by this rectangle, not by
        /// <see cref="FrameIndex"/>: index 0xFF is also a colour of the T358 players (<see cref="SpritePalettes"/>).</summary>
        public static (int X, int Y, int Width, int Height) FillContent(ClassicPresentation presentation, int canvasWidth, int canvasHeight)
        {
            if (presentation is null) throw new ArgumentNullException(nameof(presentation));
            ClassicViewRule rule = presentation.StepState.ViewRule;
            if (rule == ClassicViewRule.Fill && !FillField(presentation) && !presentation.StadiumRendered)
                return ((canvasWidth - PpuFrame.Width) / 2, (canvasHeight - WideHeight) / 2, PpuFrame.Width, WideHeight);
            FillLayout l = Layout(canvasWidth, canvasHeight, rule);
            return (l.X, l.Y, l.Width, l.Height);
        }

        /// <summary>E27.i: <see cref="ClassicPresentation.ViewArt"/> placed on the canvas of
        /// <see cref="Compose(ClassicPresentation, PpuFrame, Span{byte}, Hud?)"/> (<see cref="Width"/> × <see cref="Height"/>) for the frame
        /// just rendered, into <paramref name="into"/> (cleared first); nothing when the frame shows no field view.</summary>
        public static void Art(ClassicPresentation presentation, List<RgbPixel> into)
        {
            if (presentation is null) throw new ArgumentNullException(nameof(presentation));
            if (into is null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            if (presentation.ViewArt.Count == 0 || !ComposedField(presentation)) return;
            into.AddRange(presentation.ViewArt);                                  // the field view lies at the canvas' (0, 0)
        }

        /// <summary>E27.i: as above, on the fill canvas of
        /// <see cref="Compose(ClassicPresentation, PpuFrame, Span{byte}, int, int, Hud?)"/>, cut to the drawn field.</summary>
        public static void Art(ClassicPresentation presentation, int canvasWidth, int canvasHeight, List<RgbPixel> into)
        {
            if (presentation is null) throw new ArgumentNullException(nameof(presentation));
            if (into is null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            if (presentation.ViewArt.Count == 0) return;
            ClassicViewRule rule = presentation.StepState.ViewRule;
            FillLayout l = Layout(canvasWidth, canvasHeight, rule);
            if (rule != ClassicViewRule.Fill)
            {
                if (!ComposedField(presentation)) return;
                int skip = (Height(rule) - l.Height) / 2;
                foreach (RgbPixel p in presentation.ViewArt)
                    if (p.Y >= skip && p.Y < skip + l.Height && p.X < l.Width) into.Add(p.At(l.X + p.X, l.Y + p.Y - skip));
                return;
            }
            if (!FillField(presentation)) return;
            int cameraX = presentation.FrameRam[0xEC] | presentation.FrameRam[0xED] << 8;
            int cameraY = presentation.FrameRam[0xEE] | presentation.FrameRam[0xEF] << 8;
            (int left, int top) = DrawnOrigin(cameraX, cameraY, l.Width, l.FieldHeight);
            int sx = left - presentation.FieldViewX, sy = top - presentation.FieldViewY;
            foreach (RgbPixel p in presentation.ViewArt)
            {
                int x = p.X - sx, y = p.Y - sy;
                if (x >= 0 && x < l.Width && y >= 0 && y < l.FieldHeight) into.Add(p.At(l.X + x, l.Y + y));
            }
        }

        /// <summary>E27.i: paints <paramref name="art"/> (canvas places) into <paramref name="rgb"/>, a <paramref name="width"/> ×
        /// <paramref name="height"/> RGB picture whose pixel (0, 0) is canvas (<paramref name="originX"/>, <paramref name="originY"/>).</summary>
        public static void PaintArt(IReadOnlyList<RgbPixel> art, Span<byte> rgb, int width, int height, int originX, int originY)
        {
            if (art is null) throw new ArgumentNullException(nameof(art));
            for (int i = 0; i < art.Count; i++)
            {
                RgbPixel p = art[i];
                int x = p.X - originX, y = p.Y - originY;
                if (x < 0 || x >= width || y < 0 || y >= height) continue;
                int o = (y * width + x) * 3;
                if (o + 2 >= rgb.Length) continue;
                rgb[o] = p.R; rgb[o + 1] = p.G; rgb[o + 2] = p.B;
            }
        }

        // The condition of the 4:3 and 16:9 compose under which the field view lies at the canvas' (0, 0).
        private static bool ComposedField(ClassicPresentation presentation) =>
            presentation.FieldViewRendered && presentation.Sprites != null
            && presentation.ViewPixels.Length == presentation.FieldViewWidth * ClassicPresentation.FieldLines
            && presentation.FieldViewWidth == Width(presentation.StepState.ViewRule);

        private static bool FillField(ClassicPresentation presentation) =>
            presentation.StepState.ViewRule == ClassicViewRule.Fill && presentation.FieldViewRendered && presentation.Sprites != null
            && presentation.FieldViewWidth == FillView.Width
            && presentation.ViewPixels.Length == FillView.Width * FillView.Height;

        private static void Blit(byte[] source, int sourceWidth, int sx, int sy, int w, int h, Span<byte> target, int targetWidth, int tx, int ty)
        {
            for (int y = 0; y < h; y++)
                source.AsSpan((sy + y) * sourceWidth + sx, w).CopyTo(target.Slice((ty + y) * targetWidth + tx, w));
        }
    }

    /// <summary>A fill canvas layout (E19.f): the drawn column at (<see cref="X"/>, <see cref="Y"/>), <see cref="Width"/> ×
    /// <see cref="Height"/>, of which the top <see cref="FieldHeight"/> lines are the field (Fill: then the HUD band).</summary>
    public readonly struct FillLayout
    {
        public FillLayout(int canvasWidth, int canvasHeight, ClassicViewRule rule, int x, int y, int width, int height, int fieldHeight)
        {
            CanvasWidth = canvasWidth; CanvasHeight = canvasHeight; Rule = rule; X = x; Y = y; Width = width; Height = height; FieldHeight = fieldHeight;
        }

        public int CanvasWidth { get; }
        public int CanvasHeight { get; }
        public ClassicViewRule Rule { get; }
        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }
        public int FieldHeight { get; }

        /// <summary>Frame columns left and right, frame lines above and below (the canvas outside the column).</summary>
        public int FrameColumns => CanvasWidth - Width;
        public int FrameLines => CanvasHeight - Height;
    }
}
