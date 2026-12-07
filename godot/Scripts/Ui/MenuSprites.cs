using System;
using System.Collections.Generic;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.Ui;

/// <summary>
/// E18.f: draws the T358 hack's menu objects (<see cref="UiObject"/>, E18.d) over a UI canvas's RGB picture, as the hack's OAM builder
/// places them (research/notes/T358-SPRITES.md, "Menu objects"): every menu object is mirrored, so a piece of record offset (dx, dy) goes
/// to (X - dx - 8, Y + dy) with its attribute's bit 6 toggled (bit 6: mirror, bit 7: flip). The first piece and the first object are on
/// top, as the lower OAM entry on the NES. Colour 0 is transparent; slots 1-2 are the stage colours $31/$32 (black, white), 3-6 the kit
/// (<see cref="T358SpriteImage.KitColours"/>, E18.e), 7-11 the object's character (<see cref="T358SpriteImage.CharacterColours"/>),
/// 12-15 the stage colours $23-$26; an object's colour block (E18.e: flags, vehicles, the monk, the cheerleader) gives 7-15, with
/// <see cref="UiObject.BlockKit"/> 3-6 too, as the hack's loader 1A:$8000 does for the rows it overrides.
/// </summary>
public sealed class MenuSprites
{
    private const int Slots = 16;
    private readonly T358SpriteImage _image;
    private readonly List<T358Piece> _pieces = new();
    private readonly byte[] _row = new byte[Slots * 3];

    private MenuSprites(T358SpriteImage image) => _image = image;

    /// <summary>The layer of <paramref name="image"/>; null without one or with an image built before E18.d (no menu objects).</summary>
    public static MenuSprites? Create(T358SpriteImage? image) => image is { HasMenuObjects: true } ? new MenuSprites(image) : null;

    /// <summary>Draws <paramref name="objects"/> over <paramref name="rgb"/> (<paramref name="width"/> × <paramref name="height"/>, 3 bytes a
    /// pixel).</summary>
    public void Draw(byte[] rgb, int width, int height, IReadOnlyList<UiObject> objects)
    {
        for (int i = objects.Count - 1; i >= 0; i--) Draw(rgb, width, height, objects[i]);
    }

    private void Draw(byte[] rgb, int width, int height, UiObject o)
    {
        if (!_image.ObjectFrame(o.Type, o.Frame, _pieces)) return;
        Colours(o);
        for (int k = _pieces.Count - 1; k >= 0; k--)
        {
            T358Piece p = _pieces[k];
            int attribute = p.Attributes ^ 0x40;
            bool mirror = (attribute & 0x40) != 0, flip = (attribute & 0x80) != 0;
            int left = o.X - p.Dx - 8, top = o.Y + p.Dy;
            int tile = _image.ObjectTile(o.Type, o.Frame, p.Tile, o.Team, o.Character, o.Keeper);
            for (int row = 0; row < 8; row++)
            {
                int y = top + row;
                if (y < 0 || y >= height) continue;
                for (int column = 0; column < 8; column++)
                {
                    int x = left + column;
                    if (x < 0 || x >= width) continue;
                    int slot = _image.Pixel(tile, flip ? 7 - row : row, mirror ? 7 - column : column);
                    if (slot == 0) continue;
                    int at = (y * width + x) * 3;
                    rgb[at] = _row[3 * slot];
                    rgb[at + 1] = _row[3 * slot + 1];
                    rgb[at + 2] = _row[3 * slot + 2];
                }
            }
        }
    }

    private void Colours(UiObject o)
    {
        Array.Clear(_row);
        Span<byte> row = _row;
        Stage(0x31, row.Slice(3));
        Stage(0x32, row.Slice(6));
        _image.KitColours(o.Kit, row.Slice(9, 12));
        if (o.Team >= 0 && o.Team < T358SpriteImage.Teams && o.Character >= 0 && o.Character < T358SpriteImage.PlayersPerTeam)
            _image.CharacterColours(o.Team, o.Character, row.Slice(21, 15));
        for (int k = 0; k < 4; k++) Stage((byte)(0x23 + k), row.Slice(36 + 3 * k));
        if (o.Block == 0) return;
        Span<byte> block = stackalloc byte[39];
        if (!_image.ColourBlock(o.Block, block)) return;
        block.Slice(12).CopyTo(row.Slice(21));
        if (o.BlockKit) block.Slice(0, 12).CopyTo(row.Slice(9));
    }

    private void Stage(byte value, Span<byte> rgb)
    {
        if (!_image.StageColour(value, rgb)) rgb.Slice(0, 3).Clear();
    }
}
