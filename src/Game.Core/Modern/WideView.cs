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

        /// <summary>The fill view's area (<see cref="FillView"/>, 640 × 256, E19): every object inside it gets the traits of a
        /// visible object. A gameplay rule like <see cref="Wide"/>; the client draws the part of it its window shows.</summary>
        Fill = 2,
    }

    /// <summary>
    /// The rule area of <see cref="ClassicViewRule.Fill"/> in field pixels (E19.a design, tasks/E19-fill-view/a-design/NOTES.md):
    /// 640 × 256, centred on the original window's centre (camera + 128, camera + 92) and kept inside the 1024 × 368 field
    /// data. Visibility: X inside the area; vertically the original 256-line page below the camera's top, extended up to
    /// <see cref="Top"/>, so Fill ⊇ Wide ⊇ Classic.
    /// </summary>
    public static class FillView
    {
        public const int Width = 640, Height = 256;

        /// <summary>Height of the field data (30 + 16 rows of 8 px).</summary>
        public const int FieldHeight = 368;

        /// <summary>Left edge for camera X: clamp(camera − 192, 0, 384).</summary>
        public static int Left(int cameraX) => Clamp(cameraX + 128 - Width / 2, WideView.FieldWidth - Width);

        /// <summary>Top edge for camera Y: clamp(camera − 36, 0, 112).</summary>
        public static int Top(int cameraY) => Clamp(cameraY + 92 - Height / 2, FieldHeight - Height);

        /// <summary>Lines above the camera's top that count as visible: camera Y − <see cref="Top"/> (0..63 for camera Y
        /// 0..$AF), never negative.</summary>
        public static int Up(int cameraY) => cameraY > Top(cameraY) ? cameraY - Top(cameraY) : 0;

        private static int Clamp(int value, int max) => value < 0 ? 0 : value > max ? max : value;

        /// <summary>True when field X is inside the area for camera X.</summary>
        public static bool Contains(int cameraX, int x)
        {
            int d = x - Left(cameraX);
            return d >= 0 && d < Width;
        }
    }

    /// <summary>
    /// The 16:9 view window in field pixels (research/notes/MODERN_VIEW.md §2), shared by Core (visibility, E11.g) and
    /// the presentation (E11.d), so what is drawn is exactly what counts as visible.
    /// </summary>
    public static class WideView
    {
        /// <summary>Width of the field area of the 416 × 234 canvas.</summary>
        public const int Width = 416;
        public const int FieldLines = 184;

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
