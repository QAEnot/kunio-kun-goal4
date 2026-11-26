namespace Kunio.Game.Core
{
    /// <summary>Which window counts as "on screen" for the simulation (E11.g, developer's decision of 2026-11-26).</summary>
    public enum ClassicViewRule : byte
    {
        /// <summary>The original 256 px window: Core is byte-equal to the ROM.</summary>
        Classic = 0,

        /// <summary>The 16:9 view (<see cref="WideView"/>): every object inside it gets the traits of a visible object.
        /// A gameplay rule: one per match, part of the snapshot and the hash.</summary>
        Wide = 1,
    }

    /// <summary>
    /// The 16:9 view window in field pixels (research/notes/MODERN_VIEW.md §2), shared by Core (visibility, E11.g) and
    /// the presentation (E11.d), so what is drawn is exactly what counts as visible.
    /// </summary>
    public static class WideView
    {
        /// <summary>Width of the field area of the 416 × 234 canvas.</summary>
        public const int Width = 416;

        /// <summary>Extra width on each side of the original 256 px window.</summary>
        public const int Margin = (Width - 256) / 2;

        /// <summary>Width of the field data (4 pages of 256 px).</summary>
        public const int FieldWidth = 1024;

        /// <summary>Left edge of the view for camera X (the left edge of the original window), kept inside the field
        /// data: 0..<see cref="FieldWidth"/> − <see cref="Width"/>.</summary>
        public static int Left(int cameraX)
        {
            int left = cameraX - Margin;
            if (left < 0) return 0;
            return left > FieldWidth - Width ? FieldWidth - Width : left;
        }

        /// <summary>True when field X is inside the view for camera X.</summary>
        public static bool Contains(int cameraX, int x)
        {
            int d = x - Left(cameraX);
            return d >= 0 && d < Width;
        }
    }
}
