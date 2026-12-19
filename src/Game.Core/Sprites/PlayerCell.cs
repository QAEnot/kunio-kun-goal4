using System;
using System.Collections.Generic;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Core.Sprites
{
    /// <summary>One unmirrored pose used by the editor and by the match renderer for layered artwork.</summary>
    public class PlayerCell
    {
        public const int BodyIndex = 128;
        public int Frame { get; }
        public byte[] Index { get; } = new byte[PixelLayers.FrameSize];
        public int[] Head { get; } = new int[PixelLayers.FrameSize];
        public byte[] Body { get; } = new byte[PixelLayers.FrameSize];

        public PlayerCell(T358SpriteImage image, TeamArt art, int bodyTeam, int character, int frame, bool keeper,
            bool bodies = true, bool custom = true)
        {
            Frame = frame;
            Array.Fill(Head, -1);
            var pieces = new List<T358Piece>();
            if (!image.PlayerFrame(frame, pieces)) return;
            var drawing = bodies && custom ? art.Drawing(character, frame, keeper) : null;
            int offset = 16 * character;
            byte BodyColour(int s) => (byte)((s >= 7 && s <= 11 ? offset : BodyIndex) + s);

            // Visit the topmost piece first. Preserve the head tile address even under a transparent pixel.
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var p = pieces[i];
                bool head = p.Tile < 0x80;
                if (!head && !bodies) continue;
                int chr = head ? image.HeadOffset(frame, p.Tile) : image.PlayerTile(bodyTeam, character, frame, p.Tile, keeper);
                for (int row = 0; row < 8; row++)
                    for (int column = 0; column < 8; column++)
                    {
                        int x = SkillPhase.AnchorX + p.Dx + column, y = SkillPhase.AnchorY + p.Dy + row;
                        if (x < 1 || y < 1 || x >= SkillPhase.Width || y >= SkillPhase.Height) continue;
                        int k = y * SkillPhase.Width + x;
                        int tr = (p.Attributes & 0x80) != 0 ? 7 - row : row, tc = (p.Attributes & 0x40) != 0 ? 7 - column : column;
                        int slot = head ? art.HeadPixel(character, chr, tr, tc) : image.Pixel(chr, tr, tc);
                        if (!head && Body[k] == 0) Body[k] = (byte)slot;
                        if (Index[k] != 0) continue;
                        int address = chr << 6 | tr << 3 | tc;
                        if (head && Head[k] < 0) Head[k] = address;
                        if (slot == 0) continue;
                        Head[k] = head ? address : -1;
                        Index[k] = head ? (byte)(offset + slot) : BodyColour(slot);
                    }
            }
            if (drawing == null) return;
            if (drawing.Base != null)
            {
                // Keep the original depth where a hand or foot crosses the face. Erasing reveals the head beneath.
                var head = new PlayerCell(image, art, bodyTeam, character, frame, keeper, bodies: false);
                drawing.Base.CopyTo(Body, 0);
                for (int k = 0; k < Index.Length; k++)
                {
                    bool inFront = Index[k] != 0 && Head[k] < 0;
                    if (Body[k] != 0 && (inFront || head.Index[k] == 0))
                    {
                        Index[k] = BodyColour(Body[k]);
                        Head[k] = -1;
                    }
                    else
                    {
                        Index[k] = head.Index[k];
                        Head[k] = head.Head[k];
                    }
                }
            }
            foreach (var layer in drawing.Layers)
                if (layer.Visible)
                    for (int k = 0; k < Index.Length; k++)
                        if (layer.Pixels[k] != 0) Index[k] = (byte)(offset + layer.Pixels[k]);
        }
    }
}
