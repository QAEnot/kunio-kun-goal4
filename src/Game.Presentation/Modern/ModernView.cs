using System;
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
    /// field lines from <see cref="ClassicPresentation.ViewPixels"/> (no flicker, no sprite limits), the rest from the
    /// console frame.</item>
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

        /// <summary>As above; in 16:9 with a <paramref name="hud"/> the panel under the field is the new HUD (E14.f) instead of the
        /// original's status bar. Its map follows the field through <see cref="Attach"/>.</summary>
        public static void Compose(ClassicPresentation presentation, PpuFrame frame, Span<byte> canvas, Hud? hud)
        {
            if (presentation is null) throw new ArgumentNullException(nameof(presentation));
            if (frame is null) throw new ArgumentNullException(nameof(frame));
            ClassicViewRule rule = presentation.StepState.ViewRule;
            int width = Width(rule), height = Height(rule);
            if (canvas.Length < width * height) throw new ArgumentException("The canvas is too small.", nameof(canvas));
            bool field = presentation.FieldViewRendered && presentation.Sprites != null
                && presentation.ViewPixels.Length == presentation.FieldViewWidth * ClassicPresentation.FieldLines
                && presentation.FieldViewWidth == width;
            const byte backdrop = 0x0F;                                         // black around the HUD and the 4:3 frames
            if (rule != ClassicViewRule.Wide)
            {
                frame.Pixels.AsSpan(0, width * height).CopyTo(canvas);
                if (field) presentation.ViewPixels.AsSpan().CopyTo(canvas);
                return;
            }

            int side = (width - PpuFrame.Width) / 2;
            if (!field)
            {
                canvas.Slice(0, width * height).Fill(backdrop);
                for (int y = 0; y < height; y++)
                    frame.Pixels.AsSpan((y + PillarboxTop) * PpuFrame.Width, PpuFrame.Width).CopyTo(canvas.Slice(y * width + side, PpuFrame.Width));
                return;
            }

            presentation.ViewPixels.AsSpan().CopyTo(canvas);
            if (hud != null)
            {
                hud.Render(presentation.FrameRam, presentation.StepState, canvas, width, ClassicPresentation.FieldLines);
                return;
            }
            for (int y = ClassicPresentation.FieldLines; y < height; y++)
            {
                Span<byte> line = canvas.Slice(y * width, width);
                line.Fill(backdrop);
                frame.Pixels.AsSpan(y * PpuFrame.Width, PpuFrame.Width).CopyTo(line.Slice(side, PpuFrame.Width));
            }
        }
    }
}
