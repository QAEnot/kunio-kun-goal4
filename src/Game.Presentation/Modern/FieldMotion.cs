using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>One step, from its actual starting snapshot to its completed sprite list.
    /// No history crosses a network correction, mode change or screen cut.</summary>
    internal sealed class FieldMotion
    {
        private const int X = 0x314, Y = 0x34D, Z = 0x386, Stride = 19;
        private readonly byte[] _from = new byte[ClassicRam.Size];
        private readonly byte[] _to = new byte[ClassicRam.Size];
        private int _frame;
        private bool _ready;

        // Kickoff, open play (including penalties), celebration and set piece.
        // Sub-screens 0, 4 and 7 build a new scene and must never blend into it.
        public static bool OnPitch(ReadOnlySpan<byte> ram) =>
            ram[0x58] == 0 && (ram[0x59] == 1 || ram[0x59] == 2 || ram[0x59] == 3 || ram[0x59] == 6);

        public void Begin(ReadOnlySpan<byte> ram)
        {
            ram.CopyTo(_from);
            _ready = false;
        }

        public void End(ReadOnlySpan<byte> ram)
        {
            ram.CopyTo(_to);
            _frame = 0;
            _ready = true;
        }

        private static int Read(ReadOnlySpan<byte> ram, int at) => ram[at] | ram[at + Stride] << 8;

        private static void Put(Span<byte> ram, int at, int value)
        {
            ram[at] = (byte)value;
            ram[at + Stride] = (byte)(value >> 8);
        }

        internal static int Blend(int target, int delta, int remaining, int count) =>
            target - (delta * remaining + (delta < 0 ? -1 : 1) * (count / 2)) / count;

        public bool Draw(Span<byte> picture, ReadOnlySpan<byte> ram, ClassicViewRule rule, bool pan = false)
        {
            if (!_ready) return false;
            _to.AsSpan().CopyTo(picture);
            int count = ram[0x5E6];
            int remaining = count - ++_frame;
            if (remaining > 0 && count <= 3)
            {
                for (int i = 0; i < Stride; i++)
                {
                    // Players, ball and markers. The weather routines own object 13.
                    if (i == 13 || (_from[0x74 + i] & 127) == 127) continue;
                    int x = Read(_to, X + i), y = Read(_to, Y + i), z = Read(_to, Z + i);
                    int dx = (short)(x - Read(_from, X + i));
                    int dy = (short)(y - Read(_from, Y + i));
                    int dz = (short)(z - Read(_from, Z + i));
                    // Snap the entire object on a discontinuity, including its shadow.
                    if (dx < -32 || dx > 32 || dy < -32 || dy > 32 || dz < -32 || dz > 32) continue;
                    Put(picture, X + i, Blend(x, dx, remaining, count));
                    Put(picture, Y + i, Blend(y, dy, remaining, count));
                    Put(picture, Z + i, Blend(z, dz, remaining, count));
                }
            }

            // The new sprite list is relative to the *next* scroll ($F0). Project it onto
            // this picture's background ($EC) before applying the common view offset.
            ram.Slice(0xEC, 4).CopyTo(picture.Slice(0xF0));
            if (pan)
            {
                // Stadium figures and the stand use the same horizontal scroll.
                int start = _from[0xF0] | _from[0xF1] << 8;
                int end = _to[0xF0] | _to[0xF1] << 8;
                int dx = end - start;
                if (remaining > 0 && dx >= -16 && dx <= 16) end = Blend(end, dx, remaining, count);
                picture[0xF0] = (byte)end;
                picture[0xF1] = (byte)(end >> 8);
            }
            ClassicSpriteVisibility.Update(picture, rule);
            return true;
        }
    }
}
