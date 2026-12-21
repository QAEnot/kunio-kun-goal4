using System;
using System.Collections.Generic;

namespace Kunio.Game.Presentation.Modern
{
    public sealed partial class StadiumSkin
    {
        // A separate transparent layer lets the moving edges reveal the current crowd, board
        // or paint below. Owners describe the highest non-cloth object at each world pixel.
        private byte[]? _pitchCloth, _standCloth, _pitchOwners, _standOwners;
        private readonly List<Fabric> _cloth = new List<Fabric>();
        private static readonly int[] Wave = { 0, 6, 11, 15, 16, 15, 11, 6, 0, -6, -11, -15, -16, -15, -11, -6 };

        private sealed class Fabric
        {
            public int X, Y, Width, Height, Stride, Pole, Amplitude, Ticks, Cycle, Page, Phase = -1;
            public byte Owner;
            public byte[] Surface = null!, Owners = null!;
            public byte[][] Pages = null!;
            public int[] Seconds = null!;

            public bool Advance(long frame)
            {
                int phase = (int)(frame / Ticks % Wave.Length);
                int time = (int)(frame / 60 % Cycle), page = 0;
                while (time >= Seconds[page]) time -= Seconds[page++];
                if (Phase == phase && Page == page) return false;
                Phase = phase;
                Page = page;
                return true;
            }

            public void Draw()
            {
                int span = Width - Pole - 1;
                int body = Pole > 0 ? Height * 2 / 3 : Height - 2 * Amplitude;
                var source = Pages[Page];
                for (int x = 0; x < Width; x++)
                {
                    bool mast = x < Pole;
                    int u = x - Pole;
                    // Free end grows in amplitude. A banner stays tied at both ends.
                    int strength = Pole > 0 ? (Amplitude * u + span / 2) / span :
                        (int)((4L * Amplitude * u * (span - u) + span * span / 2) / (span * span));
                    int bend = Wave[(u * 20 / span - Phase) & 15] * strength;
                    int offset = mast ? 0 : Amplitude + (bend + (bend < 0 ? -8 : 8)) / 16;
                    int dest = (Y + offset) * Stride + X + x;
                    int rows = mast ? Height : body;
                    for (int y = 0; y < rows; y++, dest += Stride)
                    {
                        if (Owners[dest] > Owner) continue;
                        // Map both borders exactly, including the bottom seam of a banner.
                        int sy = Pole > 0 ? y : (y * (Height - 1) + (body - 1) / 2) / (body - 1);
                        Surface[dest] = source[sy * Width + x];
                    }
                }
            }
        }

        // Register in back-to-front order, after the fixed ownership maps have been built.
        public void AddCloth(bool stands, int x, int y, int width, int height, byte[] owners, byte owner,
            bool flag, int amplitude, int ticks, int[] seconds, Func<int, byte[]> render)
        {
            int stride = stands ? StandWidth : FieldLayer.Width;
            int length = stands ? StandSize : PitchSize;
            if (width < 8 || height < 8 || x < 0 || y < 0 || x > stride - width || y > length / stride - height ||
                owners.Length != length || owner == 0 || amplitude < 1 || amplitude > 12 || ticks < 1 || ticks > 12 ||
                seconds.Length == 0 || seconds.Length > 12 || (flag && seconds.Length != 1))
                throw new ArgumentException("Invalid cloth");
            int limit = flag ? (height - height * 2 / 3) / 2 : height / 4;
            var fabric = new Fabric
            {
                X = x, Y = y, Width = width, Height = height, Stride = stride, Owner = owner,
                Pole = flag ? (width < 32 ? 1 : width / 32) : 0, Ticks = ticks,
                Amplitude = amplitude < limit ? amplitude : limit,
                Seconds = (int[])seconds.Clone(), Pages = new byte[seconds.Length][]
            };
            for (int i = 0; i < seconds.Length; i++)
            {
                if (seconds[i] < 1 || seconds[i] > 60) throw new ArgumentException("Invalid slide duration");
                fabric.Cycle += seconds[i];
                fabric.Pages[i] = Copy(render(i), width * height);
            }
            if (stands)
            {
                fabric.Surface = _standCloth ??= new byte[length];
                fabric.Owners = _standOwners ??= (byte[])owners.Clone();
            }
            else
            {
                fabric.Surface = _pitchCloth ??= new byte[length];
                fabric.Owners = _pitchOwners ??= (byte[])owners.Clone();
            }
            _cloth.Add(fabric);
        }

        public bool ShowCloth(long frame)
        {
            if (frame < 0) throw new ArgumentOutOfRangeException(nameof(frame));
            bool changed = false;
            foreach (var fabric in _cloth) changed |= fabric.Advance(frame);
            if (!changed) return false;
            if (_pitchCloth != null) Array.Clear(_pitchCloth, 0, _pitchCloth.Length);
            if (_standCloth != null) Array.Clear(_standCloth, 0, _standCloth.Length);
            foreach (var fabric in _cloth) fabric.Draw();
            return true;
        }
    }
}
