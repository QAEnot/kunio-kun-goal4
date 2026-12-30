using Kunio.Game.Core;
using System;
using System.Collections.Generic;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>
    /// E25.k (developer 2026-12-15): with <see cref="HumanControl"/> the field shows each human's number (1-12) over its player, as the
    /// minimap does, instead of the ROM's slot markers (<see cref="SpriteLayer.HideSlotMarkers"/>). The digits are the minimap's 3 x 5
    /// (<see cref="Hud.TinyDigits"/>) at native size in matches or enlarged for legacy callers, in <see cref="Hud.Text"/> with a one-pixel
    /// <see cref="Hud.Backdrop"/> outline. The marker floats $20 above the player (07:CC97, Z + $20)
    /// and its 8 lines start 11 above its lifted Y (04:8296). Compact outfield labels clear that marker and player parts.
    /// </summary>
    public static class FieldNumbers
    {
        public const int Scale = 2, Lift = 0x20;

        /// <summary>Draws over <paramref name="view"/> (<paramref name="width"/> × <paramref name="height"/>, the field view); the
        /// offsets are <see cref="SpriteLayer.Render(Kunio.Game.Presentation.Ppu.PpuState, System.Collections.Generic.IReadOnlyList{SpritePart}, int, int, int, int, Span{byte}, ReadOnlySpan{bool}, bool, T358Players?, SpritePalettes?, SpriteSheets?)"/>'s.</summary>
        public static void Draw(ReadOnlySpan<byte> ram, HumanControl? humans, Span<byte> view, int width, int height, int offsetX, int offsetY,
            ReadOnlySpan<byte> padHumans = default, bool compact = false, IReadOnlyList<SpritePart>? parts = null, bool tall = false,
            MatchRules? rules = null)
        {
            int scale = compact ? 1 : Scale;
            Span<int> human = stackalloc int[12];
            HumanMarkers.Fill(ram, humans, padHumans, human, rules);
            var image = new ClassicMatchState(ram);
            int camera = image.SpriteCameraX, cameraY = image.SpriteCameraY;
            // Reserve keeper labels at their original positions before moving any outfield number.
            const int keepers = TeamLineup.Goalkeeper * 2;
            Span<(int Left, int Right, int Top, int Bottom)> labels = stackalloc (int, int, int, int)[12];
            int count = 0;
            for (int index = 0; index < 12; index++)
            {
                int o = compact ? (index + keepers) % 12 : index;
                var player = image.Object(o);
                if (human[o] == 0 || !player.Active) continue;  // hidden objects (07:EBBF) get none
                int x = player.X - camera + offsetX;
                int lifted = player.Y + image.SpriteOffsetY - cameraY - player.Z;
                int bottom = lifted - Lift - 11 + 8 + offsetY;                 // the marker's last line: part Y + 1 + 7
                string n = human[o].ToString(System.Globalization.CultureInfo.InvariantCulture);
                int w = n.Length * (Hud.TinyWidth + 1) * scale - scale;
                int left = x - w / 2, top = bottom - Hud.TinyHeight * scale + 1;
                if (compact)
                {
                    if (o < keepers)
                    {
                        if (top < 1 || top - 8 >= height || left > width || left + w < 0) continue;
                        // Raise by one marker height. Near the upper edge keep the full outline if it fits.
                        top = top > 8 ? top - 8 : 1;
                        int previous;
                        do
                        {
                            previous = top;
                            if (parts != null)
                                for (int i = 0; i < parts.Count; i++)
                                {
                                    SpritePart p = parts[i];
                                    if (p.Chr < 0 && p.Owner < 0) continue;  // no weather, shadows or ball
                                    // In local play a passing opponent must not push the label away from its owner.
                                    if (rules is { Netplay: false } && (p.Chr < 0 ? p.Owner : p.Row) != o) continue;
                                    int y = p.Y + 1 + offsetY, px = p.X + offsetX;
                                    top = Above(left, w, top, px, px + 7, y, y + (p.Chr < 0 && tall ? 15 : 7));
                                }
                            for (int i = 0; i < count; i++)
                            {
                                var occupied = labels[i];
                                top = Above(left, w, top, occupied.Left, occupied.Right, occupied.Top, occupied.Bottom);
                            }
                        } while (top > 0 && top != previous);
                        if (top < 1) continue; // no room above these players
                    }
                    labels[count++] = (left - 1, left + w, top - 1, top + Hud.TinyHeight);
                }
                Digits(view, width, height, left, top, n, scale);
            }
        }

        // Inclusive bounds. Keep a clear row between a number's one-pixel outline and the next sprite.
        private static int Above(int x, int width, int y, int left, int right, int top, int bottom) =>
            x - 1 <= right && x + width >= left && y - 1 <= bottom && y + Hud.TinyHeight + 1 >= top
                ? top - Hud.TinyHeight - 2 : y;

        private static void Digits(Span<byte> view, int width, int height, int x, int y, string digits, int scale)
        {
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < digits.Length; i++)
                {
                    byte[] g = Hud.TinyDigits[digits[i] - '0'];
                    int gx = x + i * (Hud.TinyWidth + 1) * scale;
                    for (int r = 0; r < Hud.TinyHeight * scale; r++)
                        for (int c = 0; c < Hud.TinyWidth * scale; c++)
                        {
                            if ((g[r / scale] >> (Hud.TinyWidth - 1 - c / scale) & 1) == 0) continue;
                            if (pass == 1) { Put(view, width, height, gx + c, y + r, Hud.Text); continue; }
                            for (int dy = -1; dy <= 1; dy++)
                                for (int dx = -1; dx <= 1; dx++) Put(view, width, height, gx + c + dx, y + r + dy, Hud.Backdrop);
                        }
                }
        }

        private static void Put(Span<byte> view, int width, int height, int x, int y, byte colour)
        {
            if ((uint)x < (uint)width && (uint)y < (uint)height) view[y * width + x] = colour;
        }
    }
}
