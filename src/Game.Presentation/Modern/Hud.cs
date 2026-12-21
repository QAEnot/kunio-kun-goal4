using System;
using System.Collections.Generic;
using System.Globalization;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>The words of the HUD in the player's language (E15.a ids <c>hud.*</c>; the host fills them).</summary>
    public sealed class HudLabels
    {
        public string Time { get; set; } = "TIME";
        public string Score { get; set; } = "SCORE";
        /// <summary>Short mark of the game's score line ("и").</summary>
        public string Game { get; set; } = "G";
        /// <summary>Short mark of the minibattle (series) score line ("м").</summary>
        public string Series { get; set; } = "M";
        public string Pause { get; set; } = "PAUSE";
        public string Wind { get; set; } = "WIND";
        public string Humidity { get; set; } = "HUMID";
        public string Rain { get; set; } = "RAIN";
        public string Storm { get; set; } = "STORM";
        public string Tornado { get; set; } = "TWIST";
    }

    /// <summary>
    /// E14.f: the bottom panel of the 16:9 view (416 × 50, under the field), after T358's HUD (screenshot gbCl9D9pjH, research/notes/T358-MATCH.md):
    /// <list type="bullet">
    /// <item>left: "Время" (paused: "Пауза" and the human number of the player who paused; in the countdown the digit 4-3-2-1 after "Время"),
    /// the half 1-4 in a box and the clock m:ss ($05C1, $05C0, $05BF), "Счёт", the game's score ($052E-$052F) and series wins when available;</item>
    /// <item>centre: the field at 1/8 (one pixel a tile: 128 × 46), the humans' numbers on their players, dots for the bots, the ball;</item>
    /// <item>left with the clock: wind direction, humidity, rain, storm and tornado. Right: live commentary.</item>
    /// </list>
    /// Text is drawn with the interface font through <c>glyph</c> (8 bytes a character, bit 7 left). Engine-free; one instance per
    /// renderer thread.
    /// </summary>
    public sealed partial class Hud
    {
        public const int Width = ModernView.WideWidth, Height = ModernView.HudLines;
        public const int CompactHeight = ModernView.ClassicHeight - ClassicPresentation.FieldLines;
        public static int HeightFor(int width) => width == ModernView.ClassicWidth ? CompactHeight : Height;
        public const int MapWidth = FieldLayer.Columns, MapHeight = FieldLayer.Rows;
        public const int MapLeft = (Width - MapWidth) / 2, MapTop = 2;

        // NES colour indices.
        public const byte Backdrop = 0x0F, Frame = 0x30, Text = 0x30, MeterOn = 0x2A, MeterOff = 0x00, Ball = 0x30;
        public static readonly byte[] TeamColours = { 0x16, 0x12 };

        private readonly Func<string, byte[]> _glyph;
        private readonly Dictionary<string, byte[]> _glyphs = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        private readonly byte[] _map = new byte[MapWidth * MapHeight];
        private readonly byte[] _counts = new byte[MapWidth * MapHeight * 4], _palettes = new byte[MapWidth * MapHeight];
        private readonly byte[] _common = new byte[4 * 4];                     // per palette: the counts of its most frequent tile
        private int _mapVersion = -1;
        private readonly byte[] _mapPalette = new byte[16];

        public Hud(Func<string, byte[]> glyph, HudLabels labels, T358SpriteImage? image = null, Func<string, string>? translate = null)
        {
            _glyph = glyph ?? throw new ArgumentNullException(nameof(glyph));
            Labels = labels ?? throw new ArgumentNullException(nameof(labels));
            _translate = translate;
            if (image?.HasCommentator == true) LoadPortraits(image);
            for (int i = 0; i < _map.Length; i++) _map[i] = Backdrop;
        }

        public HudLabels Labels { get; }

        // The local settings overlay can change this while a worker renders a match.
        private volatile bool _showCommentator = true;
        public bool ShowCommentator { get => _showCommentator; set => _showCommentator = value; }

        /// <summary>Runs every branch of <see cref="Render"/> once on a scratch canvas (pause, countdown, series, every wind direction,
        /// the glyphs of digits and labels), so that the first match frames that need them are not slowed by just-in-time compilation
        /// (E11.f's 8 ms budget). Leaves no state behind.</summary>
        public void WarmUp()
        {
            var ram = new byte[ClassicMatch.StateSize];
            var canvas = new byte[Width * Height];
            int[]? series = SeriesWins;
            SeriesWins = new[] { 0, 0 };
            ram[0x568] = 0;
            ram[0x466] = 0x82;
            ram[0x494] = 4;
            ram[0x495] = 0x3C;
            ram[0x5FB] = 0x50;
            ram[0x5FD] = 9;
            foreach (byte direction in Arrows.Keys)
                for (int d = 0; d < 10; d++)
                {
                    ram[0x5FE] = direction;
                    ram[0x5BF] = ram[0x5C0] = ram[0x5C1] = ram[0x559] = (byte)d;
                    ram[0x52E] = ram[0x52F] = (byte)(d << 4 | d);
                    Render(ram, new ClassicStepState { Pause = (byte)(d % 3 == 0 ? 1 : d % 3 == 1 ? 5 : 5 + 16 * (d & 3)) }, canvas, Width, 0);
                }
            SeriesWins = series;
            var blank = new PpuState(new byte[0x2000]);                         // the map's counting and colouring (E14.k) on a blank field
            Count(new FieldLayer(), blank);
            Colour(blank);
            for (int i = 0; i < _map.Length; i++) _map[i] = Backdrop;           // Follow recounts at the first real field (its version)
        }

        /// <summary>Human number (1-12) of each of the four pads; 0 = none. Default: pad n plays human n + 1.</summary>
        public byte[] PadHumans { get; } = { 1, 2, 3, 4 };

        /// <summary>Series wins of the left and the right side in game score order. Null hides the line.</summary>
        public int[]? SeriesWins { get; set; }

        /// <summary>RAM side zero is the host. A training session has no match result.</summary>
        public void SetSeries(MatchConfig config, Series? series)
        {
            SeriesWins = series == null || config.Mode == MatchMode.PenaltyTraining
                ? null
                : new[] { series.Wins(config.HostTeam), series.Wins(config.HostTeam ^ 1) };
        }

        /// <summary>The map's background, one colour a field tile (<see cref="MapWidth"/> × <see cref="MapHeight"/>).</summary>
        public ReadOnlySpan<byte> Map => _map;

        /// <summary>Follows the field (call it right after the field is rendered, while the PPU holds the field's CHR banks:
        /// <see cref="ModernView.Attach"/>). When the map was (re)built the share of the pixel values 0-3 of every tile is counted once;
        /// every call colours the map with the current palette, so it fades with the field.</summary>
        public void Follow(FieldLayer field, PpuState ppu)
        {
            if (field is null) throw new ArgumentNullException(nameof(field));
            if (ppu is null) throw new ArgumentNullException(nameof(ppu));
            if (!field.Loaded) return;
            bool changed = false;
            if (field.Version != _mapVersion)
            {
                _mapVersion = field.Version;
                MapUpdates++;
                Count(field, ppu);
                changed = true;
            }
            for (int i = 0; i < 16; i++)
            {
                byte c = ppu.PaletteColor(i);
                if (c != _mapPalette[i]) { _mapPalette[i] = c; changed = true; }
            }
            if (changed) Colour(ppu);
        }

        /// <summary>How many times the tile counts were rebuilt (diagnostics).</summary>
        public int MapUpdates { get; private set; }

        // Per tile: its attribute palette and how many of its 64 pixels have the values 0-3; per palette the counts of its most frequent
        // tile (the bare ground of that palette).
        private void Count(FieldLayer field, PpuState ppu)
        {
            Span<short> frequency = stackalloc short[256 * 4];
            // A field has at most 256 different tiles: count each pattern once (E11.f's frame budget).
            int patternBase = (ppu.Control & 0x10) << 8;
            Span<bool> known = stackalloc bool[256];
            Span<byte> byTile = stackalloc byte[256 * 4];
            for (int ty = 0; ty < MapHeight; ty++)
                for (int tx = 0; tx < MapWidth; tx++)
                {
                    int t = ty * MapWidth + tx, tile = field.ShownTile(tx, ty, ppu);
                    Span<byte> counts = byTile.Slice(tile * 4, 4);
                    if (!known[tile])
                    {
                        known[tile] = true;
                        for (int row = 0; row < 8; row++)
                        {
                            int address = patternBase | tile << 4 | row;
                            int low = ppu.ReadChr(address), high = ppu.ReadChr(address | 8);
                            for (int bit = 0; bit < 8; bit++) counts[(high >> bit & 1) << 1 | (low >> bit & 1)]++;
                        }
                    }
                    counts.CopyTo(_counts.AsSpan(t * 4, 4));
                    int palette = field.Palette(tx, ty) & 3;
                    _palettes[t] = (byte)palette;
                    frequency[palette << 8 | tile]++;
                }
            for (int palette = 0; palette < 4; palette++)
            {
                int most = 0;
                for (int tile = 1; tile < 256; tile++) if (frequency[palette << 8 | tile] > frequency[palette << 8 | most]) most = tile;
                byTile.Slice(most * 4, 4).CopyTo(_common.AsSpan(palette * 4, 4));
            }
        }

        /// <summary>A tile is a line when it has this many more pixels of its palette's lightest colour than the palette's most frequent
        /// tile: the ground's texture has 3-8 of them on earth and sand ($37 / $30 specks), line tiles 9-35 (measured on the three surfaces,
        /// dry and wet; E14.k).</summary>
        public const int LineExcess = 5;

        // A line tile (LineExcess) shows its palette's lightest colour (the lines: $30 on grass and sand, $37 on earth) at full brightness;
        // any other tile the colour most of its pixels have, one brightness row darker (developer 2026-12-02: dimmer colours, the markings
        // clearly visible).
        private void Colour(PpuState ppu)
        {
            Span<byte> colour = stackalloc byte[4];
            Span<bool> line = stackalloc bool[_map.Length];
            for (int t = 0; t < _map.Length; t++)
            {
                int palette = _palettes[t];
                int light = 1;
                for (int v = 2; v < 4; v++)
                    if (Lightness(ppu.PaletteColor(palette << 2 | v)) > Lightness(ppu.PaletteColor(palette << 2 | light))) light = v;
                line[t] = _counts[t * 4 + light] - _common[palette * 4 + light] >= LineExcess;
            }
            for (int t = 0; t < _map.Length; t++)
            {
                colour[0] = ppu.PaletteColor(0);
                int light = 1;
                for (int v = 1; v < 4; v++)
                {
                    colour[v] = ppu.PaletteColor(_palettes[t] << 2 | v);
                    if (Lightness(colour[v]) > Lightness(colour[light])) light = v;
                }
                int best = 0;
                for (int v = 1; v < 4; v++) if (_counts[t * 4 + v] > _counts[t * 4 + best]) best = v;
                _map[t] = line[t] && Connected(line, t) ? colour[light] : Dim(colour[best]);
            }
        }

        // A line tile has a line neighbour (8 around); a lone one is a speck of the ground's texture.
        private static bool Connected(ReadOnlySpan<bool> line, int t)
        {
            int x = t % MapWidth, y = t / MapWidth;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if ((dx != 0 || dy != 0) && nx >= 0 && nx < MapWidth && ny >= 0 && ny < MapHeight && line[ny * MapWidth + nx]) return true;
                }
            return false;
        }

        // NES colours: the row $x0-$xC is the brightness; $xD-$xF are black. In a row the grey/white $x0 is the lightest (sand $37 with
        // white $30 lines).
        private static int Lightness(byte c) => (c & 0x0F) >= 0x0D ? -1 : (c >> 4 & 3) * 2 + ((c & 0x0F) == 0 ? 1 : 0);

        /// <summary>One brightness row darker ($2A -> $1A); the darkest row and black stay.</summary>
        public static byte Dim(byte c) => (c & 0x0F) >= 0x0D || c < 0x10 ? c : (byte)(c - 0x10);

        /// <summary>Draws the panel into <paramref name="canvas"/> (classic width or at least <see cref="Width"/>) from line
        /// <paramref name="top"/> for <see cref="HeightFor"/> lines.</summary>
        public void Render(ReadOnlySpan<byte> ram, ClassicStepState state, Span<byte> canvas, int width, int top,
            StadiumArt? stadium = null, int goalFrame = 0)
        {
            if (ram.Length < ClassicMatch.StateSize) throw new ArgumentException("2 KiB of RAM are required.", nameof(ram));
            if (state is null) throw new ArgumentNullException(nameof(state));
            bool compact = width == ModernView.ClassicWidth;
            int height = HeightFor(width);
            if ((!compact && width < Width) || canvas.Length < (top + height) * width) throw new ArgumentException("The canvas is too small.", nameof(canvas));
            canvas.Slice(top * width, height * width).Fill(Backdrop);
            // Keep the map and its markers pixel-for-pixel. In 4:3 each side has 62 px including the border.
            int map = (width - MapWidth) / 2;
            int left = compact ? 0 : 2;
            int right = map + MapWidth + 2;
            int clock = compact ? 62 : 68;
            int inset = compact ? 0 : 1;
            int mapOffset = (height - MapHeight) / 2;
            Box(canvas, width, left, top + inset, clock, height - 2 * inset);
            Box(canvas, width, map - 1, top + inset, MapWidth + 2, height - 2 * inset);
            Clock(ram, state, canvas, width, left + (compact ? 3 : 6), top + (compact ? 3 : 4));
            if (!compact) Box(canvas, width, left + clock + 1, top + 1, map - 3 - left - clock, Height - 2);
            Weather(ram, canvas, width, left + clock + 4, top + (compact ? 40 : 4), map - 16);
            if (goalFrame > 0 && stadium != null)
            {
                // StadiumArt rows 24..26 begin five lines into the band. Centre the lettering
                // in the map so the full-width black strip cannot hide the score and reaction.
                const int lines = 24;
                Span<byte> banner = stackalloc byte[MapWidth * lines];
                stadium.RenderBand(goalFrame, banner, MapWidth, 5, lines);
                for (int r = 0; r < lines; r++)
                    banner.Slice(r * MapWidth, MapWidth).CopyTo(canvas.Slice((top + (height - lines) / 2 + r) * width + map, MapWidth));
            }
            else
            {
                // The top edge includes a bright stadium strip. Extend the bare ground from the bottom
                // into both margins before drawing markers, keeping the 1:8 map centred.
                ReadOnlySpan<byte> ground = _map.AsSpan(_map.Length - MapWidth);
                for (int row = inset + 1; row < mapOffset; row++)
                {
                    ground.CopyTo(canvas.Slice((top + row) * width + map, MapWidth));
                    ground.CopyTo(canvas.Slice((top + height - 1 - row) * width + map, MapWidth));
                }
                MiniMap(ram, state.Humans, canvas, width, map, top + mapOffset);
            }
            if (ShowCommentator)
            {
                Box(canvas, width, right, top + inset, width - right - left, height - 2 * inset);
                Broadcast(canvas, width, right, top, width - right - left, compact);
            }
        }

        // 07:DE83..DEAD checks all four LOSS bytes, including the fraction.
        private static bool Loss(ReadOnlySpan<byte> ram) =>
            (ram[0x57] & 0x20) == 0 && (ram[0x5C1] | ram[0x5C0] | ram[0x5BF]) == 0 &&
            (ram[0x5C2] | ram[0x5C3] | ram[0x5C4] | ram[0x5C5]) != 0;

        private void Clock(ReadOnlySpan<byte> ram, ClassicStepState state, Span<byte> canvas, int width, int x, int y)
        {
            byte pause = state.Pause;
            int owner = PauseFlow.Owner(pause), digit = PauseFlow.Digit(pause);
            string first = Labels.Time;
            if (digit > 0) first = Labels.Time + " " + digit.ToString(CultureInfo.InvariantCulture);
            else if (pause != 0)
            {
                first = Labels.Pause;
                int human = owner >= 0 ? HumanMarkers.PadHuman(ram, state.Humans, PadHumans, owner) : 0;
                if (human != 0) first += (human >= 10 ? "" : " ") + human.ToString(CultureInfo.InvariantCulture);
            }
            bool compact = width == ModernView.ClassicWidth;
            const int step = 9;
            Draw(canvas, width, x, y, first, Text);

            int half = ram[0x559] + 1;
            for (int r = 0; r < 8; r++) canvas.Slice((y + step + r) * width + x, 8).Fill(Text);
            Draw(canvas, width, x, y + step, Digit(half), Backdrop);
            if (Loss(ram)) Draw(canvas, width, x + 16, y + step, "LOSS", Accent);
            else
            {
                string minutes = ram[0x5C1] == 10 ? "10" : Digit(ram[0x5C1]);
                Draw(canvas, width, x + 16, y + step, $"{minutes}:{Digit(ram[0x5C0])}{Digit(ram[0x5BF])}", Text);
            }

            bool scoreLabel = !compact || SeriesWins?.Length != 2;
            if (scoreLabel) Draw(canvas, width, x + 8, y + step * 2, Labels.Score, Text);
            int scoreY = y + step * (scoreLabel ? 3 : 2);
            Draw(canvas, width, x, scoreY, $"{Labels.Game} {Bcd(ram[0x52E])}-{Bcd(ram[0x52F])}", Text);
            if (SeriesWins is int[] wins && wins.Length == 2)
                Draw(canvas, width, x, scoreY + step, $"{Labels.Series} {wins[0].ToString(CultureInfo.InvariantCulture)}-{wins[1].ToString(CultureInfo.InvariantCulture)}", Text);
        }

        private static string Digit(int d) => d >= 0 && d <= 9 ? ((char)('0' + d)).ToString() : "0";

        private static string Bcd(byte v) => (v >> 4) == 0 ? Digit(v & 0x0F) : Digit(v >> 4) + Digit(v & 0x0F);

        // Centre: the field at 1/8, the players and the ball. Object position: X $0314/$0327, ground Y $034D/$0360 (field pixels).
        // Bots: 2 x 2 dots in a dark rim; the ball: 3 x 3 with a dark rim; a human's player: only the human's number, white in a black outline, centred on
        // the player. Sizes: developer 2026-12-02 (the ball and the own player a little larger).
        private void MiniMap(ReadOnlySpan<byte> ram, HumanControl? humans, Span<byte> canvas, int width, int x0, int y0)
        {
            for (int y = 0; y < MapHeight; y++) _map.AsSpan(y * MapWidth, MapWidth).CopyTo(canvas.Slice((y0 + y) * width + x0, MapWidth));
            Span<int> human = stackalloc int[12];
            HumanMarkers.Fill(ram, humans, PadHumans, human);                   // E6.h: every human, also those outside the RAM's slots
            for (int o = 0; o < 12; o++)
            {
                if (human[o] != 0 || Hidden(ram, o)) continue;
                (int px, int py) = Position(ram, o);
                Dot(canvas, width, x0, y0, px, py, BotSize + 2, Backdrop);     // a dark rim: seen on any surface (developer 2026-12-02)
                Dot(canvas, width, x0, y0, px, py, BotSize, TeamColours[o & 1]);
            }
            for (int o = 0; o < 12; o++)
            {
                if (human[o] == 0 || Hidden(ram, o)) continue;
                (int px, int py) = Position(ram, o);
                string n = human[o].ToString(CultureInfo.InvariantCulture);
                int w = n.Length * (TinyWidth + 1) - 1;
                int hx = Clamp(px - w / 2, 1, MapWidth - w - 1), hy = Clamp(py - TinyHeight / 2, 1, MapHeight - TinyHeight - 1);
                Tiny(canvas, width, x0 + hx, y0 + hy, n);                        // the digits alone in a black outline (developer 2026-12-02)
            }
            if (Hidden(ram, 12)) return;
            (int bx, int by) = Position(ram, 12);                               // the ball last: always seen
            Dot(canvas, width, x0, y0, bx, by, BallSize + 2, Backdrop);
            Dot(canvas, width, x0, y0, bx, by, BallSize, Ball);
        }

        // E25.c: the ROM leaves an object with animation $7F out of the sprite list (07:EBA3, EBBF): the penalty modes' benched players.
        private static bool Hidden(ReadOnlySpan<byte> ram, int o) => (ram[0x74 + o] & 0x7F) == 0x7F;

        /// <summary>E25.c: the minimap's digits, 3 x 5 pixels (rows of 3 bits, bit 2 left; developer 2026-12-15: smaller numbers).</summary>
        public const int TinyWidth = 3, TinyHeight = 5;

        public static readonly byte[][] TinyDigits =
        {
            new byte[] { 7, 5, 5, 5, 7 }, new byte[] { 2, 6, 2, 2, 7 }, new byte[] { 7, 1, 7, 4, 7 }, new byte[] { 7, 1, 7, 1, 7 },
            new byte[] { 5, 5, 7, 1, 1 }, new byte[] { 7, 4, 7, 1, 7 }, new byte[] { 7, 4, 7, 5, 7 }, new byte[] { 7, 1, 1, 1, 1 },
            new byte[] { 7, 5, 7, 5, 7 }, new byte[] { 7, 5, 7, 1, 7 },
        };

        // Digits in Text over a one-pixel Backdrop outline, one pixel apart.
        private static void Tiny(Span<byte> canvas, int width, int x, int y, string digits)
        {
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < digits.Length; i++)
                {
                    byte[] g = TinyDigits[digits[i] - '0'];
                    int gx = x + i * (TinyWidth + 1);
                    for (int r = 0; r < TinyHeight; r++)
                        for (int c = 0; c < TinyWidth; c++)
                        {
                            if ((g[r] >> (TinyWidth - 1 - c) & 1) == 0) continue;
                            if (pass == 1) { canvas[(y + r) * width + gx + c] = Text; continue; }
                            for (int dy = -1; dy <= 1; dy++)
                                for (int dx = -1; dx <= 1; dx++) canvas[(y + r + dy) * width + gx + c + dx] = Backdrop;
                        }
                }
        }

        /// <summary>Mark sizes on the map, pixels.</summary>
        public const int BotSize = 2, BallSize = 3;

        private static (int X, int Y) Position(ReadOnlySpan<byte> ram, int o) =>
            ((ram[0x314 + o] | ram[0x327 + o] << 8) >> 3, (ram[0x34D + o] | ram[0x360 + o] << 8) >> 3);

        private static void Dot(Span<byte> canvas, int width, int x0, int y0, int x, int y, int size, byte colour)
        {
            x = Clamp(x - size / 2, 0, MapWidth - size);
            y = Clamp(y - size / 2, 0, MapHeight - size);
            for (int r = 0; r < size; r++) canvas.Slice((y0 + y + r) * width + x0 + x, size).Fill(colour);
        }

        // Current weather. Meters 0-4 (choices of E14.f, research/notes in NOTES.md):
        // wind: strength $05FD (0-9) -> (s + 1) / 2, at most 4; humidity: $05FB bits 4-6 (0-5, 20 % steps) -> * 4 / 5 rounded;
        // rain: while it rains ($0466 & $7F = 2) the rain level $0494 bits 0-3, else 0; storm, tornado: the levels of $0495 (0-3) -> 0, 1, 3, 4.
        private void Weather(ReadOnlySpan<byte> ram, Span<byte> canvas, int width, int x, int y, int meterX)
        {
            int strength = ram[0x5FD], humidity = (ram[0x5FB] >> 4) & 7;
            Span<int> meters = stackalloc int[]
            {
                Clamp((strength + 1) / 2, 0, 4),
                Clamp((humidity * 4 + 2) / 5, 0, 4),
                (ram[0x466] & 0x7F) == 2 ? Clamp(ram[0x494] & 0x0F, 0, 4) : 0,
                Level((ram[0x495] >> 2) & 3),
                Level((ram[0x495] >> 4) & 3),
            };
            if (width == ModernView.ClassicWidth)
            {
                for (int i = 0; i < meters.Length; i++)
                {
                    int column = 3 + 12 * i;
                    if (i == 0 && strength != 0) Arrow(canvas, width, column, y, ram[0x5FE]);
                    else Glyph(canvas, width, column, y, WeatherIcons[i], Text);
                    for (int bar = 0; bar < 4; bar++)
                        for (int r = 0; r <= bar; r++)
                            canvas.Slice((y + 11 - r) * width + column - 1 + bar * 3, 2).Fill(bar < meters[i] ? MeterOn : MeterOff);
                }
                return;
            }
            for (int i = 0; i < 5; i++)
            {
                string label = i switch { 0 => Labels.Wind, 1 => Labels.Humidity, 2 => Labels.Rain, 3 => Labels.Storm, _ => Labels.Tornado };
                int cells = (meterX - x - (i == 0 ? 11 : 0)) / 8;
                if (label.Length > cells) label = label.Substring(0, cells - 1) + ".";
                Draw(canvas, width, x, y + 9 * i, label, Text);
                Meter(canvas, width, meterX, y + 9 * i, meters[i]);
            }
            if (strength != 0) Arrow(canvas, width, meterX - 11, y, ram[0x5FE]);
        }

        private static readonly byte[][] WeatherIcons =
        {
            new byte[] { 0x0C, 0x12, 0xFC, 0, 0x7E, 0, 0xFC, 0x04 }, // air
            new byte[] { 0x10, 0x38, 0x38, 0x7C, 0x6C, 0x64, 0x38, 0 }, // drop
            new byte[] { 0x38, 0x7C, 0xFF, 0xFF, 0, 0x49, 0x92, 0 }, // rain
            new byte[] { 0x0E, 0x1C, 0x38, 0x7E, 0x1C, 0x38, 0x70, 0x40 }, // lightning
            new byte[] { 0xFF, 0, 0x7E, 0, 0x3C, 0, 0x18, 0x10 }, // tornado
        };

        private static int Level(int setting) => setting == 0 ? 0 : setting == 1 ? 1 : setting == 2 ? 3 : 4;

        // Four bars of heights 2, 4, 6, 8, 2 pixels wide, 1 apart (T358's meter).
        private static void Meter(Span<byte> canvas, int width, int x, int y, int value)
        {
            for (int b = 0; b < 4; b++)
            {
                int h = 2 * (b + 1);
                for (int r = 8 - h; r < 8; r++) canvas.Slice((y + r) * width + x + 3 * b, 2).Fill(b < value ? MeterOn : MeterOff);
            }
        }

        // Direction of the force on the field, 04:B492 (ClassicWind.Update).
        // Our own 8 x 8 arrows.
        private static readonly Dictionary<int, byte[]> Arrows = new Dictionary<int, byte[]>
        {
            [0x00] = new byte[] { 0x18, 0x3C, 0x7E, 0x18, 0x18, 0x18, 0x18, 0 },
            [0x80] = new byte[] { 0, 0x18, 0x18, 0x18, 0x18, 0x7E, 0x3C, 0x18 },
            [0x40] = new byte[] { 0x00, 0x08, 0x0C, 0xFE, 0xFE, 0x0C, 0x08, 0x00 },
            [0xC0] = new byte[] { 0x00, 0x10, 0x30, 0x7F, 0x7F, 0x30, 0x10, 0x00 },
            [0x20] = new byte[] { 0x00, 0x1E, 0x06, 0x0A, 0x12, 0x20, 0x40, 0x00 },
            [0x60] = new byte[] { 0x00, 0x40, 0x20, 0x12, 0x0A, 0x06, 0x1E, 0x00 },
            [0xA0] = new byte[] { 0x00, 0x78, 0x60, 0x50, 0x48, 0x04, 0x02, 0x00 },
            [0xE0] = new byte[] { 0x00, 0x02, 0x04, 0x48, 0x50, 0x60, 0x78, 0x00 },
        };

        private static void Arrow(Span<byte> canvas, int width, int x, int y, byte direction)
        {
            Glyph(canvas, width, x, y, Arrows[direction & 0xE0], Accent);
        }

        private readonly byte[]?[] _ascii = new byte[128][];

        private byte[] AsciiGlyph(char c)
        {
            if (c >= 128) throw new ArgumentOutOfRangeException(nameof(c));
            return _ascii[c] ??= _glyph(c.ToString()) ?? new byte[8];
        }

        private void Draw(Span<byte> canvas, int width, int x, int y, string text, byte colour)
        {
            bool ascii = true;
            foreach (char c in text) ascii &= c < 128;
            if (ascii)                                                          // no text elements to split: no allocation a frame
            {
                for (int i = 0; i < text.Length; i++, x += 8) Glyph(canvas, width, x, y, AsciiGlyph(text[i]), colour);
                return;
            }
            TextElementEnumerator e = StringInfo.GetTextElementEnumerator(text);
            while (e.MoveNext())
            {
                string c = e.GetTextElement();
                if (!_glyphs.TryGetValue(c, out byte[]? g)) _glyphs[c] = g = _glyph(c) ?? new byte[8];
                Glyph(canvas, width, x, y, g, colour);
                x += 8;
            }
        }

        private static void Glyph(Span<byte> canvas, int width, int x, int y, ReadOnlySpan<byte> rows, byte colour)
        {
            int height = canvas.Length / width;
            for (int r = 0; r < 8 && r < rows.Length; r++)
            {
                if (y + r < 0 || y + r >= height) continue;
                for (int c = 0; c < 8; c++)
                    if ((rows[r] >> (7 - c) & 1) != 0 && x + c >= 0 && x + c < width) canvas[(y + r) * width + x + c] = colour;
            }
        }

        private static void Box(Span<byte> canvas, int width, int x, int y, int w, int h)
        {
            canvas.Slice(y * width + x, w).Fill(Frame);
            canvas.Slice((y + h - 1) * width + x, w).Fill(Frame);
            for (int r = y; r < y + h; r++) { canvas[r * width + x] = Frame; canvas[r * width + x + w - 1] = Frame; }
        }

        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
