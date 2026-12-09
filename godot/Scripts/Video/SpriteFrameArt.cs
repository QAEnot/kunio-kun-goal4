using System;
using System.Collections.Generic;
using Godot;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.Video;

/// <summary>
/// E19.j: the fill view's frame made of the characters' sprites (developer, 2026-12-09). One tile of
/// <see cref="Columns"/> × 2 figures: the players of the match's two teams in their match kits, alternating, in poses of standing, running and cheering, the second row offset by half a cell; dimmed towards the background so it stays behind the game. Built in memory from
/// the loaded pack's T358 image (<see cref="T358SpriteImage"/>): nothing derived from the ROM is saved.
/// </summary>
public static class SpriteFrameArt
{
    public const int CellWidth = 24, CellHeight = 32, Columns = 8;

    /// <summary>The share of a figure's own colour, in percent (the rest is <see cref="Background"/>).</summary>
    public const int Brightness = 55;

    /// <summary>The tile's background (the placeholder's dark blue-grey).</summary>
    public static readonly Color Background = Color.Color8(22, 28, 36);

    // T358 player frame ids picked from the sheet of all frames (stand, run, cheer with arms up, jump with arms up); not named by the hack.
    private static readonly int[] Poses = { 0x00, 0x01, 0xE1, 0x07, 0x39, 0x00, 0xE2, 0x0C };

    /// <summary>The tile of the match between <paramref name="teams"/> (side 0, side 1; 0-13) in kit slots <paramref name="kitRgb"/> (per
    /// side 12 bytes: shirt light, dark, shorts light, dark, as T358's palette slots 3-6). Null when the image lacks the players.</summary>
    public static Image? Build(T358SpriteImage image, IReadOnlyList<int> teams, IReadOnlyList<byte[]> kitRgb)
    {
        ArgumentNullException.ThrowIfNull(image);
        int width = CellWidth * Columns, height = CellHeight * 2;
        byte bgR = (byte)Background.R8, bgG = (byte)Background.G8, bgB = (byte)Background.B8;
        var rgb = new byte[width * height * 3];
        for (int i = 0; i < rgb.Length; i += 3) { rgb[i] = bgR; rgb[i + 1] = bgG; rgb[i + 2] = bgB; }
        var pieces = new List<T358Piece>();
        var row = new byte[16 * 3];
        Span<byte> background = stackalloc byte[] { bgR, bgG, bgB };
        bool any = false;
        for (int r = 0; r < 2; r++)
            for (int c = 0; c < Columns; c++)
            {
                int side = (c + r) & 1, character = (c / 2 + r * 3) % T358SpriteImage.PlayersPerTeam, frame = Poses[(c + r * 3) % Poses.Length];
                int team = teams[side];
                if (team < 0 || team >= T358SpriteImage.Teams || !image.ObjectFrame(T358SpriteImage.PlayerType, frame, pieces)) continue;
                Array.Clear(row);
                image.StageColour(0x31, row.AsSpan(3));
                image.StageColour(0x32, row.AsSpan(6));
                kitRgb[side].AsSpan(0, 12).CopyTo(row.AsSpan(9));
                image.CharacterColours(team, character, row.AsSpan(21, 15));
                for (int i = 3; i < row.Length; i++) row[i] = (byte)((row[i] * Brightness + background[i % 3] * (100 - Brightness)) / 100);
                bool facing = side == 0;                                        // side 0 faces right, side 1 left (as the team select)
                int x0 = c * CellWidth + CellWidth / 2 + r * CellWidth / 2, y0 = r * CellHeight + CellHeight - 4;
                for (int k = pieces.Count - 1; k >= 0; k--)                     // the first piece on top
                {
                    T358Piece p = pieces[k];
                    int attribute = facing ? p.Attributes : p.Attributes ^ 0x40;
                    bool mirror = (attribute & 0x40) != 0, flip = (attribute & 0x80) != 0;
                    int left = facing ? x0 + p.Dx : x0 - p.Dx - 8;
                    int tile = image.ObjectTile(T358SpriteImage.PlayerType, frame, p.Tile, team, character, false);
                    for (int y = 0; y < 8; y++)
                    {
                        int py = y0 + p.Dy + y;
                        if (py < 0 || py >= height) continue;
                        for (int x = 0; x < 8; x++)
                        {
                            int slot = image.Pixel(tile, flip ? 7 - y : y, mirror ? 7 - x : x);
                            if (slot == 0) continue;
                            int px = ((left + x) % width + width) % width;      // wraps, so the tile repeats without a seam
                            int at = (py * width + px) * 3;
                            rgb[at] = row[3 * slot]; rgb[at + 1] = row[3 * slot + 1]; rgb[at + 2] = row[3 * slot + 2];
                            any = true;
                        }
                    }
                }
            }
        return any ? Image.CreateFromData(width, height, false, Image.Format.Rgb8, rgb) : null;
    }
}
