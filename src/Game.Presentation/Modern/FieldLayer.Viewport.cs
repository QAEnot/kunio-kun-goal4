using System;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Modern
{
    public sealed partial class FieldLayer
    {
        private Viewport? _viewport;

        // Only the presentation's moving field view is cached. Render stays independent
        // for full-map tools and as a pixel and opacity reference.
        internal void RenderView(PpuState ppu, int x, int y, int width, int height, Span<byte> colours, Span<bool> opaque) =>
            (_viewport ??= new Viewport()).Draw(this, ppu, x, y, width, height, colours, opaque);

        private sealed class Viewport
        {
            private int _x, _y, _width, _height, _map, _paint;
            private StadiumSkin? _skin;
            private readonly byte[] _tiles = new byte[Columns * Rows], _attributes = new byte[Columns * Rows];
            private readonly byte[] _colours = new byte[16], _patterns = new byte[4 * PpuState.ChrBankSize];
            private byte[] _pixels = Array.Empty<byte>();
            private bool[] _opaque = Array.Empty<bool>();

            // Compare the actual inputs, including the currently mapped pattern bytes.
            // A palette fade, grayscale, new bank or a footprint can change the view
            // even when the map and scroll have not changed.
            private bool Update(FieldLayer field, PpuState ppu)
            {
                var skin = field.Skin;
                int paint = skin?.FieldVersion ?? 0;
                bool same = _map == field.Version && _skin == skin && _paint == paint &&
                    field._tiles.AsSpan().SequenceEqual(_tiles) && field._palettes.AsSpan().SequenceEqual(_attributes);
                if (!same)
                {
                    _map = field.Version;
                    _skin = skin;
                    _paint = paint;
                    field._tiles.CopyTo(_tiles, 0);
                    field._palettes.CopyTo(_attributes, 0);
                }
                for (int i = 0; i < _colours.Length; i++)
                {
                    byte value = ppu.PaletteColor(i);
                    if (value != _colours[i]) same = false;
                    _colours[i] = value;
                }
                int patternBase = (ppu.Control & 0x10) << 8;
                for (int offset = 0; offset < _patterns.Length; offset += PpuState.ChrBankSize)
                {
                    var bank = ppu.ChrBank(patternBase + offset);
                    var saved = _patterns.AsSpan(offset, PpuState.ChrBankSize);
                    if (bank.SequenceEqual(saved)) continue;
                    bank.CopyTo(saved);
                    same = false;
                }
                return same;
            }

            internal void Draw(FieldLayer field, PpuState ppu, int x, int y, int width, int height,
                Span<byte> colours, Span<bool> opaque)
            {
                int dx = x - _x, dy = y - _y;
                bool reuse = Update(field, ppu) && width == _width && height == _height &&
                    dx > -width && dx < width && dy > -height && dy < height;
                if (!reuse)
                {
                    if (_pixels.Length < width * height)
                    {
                        _pixels = new byte[width * height];
                        _opaque = new bool[width * height];
                    }
                    field.Render(ppu, x, y, width, height, _pixels, _opaque);
                }
                else if (dx != 0 || dy != 0)
                {
                    int left = dx < 0 ? -dx : 0, top = dy < 0 ? -dy : 0;
                    int columns = width - (dx > 0 ? dx : left), rows = height - (dy > 0 ? dy : top);
                    // In-place scroll. Copy upward from the top, downward from the
                    // bottom. Span.CopyTo handles overlap within each line.
                    for (int i = 0; i < rows; i++)
                    {
                        int row = top + (dy < 0 ? rows - 1 - i : i);
                        int to = row * width + left, from = to + dy * width + dx;
                        _pixels.AsSpan(from, columns).CopyTo(_pixels.AsSpan(to));
                        _opaque.AsSpan(from, columns).CopyTo(_opaque.AsSpan(to));
                    }
                    if (dy != 0)
                    {
                        int row = dy > 0 ? rows : 0;
                        field.Render(ppu, x, y + row, width, height - rows,
                            _pixels.AsSpan(row * width), _opaque.AsSpan(row * width));
                    }
                    if (dx != 0)
                    {
                        int column = dx > 0 ? columns : 0, offset = top * width + column;
                        field.RenderRegion(ppu, x + column, y + top, width - columns, rows, width,
                            _pixels.AsSpan(offset), _opaque.AsSpan(offset));
                    }
                }
                (_x, _y, _width, _height) = (x, y, width, height);
                _pixels.AsSpan(0, width * height).CopyTo(colours);
                _opaque.AsSpan(0, width * height).CopyTo(opaque);
            }
        }
    }
}
