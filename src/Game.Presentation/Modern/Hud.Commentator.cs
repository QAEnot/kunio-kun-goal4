using System;
using System.Collections.Generic;
using Kunio.Game.Core;
using Kunio.Game.Core.Sprites;

namespace Kunio.Game.Presentation.Modern
{
    public sealed partial class Hud
    {
        private readonly Commentary _commentary = new Commentary();
        private readonly Dictionary<Commentary.Expression, byte[]> _portraits = new Dictionary<Commentary.Expression, byte[]>();
        private readonly Func<string, string>? _translate;
        private const int PortraitWidth = 20, PortraitHeight = 22;
        private const byte Accent = 0x28, Studio = 0x1C;

        // E33.c: local T358 CHR 1:$51, four 4-tile columns in a 16-tile stride.
        // Match the supplied sheet's top row, cropped above the skirt. Slot 0 shows the studio.
        private void LoadPortraits(T358SpriteImage image)
        {
            void Pose(Commentary.Expression expression, int column)
            {
                var pixels = new byte[PortraitWidth * PortraitHeight];
                ReadOnlySpan<byte> colours = stackalloc byte[]
                {
                    Studio, Backdrop, Text, 0x15, 0x05, 0x12, 0x21, 0x37,
                    0x27, 0x17, 0x00, 0x10, 0x3C, Accent, 0x17, Backdrop
                };
                for (int y = 0; y < PortraitHeight; y++)
                    for (int x = 0; x < PortraitWidth; x++)
                    {
                        int sx = column * 32 + 3 + x, sy = 6 + y;
                        int tile = image.CommentatorSheet + ((sy >> 3) * 16 + (sx >> 3)) * 32;
                        pixels[y * PortraitWidth + x] = colours[image.Pixel(tile, sy & 7, sx & 7)];
                    }
                _portraits.Add(expression, pixels);
            }
            Pose(Commentary.Expression.Watching, 0);
            Pose(Commentary.Expression.Speaking, 2);
            Pose(Commentary.Expression.Delighted, 1);
            Pose(Commentary.Expression.Surprised, 3);
        }

        /// <summary>Call once after a displayed, unpaused match step. Rendering multiple NMIs does not advance the face.</summary>
        public void Advance(ReadOnlySpan<byte> ram, IReadOnlyList<MatchFact> facts) =>
            _commentary.Advance(ram[0x559], Loss(ram), facts);

        private void Broadcast(Span<byte> canvas, int width, int left, int top, int size, bool compact)
        {
            int scale = compact ? 1 : 2;
            int right = left + size - 1;
            int centre = left + size / 2;
            bool portrait = _portraits.TryGetValue(_commentary.Face, out byte[]? pixels);
            if (portrait)
            {
                int px = compact ? centre - PortraitWidth / 2 : right - 4 - PortraitWidth * scale;
                int py = top + Height - 3 - PortraitHeight * scale;
                for (int y = 0; y < PortraitHeight * scale; y++)
                {
                    var row = canvas.Slice((py + y) * width + px - 3, PortraitWidth * scale + 6);
                    row.Fill(Studio);
                    for (int x = 0; x < PortraitWidth * scale; x++)
                        row[x + 3] = pixels![(y / scale) * PortraitWidth + x / scale];
                }
                if (!compact) centre = (left + px - 3) / 2;
            }

            // A live light and level bars frame the caption. Older packs keep the calls without a portrait.
            string live = _translate?.Invoke("hud.live") ?? "LIVE";
            if (live.Length > 9) live = live.Substring(0, 9);
            if (!compact)
            {
                int x = centre - live.Length * 4;
                int y = top + (_commentary.Speaking ? 6 : 17);
                Dot(canvas, width, x - 7, y + 2, 2, 2, 4, 0x16);
                Draw(canvas, width, x + 2, y, live, Accent);
            }
            if (_commentary.Speaking || compact)
            {
                string call = _translate?.Invoke(_commentary.Caption) ?? live;
                int cells = compact ? 7 : 11;
                int y = top + (compact ? (portrait ? 12 : 24) : 26);
                if (call.Length <= cells) Draw(canvas, width, centre - 4 * call.Length, y - 4, call, Text);
                else
                {
                    int split = call.LastIndexOf(' ', cells);
                    if (split < 1) split = cells;
                    string second = call.Substring(split).TrimStart();
                    if (second.Length > cells) second = second.Substring(0, cells);
                    Draw(canvas, width, centre - 4 * split, y - 9, call.Substring(0, split), Text);
                    Draw(canvas, width, centre - 4 * second.Length, y + 1, second, Text);
                }
            }
            // In 4:3 the bars flank the smaller portrait.
            int count = compact ? 4 : 9;
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < count; i++)
                {
                    int x = centre + side * ((compact ? 17 : 2) + i * (compact ? 3 : 4));
                    int y = top + (compact && portrait ? 36 : !_commentary.Speaking && !compact ? 31 : 41);
                    int h = _commentary.Speaking ? (i * 3 + _commentary.Beat) % 5 : i % 2;
                    for (int dy = -h; dy <= h; dy++) canvas.Slice((y + dy) * width + x - 1, 2).Fill(MeterOn);
                }
        }
    }
}
