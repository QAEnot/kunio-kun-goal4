using Kunio.Game.Core;
using System;

namespace Kunio.Game.Presentation.Modern
{
    // Order of the status messages at 07:E219. Entry 6 clears the status line.
    internal enum MatchBanner { KickOff, Goal, GameSet, Shootout, Penalty, FreeKick, None }

    public sealed partial class Hud
    {
        internal const int BannerHeight = 24;

        internal static MatchBanner BannerFor(ReadOnlySpan<byte> ram, int goalFrame = 0)
        {
            var image = new ClassicImageReader(ram);
            if (image.Screen != 0) return MatchBanner.None;
            if (goalFrame > 0 || StadiumArt.IsGoal(ram)) return MatchBanner.Goal;
            // 07:CF93 and 07:C89C request a message with bit 7 set. The NMI clears that
            // bit after writing it. A kickoff is also zero, so always gate by match phase.
            var kind = (MatchBanner)(image.HudMode & 0x7F);
            return image.Subscreen switch
            {
                1 when kind == MatchBanner.KickOff || kind == MatchBanner.Shootout || kind == MatchBanner.FreeKick || kind == MatchBanner.Penalty => kind,
                3 when kind >= MatchBanner.Goal && kind <= MatchBanner.FreeKick => kind,
                4 => MatchBanner.Goal, // 07:C91A cleared the status before the stadium replaces the field
                _ => MatchBanner.None
            };
        }

        private void DrawBanner(Span<byte> canvas, int width, int left, int top, MatchBanner kind, StadiumArt? stadium, int frame)
        {
            Span<byte> scratch = stackalloc byte[MapWidth * BannerHeight];
            ReadOnlySpan<byte> pixels = scratch;
            if (kind == MatchBanner.Goal && stadium != null)
            {
                // Skip the ten empty lead-in frames on the modern HUD. Keep the original
                // shine timing and the console reference renderer intact.
                stadium.RenderBand(frame < 11 ? 11 : frame, scratch, MapWidth, 5, BannerHeight);
            }
            else if (stadium != null && !stadium.Message(kind).IsEmpty)
                pixels = stadium.Message(kind);
            else
            {
                // Older packs and previews without stadium art still announce every event.
                string text = kind switch
                {
                    MatchBanner.KickOff => "KICK OFF",
                    MatchBanner.Goal => "GOAL!",
                    MatchBanner.GameSet => "GAME SET",
                    MatchBanner.Shootout => "PK!",
                    MatchBanner.Penalty => "PENALTY!",
                    _ => "FREE KICK"
                };
                int source = text.Length * 8, target = Clamp(source * 2, 0, MapWidth - 8);
                Span<byte> label = stackalloc byte[source * 8];
                label.Fill(Backdrop);
                Draw(label, source, 0, 0, text, 0x37);
                scratch.Fill(Backdrop);
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < target; x++)
                        scratch[(4 + y) * MapWidth + (MapWidth - target) / 2 + x] = label[y / 2 * source + x * source / target];
            }
            for (int y = 0; y < BannerHeight; y++)
                pixels.Slice(y * MapWidth, MapWidth).CopyTo(canvas.Slice((top + y) * width + left, MapWidth));
        }
    }
}
