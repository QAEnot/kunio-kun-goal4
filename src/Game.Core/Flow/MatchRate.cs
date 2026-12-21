using System;

namespace Kunio.Game.Core.Flow
{
    /// <summary>Nominal field steps per second, at the same NTSC frame rate as the original.</summary>
    public static class MatchRate
    {
        public static bool IsValid(int fps) => fps == 20 || fps == 30 || fps == 60;

        public static int Validate(int fps) => IsValid(fps) ? fps : throw new ArgumentOutOfRangeException(nameof(fps));

        public static int FramesPerStep(int fps) => 60 / Validate(fps);
    }
}
