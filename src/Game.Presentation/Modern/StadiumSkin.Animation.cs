using System;

namespace Kunio.Game.Presentation.Modern
{
    public sealed partial class StadiumSkin
    {
        public enum Playback { Loop, PingPong, Once }
        public enum Activation { Always, Goal, HomeGoal, AwayGoal, Miss, Victory }

        /// <summary>Shared by the timeline and the game. Do not repeat the endpoints on reversal.</summary>
        public static int FrameIndex(long tick, ReadOnlySpan<int> durations, Playback mode)
        {
            if (tick < 0 || durations.Length == 0 || durations.Length > 32 || (uint)mode > 2)
                throw new ArgumentOutOfRangeException();
            int cycle = 0;
            for (int i = 0; i < durations.Length; i++)
            {
                if (durations[i] < 1 || durations[i] > 600) throw new ArgumentOutOfRangeException(nameof(durations));
                cycle += durations[i];
                if (mode == Playback.PingPong && i > 0 && i < durations.Length - 1) cycle += durations[i];
            }
            if (mode == Playback.Once && tick >= cycle) return durations.Length - 1;
            int local = (int)(tick % cycle);
            for (int i = 0; i < durations.Length; i++)
            {
                if (local < durations[i]) return i;
                local -= durations[i];
            }
            for (int i = durations.Length - 2; i > 0; i--)
            {
                if (local < durations[i]) return i;
                local -= durations[i];
            }
            return 0;
        }

        public void AddAnimation(bool stands, int x, int y, int width, int height, byte[] owners, byte owner,
            int w, int h, int[] ticks, Playback mode, Activation trigger, Func<int, ReadOnlyMemory<byte>> source)
        {
            int stride = stands ? StandWidth : FieldLayer.Width;
            int length = stands ? StandSize : PitchSize;
            if (width < 1 || height < 1 || x < 0 || y < 0 || x > stride - width || y > length / stride - height ||
                owners.Length != length || owner == 0 || w < 1 || w > 256 || h < 1 || h > 192 ||
                (uint)trigger > 5 || (long)w * h * ticks.Length > PitchSize)
                throw new ArgumentException("Invalid stadium animation");
            FrameIndex(0, ticks, mode);
            var clip = new AnimationOverlay
            {
                X = x, Y = y, Width = width, Height = height, Owner = owner, Stride = stride,
                SourceWidth = w, SourceHeight = h, Mode = mode, Trigger = trigger,
                Ticks = (int[])ticks.Clone(), Cels = new byte[ticks.Length][]
            };
            for (int i = 0; i < ticks.Length; i++)
            {
                var pixels = source(i);
                if (pixels.Length != w * h) throw new ArgumentException("Wrong animation dimensions");
                clip.Cels[i] = pixels.ToArray();
                if (Array.Exists(clip.Cels[i], p => p > 64)) throw new ArgumentException("Invalid animation colour");
            }
            RegisterOverlay(clip, stands, owners);
            if (trigger != Activation.Always) _hasEffects = true;
        }

        private sealed class AnimationOverlay : Overlay
        {
            public int SourceWidth, SourceHeight;
            public int[] Ticks = null!;
            public byte[][] Cels = null!;
            public Playback Mode;
            public Activation Trigger;
            public long EventFrame;
            private int _index = -1;

            public override bool Advance(long frame, int goalFrame, int scorer)
            {
                long time = Trigger switch
                {
                    Activation.Always => frame,
                    Activation.Miss => EventFrame,
                    Activation.Victory => EventFrame,
                    Activation.HomeGoal when scorer != 0 => -1,
                    Activation.AwayGoal when scorer != 1 => -1,
                    _ => goalFrame >= 120 ? -1 : goalFrame
                };
                int index = time < 0 ? -1 : FrameIndex(time, Ticks, Mode);
                if (index == _index) return false;
                _index = index;
                return true;
            }

            public override void Draw()
            {
                if (_index < 0) return;
                var cel = Cels[_index];
                for (int y = 0; y < Height; y++)
                {
                    int dest = (Y + y) * Stride + X;
                    int row = ((2 * y + 1) * SourceHeight / (2 * Height)) * SourceWidth;
                    for (int x = 0; x < Width; x++, dest++)
                    {
                        if (Owners[dest] > Owner) continue;
                        byte p = cel[row + (2 * x + 1) * SourceWidth / (2 * Width)];
                        if (p != 0) Surface[dest] = p;
                    }
                }
            }
        }
    }
}
