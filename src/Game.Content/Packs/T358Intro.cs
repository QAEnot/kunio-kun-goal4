using System;
using System.Security.Cryptography;

namespace Kunio.Game.Content.Packs
{
    /// <summary>
    /// E18.q: the T358 hack's intro before the title: the logo 01/01 (NST "Nekketsu Sports Tournaments", vk.com/nekketsu, with a boy who
    /// punches: sprite type 8) and the story page 01/03 (text between two rules, the monk: type 9). The pack builder reads the two
    /// background pictures and their colours from the developer's own T358 ROM into the local pack (kind <c>intro-image</c>,
    /// docs/CONTENT_PACKS.md §3.17); the repository holds only the ROM offsets and the timeline below.
    /// <para>Evidence (tasks/E18-t358-screens/q-intro/NOTES.md, T358Machine from power-on, no input): both screens are a 32-byte header
    /// ("  TITLE SCREEN  ") then a name table and attribute table in PRG (file $27F000 the story, $27F800 the logo), 32-byte tiles (planes
    /// at +0, +8, +16, +24) from CHR $4000 (story) and $8000 (logo), colour c of palette row r at palette RAM r × 16 + c (c = 0: entry 0).
    /// The hack's colours (RGB through $401B) are tables by palette RAM entry: the logo's rows 0-1 in five steps of a flash (file $306D0 +
    /// $60 × i) and on white ($308B0), rows 2-3 (the shine) at $30670; the story's row 2 at $30910. Fades scale every colour, sprites
    /// too: (c &gt;&gt; 4) × level. Nes.Oracle.Tests T358IntroTests checks every frame of both screens.</para>
    /// <para>Time <c>t</c> counts frames since 01/01 opened (the hack's frame 31 after power-on).</para>
    /// </summary>
    public static class T358Intro
    {
        public const string Path = "graphics/t358-intro.bin";
        public const int Width = 256, Height = 240, Pixels = Width * Height, Positions = 64;

        private const int Header = 16, Prg = 0x200000, TileBytes = 32;
        private const int StoryNames = 0x27F020, LogoNames = 0x27F820, StoryChr = 0x4000, LogoChr = 0x8000;
        private const int LogoFlash = 0x306D0, FlashStep = 0x60, LogoWhite = 0x308B0, LogoShine = 0x30670, StoryRow = 0x30910;
        private static readonly byte[] Magic = { (byte)'K', (byte)'T', (byte)'3', (byte)'5', (byte)'8', (byte)'I', (byte)'N', (byte)'1' };

        /// <summary>Colour sets: <see cref="Flash"/> + 0-4 the logo's flash steps (0 its normal colours), <see cref="White"/> the logo on
        /// white, <see cref="Story"/> the story page.</summary>
        public const int Flash = 0, White = 5, Story = 6, Sets = 7;

        private const int PictureBytes = Pixels + 64;

        /// <summary>The file's size: magic, the logo and the story (colour index 0-15 per pixel, then 64 attribute bytes), the colour
        /// sets (RGB of each palette RAM entry 0-63).</summary>
        public const int Bytes = 8 + 2 * PictureBytes + Sets * Positions * 3;

        /// <summary>01/0B (the story page, black) opens; 01/03 from <see cref="StoryShown"/>; the hack leaves for its demo at
        /// <see cref="StoryEnd"/> (the client goes to the title).</summary>
        public const int StoryOpen = 180, StoryShown = 200, StoryEnd = 1644;

        /// <summary>Without input the story page fades out from this frame: levels 8 down to 1, then black until <see cref="StoryEnd"/>.</summary>
        public const int StoryTimeout = 1624;

        /// <summary>Frames after the frame Start was pressed on the story page until 01/09 (the title fading in) opens.</summary>
        public const int OutFrames = 38;

        /// <summary>Frames of 01/09, the title fading in, before 01/0A (<see cref="T358Title"/>) opens.</summary>
        public const int TitleFadeFrames = 36;

        /// <summary>Full brightness (no fade).</summary>
        public const int Full = -1;

        /// <summary>The parsed file.</summary>
        public sealed class Image
        {
            internal Image(byte[] file) => _file = file;
            private readonly byte[] _file;

            /// <summary>Colour index 0-15 of pixel (x, y) of the logo or the story.</summary>
            public int Index(bool story, int x, int y) => _file[8 + (story ? PictureBytes : 0) + y * Width + x];

            /// <summary>Attribute byte <paramref name="i"/> (0-63) of the picture's name table as stored.</summary>
            public byte Attribute(bool story, int i) => _file[8 + (story ? PictureBytes : 0) + Pixels + i];

            /// <summary>RGB component <paramref name="k"/> (0-2) of palette RAM entry <paramref name="position"/> in colour set
            /// <paramref name="set"/>.</summary>
            public byte Rgb(int set, int position, int k) => _file[8 + 2 * PictureBytes + (set * Positions + position) * 3 + k];
        }

        /// <summary>The palette RAM entry (0-63) of pixel (x, y) of a picture with these attributes.</summary>
        public static int Position(Image image, bool story, ReadOnlySpan<byte> attributes, int x, int y)
        {
            int c = image.Index(story, x, y);
            if (c == 0) return 0;
            int tx = x >> 3, ty = y >> 3;
            int row = attributes[(ty >> 2) * 8 + (tx >> 2)] >> (((ty & 2) << 1) | (tx & 2)) & 3;
            return row * 16 + c;
        }

        /// <summary>A colour component at a fade level (<see cref="Full"/>, or 0-16: (c &gt;&gt; 4) × level).</summary>
        public static byte Dim(byte c, int level) => level < 0 ? c : (byte)((c >> 4) * level);

        /// <summary>01/09: a colour component <paramref name="frame"/> frames after the title began fading in (black, then seven steps
        /// (c &gt;&gt; 3) × n).</summary>
        public static byte TitleDim(byte c, long frame)
        {
            int n = TitleStep(frame);
            return n < 0 ? c : (byte)((c >> 3) * n);
        }

        // 01/09: n of each frame (from 9 on: 4, 3, 4, 4, 4, 4, 4 frames), Full from TitleFadeFrames.
        private static readonly int[] TitleSteps = { 9, 13, 16, 20, 24, 28, 32 };

        /// <summary>The step n (0 black, 1-7) of 01/09 in frame <paramref name="frame"/> since it opened; <see cref="Full"/> once the title
        /// is up.</summary>
        public static int TitleStep(long frame)
        {
            if (frame >= TitleFadeFrames) return Full;
            int n = 0;
            while (n < TitleSteps.Length && frame >= TitleSteps[n]) n++;
            return n;
        }

        /// <summary>The picture shown at <paramref name="t"/>: false the logo, true the story.</summary>
        public static bool IsStory(long t) => t >= StoryOpen;

        /// <summary>The colour set and fade level of frame <paramref name="t"/>.</summary>
        public static (int Set, int Level) Colours(long t)
        {
            if (t >= StoryTimeout) return (Story, (int)Math.Max(0, StoryTimeout + 8 - t));
            if (t >= StoryOpen) return (Story, t < 185 ? 0 : t < StoryShown ? (int)(t - 184) : Full);
            if (t < 5) return (Flash, 0);
            if (t < 18) return (Flash, (int)(t - 4));
            if (t < 25) return (Flash + FlashSteps[t - 18], t == 18 ? 15 : Full);
            if (t < 43) return (Flash, Full);
            if (t < 142) return (White, Full);
            return (White, t < 158 ? (int)(158 - t) : 0);
        }

        // t 18-24: the flash runs up to step 4 and back.
        private static readonly int[] FlashSteps = { 1, 2, 3, 4, 3, 2, 1 };

        /// <summary>The fade level <paramref name="frames"/> after the frame Start was pressed on the story page (16 down to 1, then
        /// black).</summary>
        public static int OutLevel(long frames) => frames <= 16 ? (int)(17 - frames) : 0;

        // The shine on "NEKKETSU": attribute bytes 27-30 (tile rows 12-15, columns 12-27) from t 19, one step every 2 frames; byte 27 + j
        // takes Shine[s - 2j] while that is in range (rows 1-3), else keeps its own.
        private static readonly byte[] Shine = { 0x06, 0x0B, 0x0E, 0x09 };
        private const int ShineFirst = 27, ShineBytes = 4, ShineStart = 19;

        /// <summary>The attributes of frame <paramref name="t"/> into <paramref name="attributes"/> (64 bytes).</summary>
        public static void Attributes(Image image, long t, Span<byte> attributes)
        {
            if (image is null) throw new ArgumentNullException(nameof(image));
            bool story = IsStory(t);
            for (int i = 0; i < 64; i++) attributes[i] = image.Attribute(story, i);
            if (story || t < ShineStart) return;
            long s = (t - ShineStart) / 2;
            for (int j = 0; j < ShineBytes; j++)
            {
                long k = s - 2 * j;
                if (k >= 0 && k < Shine.Length) attributes[ShineFirst + j] = Shine[k];
            }
        }

        /// <summary>The logo boy's frame (sprite type 8 at (144, 86)) at <paramref name="t"/>, -1 when not shown.</summary>
        public static int BoyFrame(long t)
        {
            if (t < 1 || t >= StoryOpen) return -1;
            int frame = 0;
            while (frame + 1 < BoyFrames.Length && t >= BoyFrames[frame + 1]) frame++;
            return frame;
        }

        // The first t of frames 0-7.
        private static readonly int[] BoyFrames = { 1, 13, 19, 25, 31, 37, 43, 47 };

        /// <summary>The boy's and the monk's object positions (NES, as the hack's object table).</summary>
        public const int BoyX = 144, BoyY = 86, MonkX = 192, MonkY = 203;

        /// <summary>The boy's colour block (<c>$05AE</c> on 01/01, with <c>$7B3B</c> = 1: the kit slots from the block too); the monk's is
        /// <c>T358SpriteImage.MonkBlock</c>.</summary>
        public const int BoyBlock = 0x30;

        // The monk from t 181: frame 0 for 48, 3 for 24, 0 for 48, then series of blinks (frame 1 for 6, 0 for 6) with a pause after each:
        // (blinks, pause); then frame 2 to the end. The hack's run from power-on without input; the counts look random (not traced).
        private static readonly (int Blinks, int Pause)[] MonkSeries = { (2, 48), (8, 54), (16, 54), (16, 54), (16, 70), (2, 54), (4, 86) };
        private const int MonkStart = 181;

        /// <summary>The monk's frame (sprite type 9 at (192, 203)) at <paramref name="t"/>, -1 when not shown.</summary>
        public static int MonkFrame(long t)
        {
            if (t < MonkStart) return -1;
            long f = t - MonkStart;
            if (f < 48) return 0;
            if (f < 72) return 3;
            if (f < 120) return 0;
            f -= 120;
            foreach ((int blinks, int pause) in MonkSeries)
            {
                long blinking = 12 * blinks - 6;
                if (f < blinking) return f % 12 < 6 ? 1 : 0;
                f -= blinking;
                if (f < pause) return 0;
                f -= pause;
            }
            return MonkTail(f);
        }

        // After the series: frame 2 until the screen ends.
        private static int MonkTail(long f) => 2;

        /// <summary>The picture file of <paramref name="t358"/> (the whole ROM file). Throws <see cref="ArgumentException"/> for another file.</summary>
        public static byte[] PackFile(byte[] t358)
        {
            if (t358 is null) throw new ArgumentNullException(nameof(t358));
            string sha = Convert.ToHexString(SHA256.HashData(t358)).ToLowerInvariant();
            if (sha != T358Font.Sha256) throw new ArgumentException($"Not the T358 ROM the intro offsets belong to (SHA-256 {sha}, expected {T358Font.Sha256}).", nameof(t358));
            var file = new byte[Bytes];
            Magic.CopyTo(file, 0);
            Picture(t358, LogoNames, LogoChr, file.AsSpan(8, PictureBytes));
            Picture(t358, StoryNames, StoryChr, file.AsSpan(8 + PictureBytes, PictureBytes));
            Span<byte> sets = file.AsSpan(8 + 2 * PictureBytes);
            for (int i = 0; i < 5; i++) Logo(t358, LogoFlash + FlashStep * i, sets.Slice((Flash + i) * Positions * 3, Positions * 3));
            Logo(t358, LogoWhite, sets.Slice(White * Positions * 3, Positions * 3));
            Entries(t358, StoryRow, 32, 16, sets.Slice(Story * Positions * 3, Positions * 3));
            return file;
        }

        // Colour indices from the name table at `names` (960 bytes, then 64 attribute bytes) and the tiles at CHR `chr`.
        private static void Picture(byte[] rom, int names, int chr, Span<byte> into)
        {
            ReadOnlySpan<byte> tiles = rom.AsSpan(Header + Prg + chr, 256 * TileBytes);
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    int a = rom[names + (y >> 3) * 32 + (x >> 3)] * TileBytes + (y & 7), bit = 7 - (x & 7);
                    into[y * Width + x] = (byte)((tiles[a] >> bit & 1) | (tiles[a + 8] >> bit & 1) << 1 | (tiles[a + 16] >> bit & 1) << 2 | (tiles[a + 24] >> bit & 1) << 3);
                }
            rom.AsSpan(names + 960, 64).CopyTo(into.Slice(Pixels));
        }

        // A logo set: rows 0-1 from `rows01`, rows 2-3 from the shine's table.
        private static void Logo(byte[] rom, int rows01, Span<byte> set)
        {
            Entries(rom, rows01, 0, 32, set);
            Entries(rom, LogoShine, 32, 32, set);
        }

        // `count` RGB entries from `at` into the set from palette RAM entry `first`; FF FF FF (the hack's "keep") is left black.
        private static void Entries(byte[] rom, int at, int first, int count, Span<byte> set)
        {
            for (int i = 0; i < count; i++)
            {
                ReadOnlySpan<byte> rgb = rom.AsSpan(at + 3 * i, 3);
                if (rgb[0] == 0xFF && rgb[1] == 0xFF && rgb[2] == 0xFF) continue;
                rgb.CopyTo(set.Slice((first + i) * 3, 3));
            }
        }

        /// <summary>Reads a picture file; throws <see cref="FormatException"/> for anything <see cref="PackFile"/> cannot produce.</summary>
        public static Image Read(byte[] file)
        {
            if (file is null) throw new ArgumentNullException(nameof(file));
            if (file.Length != Bytes || !file.AsSpan(0, Magic.Length).SequenceEqual(Magic))
                throw new FormatException($"An intro image is \"KT358IN1\", two {Width} x {Height} pictures and {Sets} colour sets ({Bytes} bytes).");
            for (int p = 0; p < 2; p++)
                for (int i = 0; i < Pixels; i++)
                    if (file[8 + p * PictureBytes + i] > 15) throw new FormatException($"Colour index {file[8 + p * PictureBytes + i]} at byte {8 + p * PictureBytes + i} is over 15.");
            return new Image(file);
        }

        /// <summary>Checks an intro image file.</summary>
        public static void Parse(byte[] bytes, string packId, string path)
        {
            try { Read(bytes); }
            catch (FormatException e) { throw new PackValidationException(PackError.InvalidValue, packId, path, e.Message); }
        }
    }
}
