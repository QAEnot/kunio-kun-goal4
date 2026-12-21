using System;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>
    /// E25.k (developer 2026-12-15): with <see cref="HumanControl"/> the field shows each human's number (1-12) over its player, as the
    /// minimap does, instead of the ROM's slot markers (<see cref="SpriteLayer.HideSlotMarkers"/>). The digits are the minimap's 3 x 5
    /// (<see cref="Hud.TinyDigits"/>) at native size online or enlarged locally, in <see cref="Hud.Text"/> with a one-pixel
    /// <see cref="Hud.Backdrop"/> outline, their bottom where the ROM's marker sprite ends: the marker floats $20 above the player
    /// (07:CC97, Z + $20) and its 8 lines start 11 above its lifted Y (04:8296).
    /// </summary>
    public static class FieldNumbers
    {
        public const int Scale = 2, Lift = 0x20;

        /// <summary>Draws over <paramref name="view"/> (<paramref name="width"/> × <paramref name="height"/>, the field view); the
        /// offsets are <see cref="SpriteLayer.Render(Kunio.Game.Presentation.Ppu.PpuState, System.Collections.Generic.IReadOnlyList{SpritePart}, int, int, int, int, Span{byte}, ReadOnlySpan{bool}, bool, T358Players?, SpritePalettes?, SpriteSheets?)"/>'s.</summary>
        public static void Draw(ReadOnlySpan<byte> ram, HumanControl? humans, Span<byte> view, int width, int height, int offsetX, int offsetY,
            ReadOnlySpan<byte> padHumans = default, bool compact = false)
        {
            int scale = compact ? 1 : Scale;
            Span<int> human = stackalloc int[12];
            HumanMarkers.Fill(ram, humans, padHumans, human);
            int camera = ram[0xF0] | ram[0xF1] << 8, cameraY = ram[0xF2] | ram[0xF3] << 8;
            for (int o = 0; o < 12; o++)
            {
                if (human[o] == 0 || (ram[0x74 + o] & 0x7F) == 0x7F) continue;  // hidden objects (07:EBBF) get none
                int x = (ram[0x314 + o] | ram[0x327 + o] << 8) - camera + offsetX;
                int lifted = (ram[0x34D + o] | ram[0x360 + o] << 8) + ram[0xF5] - cameraY - (ram[0x386 + o] | ram[0x399 + o] << 8);
                int bottom = lifted - Lift - 11 + 8 + offsetY;                 // the marker's last line: part Y + 1 + 7
                string n = human[o].ToString(System.Globalization.CultureInfo.InvariantCulture);
                int w = n.Length * (Hud.TinyWidth + 1) * scale - scale;
                Digits(view, width, height, x - w / 2, bottom - Hud.TinyHeight * scale + 1, n, scale);
            }
        }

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
