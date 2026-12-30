using System;
using System.Collections.Generic;
using Kunio.Game.Core;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>One sprite part: <see cref="X"/> in screen pixels relative to the camera copy $F0/$F1 (16-bit, signed),
    /// <see cref="Y"/> the OAM Y byte (the part covers lines Y+1..), tile and attributes as in OAM.</summary>
    public readonly struct SpritePart
    {
        public SpritePart(int x, int y, byte tile, byte attributes)
        {
            X = x; Y = y; Tile = tile; Attributes = attributes; Chr = -1; Row = 0; _owner = 0; Image = default;
        }

        /// <summary>E16.a: a part of player object <paramref name="owner"/> (0-11) drawn from the PPU's CHR, coloured by its kit.</summary>
        public SpritePart(int x, int y, byte tile, byte attributes, int owner) : this(x, y, tile, attributes)
        {
            _owner = owner + 1;
        }

        internal readonly ReadOnlyMemory<byte> Image;
        internal SpritePart(int x, int y, int chr, byte attributes, byte row, ReadOnlyMemory<byte> image = default)
        {
            Image = image;
            X = x; Y = y; Tile = 0; Attributes = attributes; Chr = chr; Row = row; _owner = 0;
        }

        private readonly int _owner;

        /// <summary>E16.a: the player object (0-11) whose kit colours this CHR part, or -1.</summary>
        public int Owner => _owner - 1;

        /// <summary>E16.c: an 8 × 8 piece of a T358 player (<see cref="T358Players"/>): <paramref name="chr"/> the tile's offset in the
        /// sprite image, attributes bits 5-7 as in OAM, <paramref name="row"/> the colour row 0-11.</summary>
        public static SpritePart T358(int x, int y, int chr, byte attributes, byte row) => new SpritePart(x, y, chr, attributes, row);

        public int X { get; }
        public int Y { get; }
        public byte Tile { get; }
        public byte Attributes { get; }

        /// <summary>The T358 tile offset, or -1 for a part drawn from the PPU's CHR.</summary>
        public int Chr { get; }

        /// <summary>The colour row of a T358 part.</summary>
        public byte Row { get; }
    }

    /// <summary>
    /// The sprites of every listed object, every frame (E11.c, research/notes/MODERN_VIEW.md §3).
    /// <para>
    /// <see cref="Emit"/> is the per-part logic of 04:8031 (<see cref="Port.ClassicSpriteOam"/>) without its RAM effects.
    /// With <c>classic</c> it reproduces OAM: 8-bit X, parts that wrap across the 0/255 edge dropped, at most 64.
    /// Without it the X is 16-bit and nothing is dropped or limited. Only the vertical cuts of the original stay (the
    /// Z limit $1F and the HUD line $56).
    /// </para>
    /// <para>
    /// <see cref="Build"/> takes the list as 04:B204 left it, before the flicker of 03:BF23 (far $11 reverses or
    /// rotates it on even frames), so the depth order is stable. Under <see cref="ClassicViewRule.Wide"/> the list
    /// already holds every object in the 16:9 view (E11.g).
    /// </para>
    /// <see cref="Render"/> draws the parts over a background with the PPU's priority rules, without the 8-per-line
    /// limit.
    /// </summary>
    public sealed class SpriteLayer
    {
        private readonly List<SpritePart> _parts = new List<SpritePart>();
        private readonly byte[] _list = new byte[0x20];
        private int _listCount = -1;

        /// <summary>The parts of the last <see cref="Build"/>, highest priority first (OAM order).</summary>
        public IReadOnlyList<SpritePart> Parts => _parts;

        private readonly List<SpritePart> _classicParts = new List<SpritePart>();

        /// <summary>E16.c: draws players 0-11 with the T358 hack's graphics (not in the classic parts); null: the original's.</summary>
        public T358Players? Players { get; set; }

        private SpritePalettes? _palettes;

        /// <summary>E16.b: art with more colours for the players' CHR tiles (used while <see cref="Players"/> is null); null: none.</summary>
        public SpriteSheets? Sheets { get; set; }

        /// <summary>E16.a: the players' kit colours (the one set, else <see cref="Players"/>'); null: the PPU's palette.</summary>
        public SpritePalettes? Palettes
        {
            get => _palettes ?? Players?.Palettes;
            set => _palettes = value;
        }

        /// <summary>E19.d: parts get a 16-bit Y relative to the camera copy's top ($F2/$F3, negative above it) and no vertical cuts
        /// (the Z limit of 8089 and the HUD line $56), for views taller than the original's (<see cref="ClassicViewRule.Fill"/>).
        /// Off: the OAM Y byte and the original's cuts.</summary>
        public bool FullHeight { get; set; }

        /// <summary>E25.k: the modern parts leave out the ROM's slot markers (objects $0E-$12 with movement 2-5, 07:CBD6), for
        /// <see cref="FieldNumbers"/>.</summary>
        public bool HideSlotMarkers { get; set; }

        /// <summary>E27.i: the ball art of custom supers; while the ball flies one that has art, its metasprite is left out and
        /// <see cref="BallArt"/> says where the art goes. Null: the original's looks.</summary>
        public OwnBallArt? OwnBallArt { get; set; }

        /// <summary>E27.i: the match's custom supers (<see cref="Kunio.Game.Core.ClassicStepState.CustomSupers"/>), set before
        /// <see cref="Build"/>.</summary>
        public Kunio.Game.Core.Shots.SuperTable? Supers { get; set; }

        /// <summary>E27.i: the ball art of the last <see cref="Build"/> (null: none drawn).</summary>
        public BallArtDraw? BallArt { get; private set; }

        /// <summary>Also emit the classic parts (from the list as far $01 sees it, after the flicker) into
        /// <see cref="ClassicParts"/>, for tests against OAM.</summary>
        public bool BuildClassic { get; set; }

        /// <summary>With <see cref="BuildClassic"/>: 04:8031's parts in emission order (OAM slot 63 first).</summary>
        public IReadOnlyList<SpritePart> ClassicParts => _classicParts;

        /// <summary>Remembers the sprite list before far $11 reorders it.</summary>
        public void SaveList(ReadOnlySpan<byte> ram)
        {
            var image = new ClassicImageReader(ram);
            int count = image.SpriteCount;
            if (count > _list.Length) count = _list.Length;
            for (int i = 0; i < count; i++) _list[i] = image.SpriteList(i);
            _listCount = count;
        }

        // A redraw of the current pose needs the exact pre-flicker order that
        // Build will use. By the first NMI SaveList already holds the next pose.
        internal void CopyBuildList(Span<byte> picture)
        {
            if (_listCount < 0) return;
            var image = new ClassicImage(picture);
            image.SpriteCount = (byte)_listCount;
            for (int i = 0; i < _listCount; i++) image.SpriteList(i) = _list[i];
        }

        /// <summary>Builds the parts from the list saved by <see cref="SaveList"/> in this step (or the current list).</summary>
        public void Build(Span<byte> ram, ClassicPrgRom rom)
        {
            // 8031-8035: paused, the original does not rebuild OAM, so the last sprites stay on screen; the parts are kept likewise.
            var sample = new ClassicMatchState(ram);
            if (sample.PauseFlag) { _listCount = -1; return; }
            _classicParts.Clear();
            if (BuildClassic) Emit(ram, rom, sample.CurrentSpriteList, true, _classicParts);
            ReadOnlySpan<byte> list = _listCount >= 0 ? _list.AsSpan(0, _listCount) : sample.CurrentSpriteList;
            BuildParts(ram, rom, list);
            _listCount = -1;
        }

        // A display-only sample must not consume the saved list for the next far $01.
        internal void DrawMotion(Span<byte> picture, ClassicPrgRom rom) =>
            BuildParts(picture, rom, new ClassicMatchState(picture).CurrentSpriteList);

        private void BuildParts(Span<byte> ram, ClassicPrgRom rom, ReadOnlySpan<byte> list)
        {
            _parts.Clear();
            BallArtDraw? art = null;
            Emit(ram, rom, list, false, _parts, Players, FullHeight, HideSlotMarkers, OwnBallArt, Supers, ref art);
            BallArt = art;
            _parts.Reverse();
        }

        /// <summary>04:8031's parts for <paramref name="list"/>, in emission order (the last OAM slot first).</summary>
        public static void Emit(Span<byte> ram, ClassicPrgRom rom, ReadOnlySpan<byte> list, bool classic, List<SpritePart> parts)
        {
            BallArtDraw? none = null;
            Emit(ram, rom, list, classic, parts, null, false, false, null, null, ref none);
        }

        private const int Ball = 12;

        private static void Emit(Span<byte> ram, ClassicPrgRom rom, ReadOnlySpan<byte> list, bool classic, List<SpritePart> parts, T358Players? players,
            bool full, bool hideMarkers, OwnBallArt? ballArt, Kunio.Game.Core.Shots.SuperTable? supers, ref BallArtDraw? art)
        {
            full &= !classic;
            var image = new ClassicImageReader(ram);
            int cameraY = image.Camera.ProjectionY;
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (parts is null) throw new ArgumentNullException(nameof(parts));
            int camera = image.Camera.ProjectionX;
            for (int i = list.Length - 1; i >= 0; i--)                                 // 8044: from the end
            {
                if (classic && parts.Count >= 64) return;
                int entry = list[i], o = entry & 0x1F;
                var obj = image.Slot(o);
                if (hideMarkers && o >= 0x0E && o <= 0x12 && (obj.Movement & 0x7F) >= 2 && (obj.Movement & 0x7F) <= 5) continue;
                int x = classic ? obj.ScreenX : obj.X - camera;
                int lifted = obj.LiftedY, screenY = obj.ScreenY;
                if (full)
                {
                    // E19.d: the 16-bit values whose low bytes far $14 stored in $03D5/$03C2 (B26E).
                    screenY = (short)((obj.Y + image.SpriteOffsetY - cameraY) & 0xFFFF);
                    lifted = (short)((screenY - obj.Z) & 0xFFFF);
                }
                int flag = 0;
                if (entry >= 0x20)
                {
                    int t = entry & 0xE0;
                    if (t == 0x20)                                                     // 8216: shadow
                    {
                        if (full) { Add(parts, false, x - 4, screenY - 8, 0xA1, 1); continue; }
                        int y = (screenY + 0xF8) & 0xFF;
                        if (y < image.FixedHudLine) Add(parts, classic, x - 4, y, 0xA1, 1);
                        continue;
                    }
                    if (t == 0x40)                                                     // 8240: wide shadow
                    {
                        int y = full ? screenY - 7 : (screenY + 0xF9) & 0xFF;
                        if (!full && y >= image.FixedHudLine) continue;
                        Add(parts, classic, x - 8, y, 0xB7, 0);
                        if (classic && parts.Count >= 64) return;
                        Add(parts, classic, x, y, 0xB7, 0x40);
                        continue;
                    }
                    flag = 0x20;
                    entry &= 0x1F;
                }
                o = entry;
                // E27.i: a custom super's own ball art replaces the metasprite (the look its script wrote, $74+12).
                if (ballArt != null && !classic && o == Ball && ballArt.TryLook(supers, image.SpecialShot & 0x7F, image.Ball.Animation, out RgbPixel[] pixels))
                {
                    art = new BallArtDraw(x, lifted, pixels);
                    continue;
                }
                int d = screenY - lifted;
                int limit = d < 0 && !full ? (((d & 0xFF) - 6) & 0xFF) : 0xFF;         // 8089-8098
                if (!classic && o == Ball && players != null && players.EmitBall(ram, x, lifted, limit, flag, parts, full)) continue;
                int animation = obj.Animation;
                // A modern view with an older pack has no alternate ball bank.
                // Keep the rolling ball visible instead of the legacy flash tile.
                if (!classic && o == Ball && (image.Ball.Movement & 0x7F) != 5 && (animation & 0x7F) == 7)
                    animation = (animation & 0x80) | (image.Ball.AnimationFrame & 3);
                int flip = (((animation & 0x80) ^ 0x80) >> 1) | flag;
                int palette = Read(ram, rom, 0x83BC + o);
                int colour = obj.Face;
                int set = obj.SpriteSet;
                if (players != null && !classic && o < T358Players.Objects && set == 0)
                {
                    players.Emit(ram, o, x, lifted, limit, flag, parts, full);
                    continue;
                }
                if (set == 3)                                                          // 8296: single sprite
                {
                    int frame = animation & 0x7F;
                    Add(parts, classic, x - 4, full ? lifted - 11 : (lifted + 0xF5) & 0xFF, Read(ram, rom, 0x83CE + frame), (byte)((frame & 1) + 1));
                    continue;
                }
                int sets = Word(ram, rom, 0x83D8 + ((set << 1) & 0xFF));
                int data = Word(ram, rom, sets + ((animation & 0x7F) << 1));
                int count = Read(ram, rom, data);
                int tiles = Word(ram, rom, data + 1), attributes = Word(ram, rom, data + 3);
                int offsetsX = Word(ram, rom, data + 5), offsetsY = Word(ram, rom, data + 7);
                for (int k = 0; k != count; k = (k + 1) & 0xFF)                        // 8106-8185
                {
                    int dy = Read(ram, rom, offsetsY + k);
                    if (dy >= limit) continue;
                    int y = full ? lifted + (sbyte)dy : (dy + lifted) & 0xFF;
                    if (!full && y >= image.FixedHudLine) continue;
                    int tile = Read(ram, rom, tiles + k);
                    if (tile < 6)                                                      // 811E-8132: kit colour tiles
                    {
                        bool carry = (colour & 0x80) != 0;
                        int a = ClassicCpuSpace.Adc((colour << 1) & 0xFF, colour, ref carry);
                        carry = (a & 0x80) != 0;
                        a = ClassicCpuSpace.Adc((a << 1) & 0xFF, tile, ref carry);
                        tile = Read(ram, rom, 0x82C6 + a);
                    }
                    int attribute = (Read(ram, rom, attributes + k) ^ flip) | palette;
                    int dx = Read(ram, rom, offsetsX + k);
                    if (animation < 0x80) dx = ((dx ^ 0xFF) - 7) & 0xFF;               // 8151-8154: mirrored
                    int sdx = dx >= 0x80 ? dx - 0x100 : dx;
                    if (classic)
                    {
                        int px = (dx + x) & 0xFF;                                      // 8158-8170: wrap drop
                        if (dx >= 0x80 ? px >= 0x80 && x < 0x80 : px < 0x80 && x >= 0x80) continue;
                    }
                    // E16.a: a player's part in its own sprite palette (04:83BC) takes the kit; a part whose metasprite data names
                    // another palette (keepers have some) keeps the PPU's colours.
                    if (classic || o >= SpritePalettes.Objects || (attribute & 3) != (palette & 3)) Add(parts, classic, x + sdx, y, (byte)tile, (byte)attribute);
                    else parts.Add(new SpritePart(x + sdx, y, (byte)tile, (byte)attribute, o));
                    if (classic && parts.Count >= 64) return;
                }
            }
        }

        private static void Add(List<SpritePart> parts, bool classic, int x, int y, int tile, int attributes) =>
            parts.Add(new SpritePart(classic ? x & 0xFF : x, y, (byte)tile, (byte)attributes));

        /// <summary>
        /// Draws <paramref name="parts"/> (highest priority first) over a <paramref name="width"/> × <paramref name="height"/>
        /// background, part X shifted by <paramref name="offsetX"/>. Per pixel the first opaque part wins; if it is behind
        /// the background (attribute bit 5) an opaque background pixel hides it. No per-line limit. With
        /// <paramref name="hideLeft"/> the leftmost 8 px get no sprites (PPUMASK bit 2 clear).
        /// </summary>
        public static void Render(PpuState ppu, IReadOnlyList<SpritePart> parts, int offsetX, int width, int height,
            Span<byte> colours, ReadOnlySpan<bool> backgroundOpaque, bool hideLeft) =>
            Render(ppu, parts, offsetX, width, height, colours, backgroundOpaque, hideLeft, null, null);

        /// <summary>As above; T358 parts (<see cref="SpritePart.Chr"/>) take their pixels from <paramref name="players"/> and their colour
        /// indices from <see cref="T358Players.FirstColour"/> + 16 × row + slot.</summary>
        public static void Render(PpuState ppu, IReadOnlyList<SpritePart> parts, int offsetX, int width, int height,
            Span<byte> colours, ReadOnlySpan<bool> backgroundOpaque, bool hideLeft, T358Players? players) =>
            Render(ppu, parts, offsetX, width, height, colours, backgroundOpaque, hideLeft, players, players?.Palettes);

        /// <summary>As above; the 2-bit parts of a player (<see cref="SpritePart.Owner"/>) take their colours from
        /// <paramref name="palettes"/> (<see cref="SpritePalettes.ChrColour"/>, E16.a); null: the PPU's palette.</summary>
        public static void Render(PpuState ppu, IReadOnlyList<SpritePart> parts, int offsetX, int width, int height,
            Span<byte> colours, ReadOnlySpan<bool> backgroundOpaque, bool hideLeft, T358Players? players, SpritePalettes? palettes) =>
            Render(ppu, parts, offsetX, width, height, colours, backgroundOpaque, hideLeft, players, palettes, null);

        /// <summary>As above; while <paramref name="players"/> is null, a player's 2-bit part whose CHR tile has art in
        /// <paramref name="sheets"/> is drawn from it, index v in colour <see cref="SpritePalettes.SheetColour"/> (E16.b).</summary>
        public static void Render(PpuState ppu, IReadOnlyList<SpritePart> parts, int offsetX, int width, int height,
            Span<byte> colours, ReadOnlySpan<bool> backgroundOpaque, bool hideLeft, T358Players? players, SpritePalettes? palettes, SpriteSheets? sheets) =>
            Render(ppu, parts, offsetX, 0, width, height, colours, backgroundOpaque, hideLeft, players, palettes, sheets);

        /// <summary>As above, for a view whose top is <paramref name="offsetY"/> lines above the camera's top (E19.d, Fill): part Y + 1 +
        /// <paramref name="offsetY"/> is its first row in the view. With 0 the view's row 0 gets no sprites, as on the PPU.</summary>
        public static void Render(PpuState ppu, IReadOnlyList<SpritePart> parts, int offsetX, int offsetY, int width, int height,
            Span<byte> colours, ReadOnlySpan<bool> backgroundOpaque, bool hideLeft, T358Players? players, SpritePalettes? palettes, SpriteSheets? sheets)
        {
            if (players != null || palettes == null) sheets = null;
            if (ppu is null) throw new ArgumentNullException(nameof(ppu));
            if (parts is null) throw new ArgumentNullException(nameof(parts));
            if (!ppu.SpritesEnabled || !ppu.ShowSprites) return;
            int chrHeight = (ppu.Control & 0x20) != 0 ? 16 : 8;
            // Each bit marks one row in a 32-row strip. Visit parts in OAM order once
            // per strip. An opaque sprite pixel claims its place even behind the pitch.
            const int rows = 32;
            Span<uint> claimed = width <= 1024 ? stackalloc uint[width] : new uint[width];
            int firstX = hideLeft ? 8 : 0;
            for (int firstY = offsetY == 0 ? 1 : 0; firstY < height; firstY += rows)
            {
                claimed.Clear();
                int endY = firstY + rows < height ? firstY + rows : height;
                for (int i = 0; i < parts.Count; i++)
                {
                    SpritePart p = parts[i];
                    int top = p.Y + 1 + offsetY;
                    int partHeight = p.Chr >= 0 ? 8 : chrHeight;
                    if (top >= endY || top + partHeight <= firstY) continue;
                    int left = p.X + offsetX;
                    if (left >= width || left + 8 <= firstX || (p.Chr >= 0 && players == null)) continue;
                    int startX = left < firstX ? firstX : left, endX = left + 8 < width ? left + 8 : width;
                    bool flip = (p.Attributes & 0x40) != 0, behind = (p.Attributes & 0x20) != 0;
                    int bottom = top + partHeight < endY ? top + partHeight : endY;
                    for (int y = top < firstY ? firstY : top; y < bottom; y++)
                    {
                        int r = y - top;
                        if ((p.Attributes & 0x80) != 0) r = partHeight - 1 - r;
                        ReadOnlySpan<byte> sheet = ReadPatternRow(ppu, p, r, sheets, out int low, out int high);
                        uint bit = 1u << (y - firstY);
                        for (int x = startX; x < endX; x++)
                        {
                            if ((claimed[x] & bit) != 0) continue;
                            int col = flip ? 7 - (x - left) : x - left;
                            int colour;
                            if (p.Chr >= 0)
                            {
                                int slot = p.Image.IsEmpty ? players!.Pixel(p.Chr, r, col)
                                    : p.Image.Span[p.Chr + r * Kunio.Game.Core.Flow.SkillPhase.Width + col];
                                if (slot == 0) continue;
                                colour = T358Players.FirstColour + p.Row * 16 + slot;
                            }
                            else if (!sheet.IsEmpty)
                            {
                                int slot = sheet[col];
                                if (slot == 0) continue;
                                colour = SpritePalettes.SheetColour(p.Owner, slot);
                            }
                            else
                            {
                                int shift = 7 - col;
                                int value = ((high >> shift & 1) << 1) | (low >> shift & 1);
                                if (value == 0) continue;
                                colour = palettes != null && p.Owner >= 0
                                    ? palettes.ChrColour(ppu, p.Owner, p.Attributes, value)
                                    : ppu.PaletteColor(0x10 | ((p.Attributes & 3) << 2) | value);
                            }
                            claimed[x] |= bit;
                            int pixel = y * width + x;
                            if (!behind || !backgroundOpaque[pixel]) colours[pixel] = (byte)colour;
                        }
                    }
                }
            }
        }

        // CHR tiles have two bitplanes. A replacement sheet supplies eight direct
        // indices instead. T358 players read their own image in the pixel loop.
        private static ReadOnlySpan<byte> ReadPatternRow(PpuState ppu, in SpritePart part, int row,
            SpriteSheets? sheets, out int low, out int high)
        {
            low = high = 0;
            if (part.Chr >= 0) return default;
            int tile = part.Tile;
            int address = (ppu.Control & 0x20) != 0
                ? ((tile & 1) << 12) | ((tile & 0xFE) << 4) | ((row & 8) << 1) | (row & 7)
                : ((ppu.Control & 0x08) << 9) | (tile << 4) | row;
            if (sheets != null && part.Owner >= 0)
            {
                int offset = ppu.ChrOffset(address);
                if (sheets.TryTile(offset >> 4, out var art)) return art.AsSpan((offset & 7) * 8, 8);
            }
            low = ppu.ReadChr(address);
            high = ppu.ReadChr(address | 8);
            return default;
        }

        private static byte Read(Span<byte> ram, ClassicPrgRom rom, int address) => ClassicCpuSpace.Read(ram, rom, address & 0xFFFF, 4);

        private static int Word(Span<byte> ram, ClassicPrgRom rom, int address) => Read(ram, rom, address) | Read(ram, rom, address + 1) << 8;
    }
}
