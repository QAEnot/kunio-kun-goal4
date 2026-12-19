using System;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>Original palette-indexed overlays. The editor and match use the same facing-left cells.
    /// Animation is a function of the phase cursor, including after a rollback.</summary>
    public static class SkillEffects
    {
        private const int Frames = 4;
        private static readonly byte[][] Cells = Build();

        public static ReadOnlyMemory<byte> Frame(SkillEffect effect, int step) =>
            effect == SkillEffect.None ? ReadOnlyMemory<byte>.Empty : Cells[((int)effect - 1) * Frames + (step & 3)];

        private static byte[][] Build()
        {
            var cells = new byte[3 * Frames][];
            for (int i = 0; i < cells.Length; i++)
            {
                var cell = cells[i] = new byte[SkillPhase.Width * SkillPhase.Height];
                int tick = i % Frames;
                void Dot(int x, int y, byte colour)
                {
                    x += SkillPhase.AnchorX;
                    y += SkillPhase.AnchorY;
                    if ((uint)x < SkillPhase.Width && (uint)y < SkillPhase.Height)
                        cell[y * SkillPhase.Width + x] = colour;
                }
                switch ((SkillEffect)(i / Frames + 1))
                {
                    case SkillEffect.Speed:
                        for (int row = 0; row < 5; row++)
                        {
                            int offset = (row * 3 + tick) % 4;
                            for (int j = 0; j < 11 - offset; j++)
                                Dot(10 + 5 * offset + j, -25 + row * 5, j < 5 ? (byte)2 : (byte)12);
                        }
                        break;
                    case SkillEffect.Spark:
                        for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            if (dx == 0 && dy == 0) continue;
                            int start = 1 + tick * 2;
                            for (int r = start; r < start + (dx * dy == 0 ? 6 : 3); r++)
                                Dot(-18 + dx * r, -15 + dy * r, r == start ? (byte)2 : (byte)13);
                        }
                        break;
                    case SkillEffect.Shield:
                        for (int y = -19; y <= 19; y++)
                        for (int x = -16; x <= 16; x++)
                        {
                            int radius = 4 * x * x + 3 * y * y;
                            if (radius >= 930 && radius <= 1060)
                                Dot(x, y - 16, ((x + y + tick * 4) & 15) < 5 ? (byte)2 : (byte)12);
                        }
                        break;
                }
            }
            return cells;
        }
    }
}
