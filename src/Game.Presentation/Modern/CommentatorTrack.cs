using System;
using System.Collections.Generic;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>A sequence of captions and optional indexed portraits, sampled in visible match steps.</summary>
    public sealed class CommentatorTrack
    {
        public sealed class Cue
        {
            public string First { get; }
            public string Second { get; }
            public int Ticks { get; }
            private readonly byte[][] _poses;
            private readonly int[] _times;
            private readonly StadiumSkin.Playback _mode;

            public Cue(string first, string second, int ticks, StadiumSkin.Playback mode,
                IReadOnlyList<(int Duration, ReadOnlyMemory<byte> Pixels)> frames)
            {
                if (first.Length > 8 || second.Length > 8 || ticks < 1 || ticks > 600 || frames.Count > 32)
                    throw new ArgumentOutOfRangeException();
                First = first;
                Second = second;
                Ticks = ticks;
                _mode = mode;
                _times = new int[frames.Count];
                _poses = new byte[frames.Count][];
                for (int i = 0; i < frames.Count; i++)
                {
                    _times[i] = frames[i].Duration;
                    var pixels = frames[i].Pixels.Span;
                    if (pixels.Length != Hud.PortraitWidth * Hud.PortraitHeight) throw new ArgumentException(nameof(frames));
                    byte[] pose = _poses[i] = new byte[pixels.Length];
                    for (int p = 0; p < pixels.Length; p++)
                    {
                        if (pixels[p] > 64) throw new ArgumentException(nameof(frames));
                        pose[p] = pixels[p] == 0 ? Hud.Studio : (byte)(pixels[p] - 1);
                    }
                }
                if (frames.Count > 0) StadiumSkin.FrameIndex(0, _times, mode);
            }

            internal byte[]? Portrait(int age) => _poses.Length == 0 ? null :
                _poses[StadiumSkin.FrameIndex(age, _times, _mode)];
        }

        private readonly Cue[] _cues;
        public int Duration { get; }
        public CommentatorTrack(params Cue[] cues)
        {
            if (cues.Length == 0) throw new ArgumentException(nameof(cues));
            _cues = (Cue[])cues.Clone();
            foreach (Cue cue in cues) Duration = checked(Duration + cue.Ticks);
        }

        // Restarts and post-whistle scenes can outlast the script. Keep the final line on screen.
        internal (Cue Line, int Offset) At(int age)
        {
            for (int i = 0; i < _cues.Length - 1; i++)
            {
                if (age < _cues[i].Ticks) return (_cues[i], age);
                age -= _cues[i].Ticks;
            }
            return (_cues[_cues.Length - 1], age);
        }
    }
}
