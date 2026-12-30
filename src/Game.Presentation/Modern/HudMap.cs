using Kunio.Game.Core;
using System;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Modern
{
    public sealed partial class Hud
    {
        private readonly PitchMap _map = new PitchMap(MapHeight);
        private readonly PitchMap _compactMap = new PitchMap(CompactMapHeight);
        private FieldSurface? _surface;

        /// <summary>The wide minimap background before markers, for diagnostics.</summary>
        public ReadOnlySpan<byte> Map => _map.Pixels;
        public int MapUpdates { get; private set; }

        /// <summary>Keep the pitch independent of live tiles, wetness and storm palette flashes.</summary>
        public void Follow(FieldLayer field, PpuState ppu)
        {
            if (field is null) throw new ArgumentNullException(nameof(field));
            if (ppu is null) throw new ArgumentNullException(nameof(ppu));
            if (!field.Loaded || _surface == field.Surface) return;
            _surface = field.Surface;
            _map.Draw(field.Surface);
            _compactMap.Draw(field.Surface);
            MapUpdates++;
        }

        private sealed class PitchMap
        {
            // 06:B89C..B8AB, ball bounds in ClassicFieldMotion.FindBounds. The touchlines
            // are 300 px apart. The sides widen by one pixel per eight rows towards the camera.
            private const int Far = 48, Near = 348, FarLeft = 160, Centre = FieldLayer.Width / 2;
            private const int Spot = 193; // Ball Y at kickoff (ClassicKickoffSetup.Objects).
            private const int MidX = MapWidth / 2, Left = 5, Right = MapWidth - Left;
            private readonly int _midY, _halfHeight;
            public int Height { get; }
            public byte[] Pixels { get; }

            public PitchMap(int height)
            {
                Height = height;
                _midY = height / 2;
                // In a 234-line Fill window the last three rows of a Classic panel can be cropped.
                _halfHeight = _midY - (height == CompactMapHeight ? 4 : 3);
                Pixels = new byte[MapWidth * height];
                Pixels.AsSpan().Fill(Backdrop);
            }

            public (int X, int Y) Position(ReadOnlySpan<byte> ram, int o)
            {
                var slot = new ClassicImageReader(ram).Slot(o);
                int x = slot.X, y = slot.Y;
                int halfWidth = Centre - FarLeft + (Clamp(y - Far, 0, Near - Far) >> 3);
                int dx = (x - Centre) * (MidX - Left);
                int px = MidX + (dx + (dx < 0 ? -halfWidth : halfWidth) / 2) / halfWidth;
                int py = y < Spot ? _midY - ScaleY(Spot - y, Spot - Far) : _midY + ScaleY(y - Spot, Near - Spot);
                return (px, py);
            }

            private int ScaleY(int distance, int extent) => (distance * _halfHeight + extent / 2) / extent;

            public void Draw(FieldSurface surface)
            {
                // Dry field colours and grass band boundaries measured in E33.g. The NES
                // alternates solid and dithered rows. Use a single shade per band here.
                byte line = surface == FieldSurface.Ground ? (byte)0x37 : Frame;
                int top = _midY - _halfHeight, bottom = _midY + _halfHeight;
                for (int y = 0; y < Height; y++)
                {
                    int row = Spot + (y - _midY) * (y < _midY ? Spot - Far : Near - Spot) / _halfHeight;
                    byte ink = surface switch
                    {
                        FieldSurface.Grass => GrassShade(row) ? (byte)0x1B : Dim(0x2A),
                        FieldSurface.Sand => Dim(0x37),
                        _ => Dim(0x27)
                    };
                    Pixels.AsSpan(y * MapWidth, MapWidth).Fill(ink);
                }

                Box(Pixels, MapWidth, Left, top, Right - Left + 1, bottom - top + 1, line);
                for (int y = top; y <= bottom; y++) Pixels[y * MapWidth + MidX] = line;
                // Penalty and goal areas span 192 and 96 field rows respectively.
                int Scale(int distance) => ScaleY(distance, (Near - Far) / 2);
                Areas(0, 15, Scale(96));
                Areas(3, 7, Scale(48));

                void Areas(int outside, int inside, int half)
                {
                    int w = outside + inside + 1;
                    Box(Pixels, MapWidth, Left - outside, _midY - half, w, half * 2 + 1, line);
                    Box(Pixels, MapWidth, Right - inside, _midY - half, w, half * 2 + 1, line);
                }

                // Midpoint circle, one pixel wide even at this scale.
                int radius = Scale(32);
                for (int x = radius, y = 0, error = 1 - radius; x >= y; y++)
                {
                    Mirror(x, y);
                    Mirror(y, x);
                    if (error >= 0) error -= 2 * --x;
                    error += 2 * y + 3;
                }

                void Mirror(int dx, int dy)
                {
                    int a = (_midY - dy) * MapWidth + MidX, b = (_midY + dy) * MapWidth + MidX;
                    Pixels[a - dx] = Pixels[a + dx] = Pixels[b - dx] = Pixels[b + dx] = line;
                }
            }

            private static bool GrassShade(int row) => row >= 56 && row < 216
                ? ((row - 56) & 16) == 0
                : row >= 216 && row < 336 && (row - 216) % 48 < 24;
        }
    }
}
