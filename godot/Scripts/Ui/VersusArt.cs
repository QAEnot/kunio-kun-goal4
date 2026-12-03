using System;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.Ui;

/// <summary>
/// E14.q: the versus screen (the original's 02/03, E14.m) with the T358 hack's team emblems and the team names of the language: each
/// team's emblem (<see cref="T358SpriteImage.Emblem"/>) over the original's box, the name centred under it in capitals, both dimmed
/// with the screen's fades (by the brightness of the box's corner). The original reuses other teams' emblems for five teams and shows
/// Japanese names; the hack draws its own. Drawn into the RGB frame (NES coordinates: pillarboxed in 16:9).
/// </summary>
public sealed class VersusArt
{
    private const int Size = T358SpriteImage.EmblemSize, Top = 48, NameTop = 120;
    private static readonly int[] BoxLeft = { 40, 160 };
    private readonly byte[][] _emblems;
    private readonly string[] _names;
    private readonly PixelFont _font;
    private readonly byte[] _text;
    private readonly int _textWidth;

    private VersusArt(byte[][] emblems, string[] names, PixelFont font)
    {
        _emblems = emblems;
        _names = names;
        _font = font;
        _textWidth = 128;
        _text = new byte[_textWidth * PixelFont.Size];
    }

    /// <summary>The art for <paramref name="config"/>'s two teams; null when the sprite image has no emblems (a pack before E14.q).</summary>
    public static VersusArt? Create(T358SpriteImage? image, MatchConfig config, Strings text, PixelFont font)
    {
        if (image == null) return null;
        var emblems = new byte[2][];
        var names = new string[2];
        for (int side = 0; side < 2; side++)
        {
            emblems[side] = new byte[Size * Size * 3];
            if (!image.Emblem(config.Team(side), emblems[side])) return null;
            names[side] = text[$"team.{config.Team(side)}"].ToUpperInvariant();
        }

        return new VersusArt(emblems, names, font);
    }

    /// <summary>Draws over <paramref name="rgb"/> (<paramref name="width"/> × <paramref name="height"/>, 3 bytes a pixel).</summary>
    public void Draw(byte[] rgb, int width, int height)
    {
        int ox = (width - 256) / 2, oy = -(240 - height) / 2;
        for (int side = 0; side < 2; side++)
        {
            int left = BoxLeft[side] + ox, top = Top + oy;
            int corner = (top * width + left) * 3;
            int light = Math.Min(255, (rgb[corner] + rgb[corner + 1] + rgb[corner + 2]) / 3 * 256 / 250);
            byte[] emblem = _emblems[side];
            for (int y = 0; y < Size; y++)
            {
                int fy = top + y;
                if (fy < 0 || fy >= height) continue;
                for (int x = 0; x < Size; x++)
                {
                    int at = (fy * width + left + x) * 3, from = (y * Size + x) * 3;
                    for (int k = 0; k < 3; k++) rgb[at + k] = (byte)(emblem[from + k] * light >> 8);
                }
            }

            // The original's name (one tile row, its dakuten above): cleared with the backdrop beside the box, then the language's.
            int backdrop = ((NameTop - 6 + oy) * width + left - 6) * 3;
            byte br = rgb[backdrop], bg = rgb[backdrop + 1], bb = rgb[backdrop + 2];
            for (int fy = NameTop - 4 + oy; fy < NameTop + 8 + oy; fy++)
                for (int fx = left - 8; fx < left + Size + 8; fx++)
                {
                    int at = (fy * width + fx) * 3;
                    rgb[at] = br; rgb[at + 1] = bg; rgb[at + 2] = bb;
                }

            string name = _names[side];
            Array.Clear(_text);
            _font.Draw(_text, _textWidth, 0, 0, name, 1);
            int nameWidth = Math.Min(_textWidth, PixelFont.Measure(name)), nx = left + Size / 2 - nameWidth / 2;
            byte white = (byte)(252 * light >> 8);
            for (int y = 0; y < PixelFont.Size; y++)
                for (int x = 0; x < nameWidth; x++)
                {
                    if (_text[y * _textWidth + x] == 0) continue;
                    int at = ((NameTop + oy + y) * width + nx + x) * 3;
                    rgb[at] = rgb[at + 1] = rgb[at + 2] = white;
                }
        }
    }
}
