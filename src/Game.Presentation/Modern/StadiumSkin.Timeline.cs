using System;

namespace Kunio.Game.Presentation.Modern
{
    public sealed partial class StadiumSkin
    {
        // A null pose hides the overlay for this frame. Only the displayed frame clock drives motion.
        public delegate (int Tick, int X, int Y)? LayerClock(long frame, Activation trigger, int elapsed);

        private static int Bound(int anchor, int shift, int limit) =>
            shift < -anchor ? 0 : shift > limit - anchor ? limit : anchor + shift;

        public void SetLayerClock(byte owner, LayerClock clock)
        {
            if (_overlays.Count == 0 || _overlays[_overlays.Count - 1].Owner != owner || clock == null)
                throw new ArgumentException("Expected a newly registered stadium layer");
            var item = _overlays[_overlays.Count - 1];
            item.AnchorX = item.X;
            item.AnchorY = item.Y;
            item.Clock = clock;
            if (item is AnimationOverlay clip) clip.Trigger = Activation.Always;
            _hasEffects = true;
        }

        // A scheduled picture cannot be baked into the background. Store its local rectangle only.
        public void AddMovingPicture(bool stands, int x, int y, int width, int height, byte[] owners, byte owner,
            int[] seconds, Func<int, byte[]> page)
        {
            int stride = stands ? StandWidth : FieldLayer.Width;
            int length = stands ? StandSize : PitchSize;
            if (width < 1 || height < 1 || x < 0 || y < 0 || x > stride - width || y > length / stride - height ||
                owners.Length != length || owner == 0 || seconds.Length < 1 || seconds.Length > 12)
                throw new ArgumentException("Invalid moving picture");
            var item = new MovingPicture { X = x, Y = y, Width = width, Height = height, Owner = owner,
                Stride = stride, Seconds = (int[])seconds.Clone(), Pages = new byte[seconds.Length][] };
            for (int i = 0; i < seconds.Length; i++)
            {
                if (seconds[i] < 1 || seconds[i] > 60) throw new ArgumentException("Invalid slide duration");
                item.Cycle += seconds[i];
                item.Pages[i] = Copy(page(i), width * height);
            }
            RegisterOverlay(item, stands, owners);
        }

        private sealed class MovingPicture : Overlay
        {
            public int[] Seconds = null!;
            public byte[][] Pages = null!;
            public int Cycle;
            private int _page = -1;

            public override bool Advance(long frame, int goalFrame, int scorer)
            {
                int time = (int)(frame / 60 % Cycle), page = 0;
                while (time >= Seconds[page]) time -= Seconds[page++];
                if (_page == page) return false;
                _page = page;
                return true;
            }

            public override void Draw()
            {
                byte[] pixels = Pages[_page];
                for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    int dest = (Y + y) * Stride + X + x;
                    byte ink = pixels[y * Width + x];
                    if (ink != 0 && Owners[dest] <= Owner) Surface[dest] = ink;
                }
            }
        }

        private sealed class MovingFans : Overlay
        {
            public Section Data = null!;
            public Reaction Current;

            public override bool Advance(long frame, int goalFrame, int scorer)
            {
                var clip = Data.Timeline[(int)Response(Data.Side, Current, scorer)];
                bool changed = false;
                for (int i = 0; i < Data.Groups.Length; i++)
                {
                    int phase = ((int)(frame % clip.Length) + clip.Length - i * clip.Length / 8) % clip.Length;
                    changed |= Data.Groups[i].Last != clip[phase];
                    Data.Groups[i].Last = clip[phase];
                }
                return changed;
            }

            public override void Draw()
            {
                for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    int dest = (Y + y) * Stride + X + x;
                    if (Owners[dest] > Owner) continue;
                    int row = y / 14, u = x + (row & 1) * 6, column = u / 12;
                    int src = ((column + row) & 1) * 168 + (y % 14) * 12 + u % 12;
                    Surface[dest] = Data.Groups[column % Data.Groups.Length].Last![src];
                }
            }
        }
    }
}
