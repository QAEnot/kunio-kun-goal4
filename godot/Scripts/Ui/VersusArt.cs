using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.Ui;

/// <summary>
/// E18.o: the T358 hack's presentation screen (02/83) drawn over the original's versus screen (02/03, E14.m), whose timing, music and
/// fades stay: the picture is the hack's, dimmed by the brightness of the original's emblem box corner. NES coordinates (240 lines), the
/// hack's capture `menus-40-0283-t300` and an emulator probe of every frame (E18.o NOTES):
/// <list type="bullet">
/// <item>the menu navy; the header in two lines from column 9 (rows 2-3), by the left team's continent;</item>
/// <item>the emblems (<see cref="T358SpriteImage.Emblem"/>) at (32, 48) and (160, 48), a black shadow 8 px right and down;</item>
/// <item>the VS logo at (104, 72); the names (no variant digit) on row 15, centred over emblem and shadow;</item>
/// <item>the flags: type 6, frame (team &amp; 3) + 4 × side, at (64, 151) / (192, 151), colour block team + 1;</item>
/// <item>the vehicle of the left team (<see cref="T358SpriteImage.Vehicle"/>) at y 200, x = 254 − speed × t / 8 (a byte: it wraps; E25.f, E25.ac:
/// over the window's width, entering whole from its right edge), its three frames 8 frames each.</item>
/// </list>
/// </summary>
public sealed class VersusArt
{
    private const int Width = 256, Height = 240, Size = T358SpriteImage.EmblemSize, Top = 48, NameTop = 120, VehicleY = 200;
    private const int HeaderColumn = 9, HeaderTop = 16, LogoLeft = 104, LogoTop = 72, FlagY = 151;
    private static readonly int[] BoxLeft = { 32, 160 }, FlagX = { 64, 192 };
    private static readonly byte[] Navy = UiColors.BackgroundRgb, White = { 252, 252, 252 };

    /// <summary>The header by the left team (T358 ids): its continent, as the hack shows it for each of the 14 left teams (emulator probe).
    /// 0 Asia (Japan 1/2, Mongolia, Thailand, Korea), 1 Europe (Italy, Germany, England), 2 America (Argentina, Brazil, Mexico), 3 Africa
    /// (Cameroon, Guinea, Senegal).</summary>
    private static readonly int[] Continent = { 0, 0, 1, 1, 2, 2, 3, 2, 0, 0, 1, 3, 3, 0 };
    private static readonly string[] ContinentKeys = { "asia", "europe", "america", "africa" };

    // The vehicle's speed in 1/8 px a frame and the frame offset of its sub-pixel count, by its first frame (ship, jeep, plane). E25.ae
    // (developer 2026-12-17): the ship's speed × 6/5, ours, so that its front reaches the left edge (about frame 853 of 922, before the
    // fade-out from about 896) on every width; the jeep and the plane keep the original's.
    private static readonly Dictionary<int, (int Speed, int Offset, int Num, int Den)> Motion = new()
    {
        [0x0C] = (2, 0, 6, 5), [0x0F] = (3, 1, 1, 1), [0x12] = (4, 0, 1, 1),
    };

    private readonly MenuSprites _sprites;
    private readonly PixelFont _font;
    private readonly byte[][] _emblems;
    private readonly string[] _names;
    private readonly string[] _header;
    private readonly int[] _teams;
    private readonly byte[] _logo;
    private readonly int _vehicle, _vehicleBlock;
    private readonly (int Left, int Right, int Top) _extent;                 // E25.ac: the vehicle's pieces from its anchor, over its frames
    private readonly byte[] _screen = new byte[Width * Height * 3];
    private readonly byte[] _text = new byte[Width * PixelFont.Size];
    private readonly List<UiObject> _objects = new();

    private VersusArt(MenuSprites sprites, PixelFont font, byte[][] emblems, string[] names, string[] header, int[] teams, byte[] logo,
        (int Frame, int Block) vehicle, (int Left, int Right, int Top) extent)
    {
        _sprites = sprites;
        _font = font;
        _emblems = emblems;
        _names = names;
        _header = header;
        _teams = teams;
        _logo = logo;
        (_vehicle, _vehicleBlock) = vehicle;
        _extent = extent;
        _bandTop = VehicleY + 1 + extent.Top;
    }

    /// <summary>The art for <paramref name="config"/>'s two teams; null when the sprite image lacks the hack's emblems, flags, vehicles or
    /// logo (a pack before E18.e): the original's screen is shown as it is.</summary>
    public static VersusArt? Create(T358SpriteImage? image, MatchConfig config, Strings text, PixelFont font)
    {
        if (image is not { HasPresentationObjects: true } || MenuSprites.Create(image) is not { } sprites) return null;
        var emblems = new byte[2][];
        var names = new string[2];
        var teams = new int[2];
        for (int side = 0; side < 2; side++)
        {
            teams[side] = Kunio.Client.Boot.TeamChoice.ImageTeam(config, side);                          // E7.u: a mod team's own emblem
            if (teams[side] < 0 || teams[side] >= image.TeamCount) return null;
            emblems[side] = new byte[Size * Size * 3];
            if (!image.Emblem(teams[side], emblems[side])) return null;
            names[side] = Kunio.Client.Boot.TeamChoice.Entry(config, side) is { } mod ? mod.Name(text).ToUpperInvariant()   // E7.o
                : Regex.Replace(text[$"team.{image.Classic(teams[side])}"], @"\s+\d+$", "").ToUpperInvariant();     // "Япония 1": no variant digit
        }

        var logo = new byte[T358SpriteImage.VersusWidth * T358SpriteImage.VersusHeight];
        if (!image.VersusLogo(logo)) return null;
        string key = ContinentKeys[Continent[image.Classic(teams[0])]];
        string[] header = { text[$"versus.{key}.1"], text[$"versus.{key}.2"] };
        (int Frame, int Block) vehicle = image.Vehicle(teams[0]);
        if (Extent(image, vehicle.Frame) is not { } extent) return null;
        return new VersusArt(sprites, font, emblems, names, header, Array.ConvertAll(teams, image.Classic), logo, vehicle, extent);
    }

    // E25.ac: the box of the vehicle's three frames around its anchor, as MenuSprites places a mirrored object's pieces (x − Dx − 8, y + Dy).
    private static (int Left, int Right, int Top)? Extent(T358SpriteImage image, int first)
    {
        var pieces = new List<T358Piece>();
        int left = int.MaxValue, right = int.MinValue, top = int.MaxValue;
        for (int f = 0; f < T358SpriteImage.VehicleFrames; f++)
        {
            if (!image.ObjectFrame(T358SpriteImage.PresentationType, first + f, pieces)) return null;
            foreach (T358Piece p in pieces)
            {
                left = Math.Min(left, -p.Dx - 8);
                right = Math.Max(right, -p.Dx);
                top = Math.Min(top, p.Dy);
            }
        }
        return left == int.MaxValue ? null : (left, right, top);
    }

    /// <summary>Draws the screen of frame <paramref name="frame"/> (0: the first of the versus screen) over <paramref name="rgb"/>
    /// (<paramref name="width"/> × <paramref name="height"/>, 3 bytes a pixel, the original's picture: the 256 middle columns, the lines
    /// centred). <paramref name="vehicle"/> false: the vehicle is left for <see cref="DrawVehicle"/> (E25.af: after the bars are filled).</summary>
    public void Draw(byte[] rgb, int width, int height, long frame, bool vehicle = true)
    {
        int ox = (width - Width) / 2, oy = -(Height - height) / 2;
        int corner = ((Top + oy) * width + 40 + ox) * 3;                         // the original's emblem box corner (40, 48), as E14.q
        int light = Math.Min(256, (rgb[corner] + rgb[corner + 1] + rgb[corner + 2]) / 3 * 256 / 250);
        Render(frame);
        for (int y = 0; y < height; y++)
        {
            int sy = y - oy;
            if (sy < 0 || sy >= Height) continue;
            for (int x = 0; x < Width; x++)
            {
                int from = (sy * Width + x) * 3, at = (y * width + ox + x) * 3;
                for (int k = 0; k < 3; k++) rgb[at + k] = (byte)(_screen[from + k] * light >> 8);
            }
        }
        _lastFrame = frame;
        _lastLight = light;
        if (vehicle) DrawVehicle(rgb, width, height);
    }

    private long _lastFrame;
    private int _lastLight = 256;

    /// <summary>E25.af: draws the vehicle of the last <see cref="Draw"/>'s frame over the whole window, at that frame's light: called after
    /// the bars beside the 256-px picture are filled (<c>Backdrop.FillPillarbox</c>), which would paint over it.</summary>
    public void DrawVehicle(byte[] rgb, int width, int height) => Vehicle(rgb, width, height, -(Height - height) / 2, _lastFrame, _lastLight);

    // E25.f (developer 2026-12-15), E25.ac (2026-12-17): the vehicle crosses the whole window: at t = 1 its front (left) edge is at the
    // window's right edge (the original's anchor 254 left 56-72 px of it inside the 256-px screen), it moves left at the original's
    // speed (E25.ad: scaled by the width) and comes in again once it is past the left edge; drawn whole over the band of rows from its top piece, at the art's light.
    private readonly int _bandTop;
    private int BandRows => Height - _bandTop;
    private static readonly byte[] Key = { 1, 2, 3 };
    private byte[] _band = Array.Empty<byte>();

    private void Vehicle(byte[] rgb, int width, int height, int oy, long frame, int light)
    {
        int size = width * BandRows * 3;
        if (_band.Length != size) _band = new byte[size];
        for (int i = 0; i < size; i += 3) { _band[i] = Key[0]; _band[i + 1] = Key[1]; _band[i + 2] = Key[2]; }
        long t = Math.Max(1, frame);
        (int speed, int offset, int num, int den) = Motion.TryGetValue(_vehicle, out var m) ? m : (2, 0, 1, 1);
        long first = width - _extent.Left, last = -_extent.Right, span = first - last + 1;     // anchors from entering to gone
        // E25.ad (developer 2026-12-17): the original's speed on 256 px (4:3), scaled by the window's width on a wider one (16:9: 416),
        // so the vehicle gets as far across it as on 4:3 before the screen ends.
        long moved = (t + offset) * speed * num * Math.Max(width, Width) / (8L * den * Width);
        int vx = (int)(last + ((first - moved - last) % span + span) % span);
        int vehicleFrame = _vehicle + (int)((t - 1) / 8 % T358SpriteImage.VehicleFrames);
        _objects.Clear();
        _objects.Add(new UiObject(T358SpriteImage.PresentationType, vehicleFrame, vx, VehicleY + 1 - _bandTop, Block: _vehicleBlock, BlockKit: true));
        _sprites.WrapX = false;
        _sprites.Draw(_band, width, BandRows, _objects);
        for (int r = 0; r < BandRows; r++)
        {
            int y = _bandTop + r + oy;
            if (y < 0 || y >= height) continue;
            for (int x = 0; x < width; x++)
            {
                int from = (r * width + x) * 3;
                if (_band[from] == Key[0] && _band[from + 1] == Key[1] && _band[from + 2] == Key[2]) continue;
                int at = (y * width + x) * 3;
                for (int k = 0; k < 3; k++) rgb[at + k] = (byte)(_band[from + k] * light >> 8);
            }
        }
    }

    private void Render(long frame)
    {
        for (int i = 0; i < _screen.Length; i += 3) { _screen[i] = Navy[0]; _screen[i + 1] = Navy[1]; _screen[i + 2] = Navy[2]; }

        // The header: text from column 9; the strings carry the hack's spacing.
        for (int line = 0; line < 2; line++) Text(8 * HeaderColumn, HeaderTop + 8 * line, _header[line]);

        for (int side = 0; side < 2; side++)
        {
            int left = BoxLeft[side];
            Fill(left + 8, Top + 8, Size, Size, 0, 0, 0);
            byte[] emblem = _emblems[side];
            for (int y = 0; y < Size; y++) Array.Copy(emblem, y * Size * 3, _screen, ((Top + y) * Width + left) * 3, Size * 3);
            int nameWidth = PixelFont.Measure(_names[side]);
            Text((left + (Size + 8) / 2 - nameWidth / 2) & ~7, NameTop, _names[side]);
        }

        for (int y = 0; y < T358SpriteImage.VersusHeight; y++)
            for (int x = 0; x < T358SpriteImage.VersusWidth; x++)
            {
                byte slot = _logo[y * T358SpriteImage.VersusWidth + x];
                if (slot >= 2) continue;
                byte v = slot == 0 ? (byte)0 : White[0];
                Fill(LogoLeft + x, LogoTop + y, 1, 1, v, v, v);
            }

        // The objects: the OAM y is the line above the sprite, hence + 1. First in the list is on top.
        _objects.Clear();
        for (int side = 0; side < 2; side++)
            _objects.Add(new UiObject(T358SpriteImage.PresentationType, (_teams[side] & 3) + 4 * side, FlagX[side], FlagY + 1, _teams[side],
                Block: _teams[side] + 1, BlockKit: true));
        _sprites.WrapX = true;
        _sprites.Draw(_screen, Width, Height, _objects);
    }

    private void Fill(int x, int y, int w, int h, byte r, byte g, byte b)
    {
        for (int row = Math.Max(0, y); row < Math.Min(Height, y + h); row++)
            for (int col = Math.Max(0, x); col < Math.Min(Width, x + w); col++)
            {
                int at = (row * Width + col) * 3;
                _screen[at] = r; _screen[at + 1] = g; _screen[at + 2] = b;
            }
    }

    private void Text(int x, int y, string text)
    {
        Array.Clear(_text);
        _font.Draw(_text, Width, 0, 0, text, 1);
        int w = Math.Min(Width - x, PixelFont.Measure(text));
        for (int row = 0; row < PixelFont.Size; row++)
            for (int col = 0; col < w; col++)
                if (_text[row * Width + col] != 0) Fill(x + col, y + row, 1, 1, White[0], White[1], White[2]);
    }
}
