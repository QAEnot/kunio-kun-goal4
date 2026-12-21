using System;
using System.Collections.Generic;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Ppu;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>
    /// E16.c: draws the players (objects 0-11) of the modern view with the T358 hack's graphics (research/notes/T358-SPRITES.md,
    /// "Frame choice of the players"). The simulation stays the original's; the hack's frame follows from its state:
    /// <list type="bullet">
    /// <item>The hack runs the original's animation interpreter on its own script table 1C:$8200 with the same index $0459,X and
    /// direction $046C,X. Where a script has the original's shape (same commands and durations, 100 of them) the frame is the hack's
    /// value at the original's step $94,X. Elsewhere a shadow interpreter with its own step and timer runs the hack's script from
    /// the frame the index or direction changes.</item>
    /// <item>Mirroring: $04A3,X bit 7 as 0C:$9D29 copies it to $7B70, or towards the ball in the case it handles.</item>
    /// <item>Pieces: 8 × 8, 16 colours; offsets and the cuts of the OAM builder 08:$8031 (the original's 04:8031).</item>
    /// <item>Colours: object o's row is <see cref="FirstColour"/> + 16 o of <see cref="Palettes"/>. Slots 1, 2 and 12-15 are the hack's
    /// stage colours, 7-11 the character's own (written here); the kit slots 3-6 come from the team's kit (<see cref="SpritePalettes"/>,
    /// E16.a; by default the original's kit colour of the object, developer 2026-12-02).</item>
    /// </list>
    /// </summary>
    public sealed class T358Players
    {
        /// <summary>The first colour index of the rows (indices below are the NES colours).</summary>
        public const int FirstColour = SpritePalettes.FirstColour, Objects = SpritePalettes.Objects;

        private readonly T358SpriteImage _image;
        private readonly SpritePalettes _palettes;
        private readonly Dictionary<int, bool> _sameShape = new Dictionary<int, bool>();
        private readonly int[] _key = new int[Objects], _step = new int[Objects], _timer = new int[Objects];
        private readonly byte[] _frame = new byte[Objects];
        private readonly SkillPhase?[] _poses = new SkillPhase?[Objects];
        private readonly int[] _phaseSteps = new int[Objects];
        private readonly List<T358Piece> _pieces = new List<T358Piece>();

        /// <param name="image">The pack's sprite image.</param>
        /// <param name="systemPalette">The 64 NES colours (192 bytes RGB), for the kit slots.</param>
        public T358Players(T358SpriteImage image, byte[] systemPalette) : this(image, new SpritePalettes(systemPalette))
        {
        }

        /// <summary>Career and previews without a kit selection use the two default side colours.</summary>
        public static T358Players WithDefaultKits(T358SpriteImage image, byte[] systemPalette) =>
            new T358Players(image, new SpritePalettes(systemPalette)
            {
                Match = KitPick.ToMatchKits(image, KitPick.Default(0), KitPick.Default(1))
            });

        /// <param name="image">The pack's sprite image.</param>
        /// <param name="palettes">The colour table the rows are written to (its kits give slots 3-6).</param>
        public T358Players(T358SpriteImage image, SpritePalettes palettes)
        {
            _image = image ?? throw new ArgumentNullException(nameof(image));
            _palettes = palettes ?? throw new ArgumentNullException(nameof(palettes));
            Array.Fill(_key, -1);
        }

        /// <summary>The colour table of the rows.</summary>
        public SpritePalettes Palettes => _palettes;

        /// <summary>RGB of the colour indices <see cref="FirstColour"/>-255 (3 bytes each): slots 3-6 valid after
        /// <see cref="SpritePalettes.Update"/>, the others after <see cref="Update"/>.</summary>
        public ReadOnlySpan<byte> Colours => _palettes.Colours;

        /// <summary>The hack's frame of player <paramref name="o"/> after the last <see cref="Update"/>.</summary>
        public byte Frame(int o) => _frame[o];

        /// <summary>Advances the frames and the colours but the kit's; once per frame, before the parts are built.</summary>
        public void Update(Span<byte> ram, ClassicPrgRom rom, PpuState ppu, ClassicStepState? stepState = null)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (ppu is null) throw new ArgumentNullException(nameof(ppu));
            // Only the match screen in play, where the field view is drawn (ClassicPresentation.RenderField): the score sub-screens
            // ($59 = 5 after a goal, >= 8) animate the players with other tables, so $0459 is not an index of the player table there.
            if (!InPlay(ram)) return;
            for (int x = 0; x < Objects; x++)
            {
                _poses[x] = stepState?.Moves.Frame(stepState.Teams, x);
                if (_poses[x] != null && stepState != null) _phaseSteps[x] = stepState.Moves.PhaseStep(stepState.Teams, x);
                int index = ram[0x459 + x], direction = ram[0x46C + x];
                int key = (index & 0x7F) << 8 | direction;
                int script = _image.PlayerScript(index, direction);
                if (Same(ram, rom, index, direction, script))
                {
                    _frame[x] = _image.FrameAt(script, ram[0x94 + x]);
                    _key[x] = -1;
                    continue;
                }

                if (_key[x] != key) { _key[x] = key; _step[x] = _timer[x] = 0; }
                _frame[x] = _image.Tick(script, ref _step[x], ref _timer[x]);
            }

            Span<byte> one = stackalloc byte[3];
            Span<byte> character = stackalloc byte[15];
            for (int o = 0; o < Objects; o++)
            {
                Span<byte> row = _palettes.Row(o);
                Stage(0x31, row.Slice(3), one);
                Stage(0x32, row.Slice(6), one);
                // Slots 3-6 (shirt and shorts, light and dark): SpritePalettes.Update, from the kit.
                (int team, int c) = Who(ram, o & 1, o);
                _image.CharacterColours(team, c, character);
                character.CopyTo(row.Slice(21));
                ReadOnlySpan<byte> shared = Shared[o & 3];
                for (int k = 0; k < 4; k++) Stage(shared[k], row.Slice(36 + 3 * k), one);
            }
        }

        // Slots 12-15 by object & 3 (1A:$8000): $1F-$22 follow the ball frame in the hack; the stage colours $23-$26 stand in for them.
        private static readonly byte[][] Shared =
        {
            new byte[] { 0x23, 0x24, 0x25, 0x26 }, new byte[] { 0x23, 0x24, 0x25, 0x26 },
            new byte[] { 0x27, 0x28, 0x29, 0x2A }, new byte[] { 0x2B, 0x2C, 0x2E, 0x2F },
        };

        private void Stage(byte value, Span<byte> rgb, Span<byte> one)
        {
            if (!_image.StageColour(value, one)) one.Clear();
            one.CopyTo(rgb);
        }

        /// <summary>Adds the pieces of player <paramref name="o"/> as 04:8031 places the original's: X relative to the camera copy,
        /// Y the OAM Y byte, cut at <paramref name="limit"/> and the HUD line $56.</summary>
        public void Emit(Span<byte> ram, int o, int x, int lifted, int limit, int flag, List<SpritePart> parts) =>
            Emit(ram, o, x, lifted, limit, flag, parts, false);

        /// <summary>As above; <paramref name="full"/> (E19.d): <paramref name="lifted"/> is a 16-bit Y relative to the camera's top and
        /// nothing is cut at the HUD line.</summary>
        public void Emit(Span<byte> ram, int o, int x, int lifted, int limit, int flag, List<SpritePart> parts, bool full)
        {
            byte m = _frame[o];
            int facing = T358SpriteImage.Facing(ram, o);
            int flip = (((facing & 0x80) ^ 0x80) >> 1) | flag;
            if (_poses[o] is { } phase)
            {
                if (phase.Effect != SkillEffect.None)
                    EmitCell(SkillEffects.Frame(phase.Effect, _phaseSteps[o]), ram, o, x, lifted, limit, flip, facing, parts, full);
                if (!phase.Pixels.IsEmpty)
                {
                    EmitCell(phase.Image, ram, o, x, lifted, limit, flip, facing, parts, full);
                    return;
                }
                if (phase.Pose >= 0 && _image.PlayerFrame(phase.Pose, _pieces) && _pieces.Count > 0) m = (byte)phase.Pose;
            }
            if (!_image.PlayerFrame(m, _pieces)) return;
            (int team, int character) = Who(ram, o & 1, o);
            bool keeper = o >= 10;
            var painted = _image.PaintedFrame(team, character, m, keeper);
            if (!painted.IsEmpty)
            {
                EmitCell(painted, ram, o, x, lifted, limit, flip, facing, parts, full);
                return;
            }
            for (int k = 0; k < _pieces.Count; k++)
            {
                T358Piece p = _pieces[k];
                int dy = (byte)p.Dy;
                if (limit != 0xFF && dy >= limit) continue;
                int y = full ? lifted + (sbyte)dy : (dy + lifted) & 0xFF;
                if (!full && y >= ram[0x56]) continue;
                int dx = (byte)p.Dx;
                if ((facing & 0x80) == 0) dx = ((dx ^ 0xFF) - 7) & 0xFF;
                int sdx = dx >= 0x80 ? dx - 0x100 : dx;
                int attribute = p.Attributes ^ flip;
                int row = (p.Attributes & 0x0F) != 0 ? p.Attributes & 0x0F : o;
                parts.Add(SpritePart.T358(x + sdx, y, _image.PlayerTile(team, character, m, p.Tile, keeper), (byte)(attribute & 0xE0), (byte)row));
            }
        }

        private static void EmitCell(ReadOnlyMemory<byte> image, Span<byte> ram, int o, int x, int lifted, int limit,
            int flip, int facing, List<SpritePart> parts, bool full, bool stadium = false)
        {
            for (int cy = 0; cy < SkillPhase.Height; cy += 8)
            {
                int dy = cy - SkillPhase.AnchorY;
                if (limit != 0xFF && (byte)dy >= limit) continue;
                int y = full ? lifted + dy : (dy + lifted) & 255;
                if (!full && !stadium && y >= ram[0x56]) continue;
                for (int cx = 0; cx < SkillPhase.Width; cx += 8)
                {
                    int start = cy * SkillPhase.Width + cx;
                    int row = 0;
                    while (row < 8 && BitConverter.ToUInt64(image.Span.Slice(start + row * SkillPhase.Width, 8)) == 0) row++;
                    if (row == 8) continue;
                    int dx = cx - SkillPhase.AnchorX;
                    if ((facing & 128) == 0) dx = -dx - 8;
                    parts.Add(new SpritePart(x + dx, y, start, (byte)flip, (byte)o, image));
                }
            }
        }

        // E22.d: the hack's figure on the score screens (T358Machine, frame by frame from the sub-screen's frame 7): four frames of 9.
        private static readonly byte[] GoalCycle = { 0xE1, 0xEC, 0xE2, 0xEC }, HalfTimeCycle = { 0xEE, 0xEF, 0xEC, 0xED };

        /// <summary>
        /// E22.d: the T358 player frame of the original's figure <paramref name="o"/> on a stadium sub-screen in its
        /// <paramref name="frame"/>-th frame (1 = the first), or -1 for none. Score screens 00/05 and 00/08 (sprite set 4): the hack's own
        /// cycles, from frame 7. Victory 00/0A (set 7): the original's pose (animation $74 & $7F) as a T358 frame: 1 standing → $E0, 3 in
        /// the air → $E1, 4 / 5 cheering → $E3 / $EC (chosen from the sheets and the E22.b captures; a hypothesis).
        /// </summary>
        public static int StadiumFrame(ReadOnlySpan<byte> ram, int o, int frame)
        {
            int animation = ram[0x74 + o], set = ram[0x61 + o], sub = ram[0x59];
            if (ram[0x58] != 0 || animation == 0x7F) return -1;
            if (set == 4 && (sub == 5 || sub == 8))
            {
                if (frame < 7) return -1;
                return (sub == 5 ? GoalCycle : HalfTimeCycle)[(frame - 7) / 9 % 4];
            }
            if (set != 7 || sub != 0x0A) return -1;
            switch (animation & 0x7F)
            {
                case 3: return 0xE1;
                case 4: return 0xE3;
                case 5: return 0xEC;
                default: return 0xE0;
            }
        }

        /// <summary>
        /// E22.d: the figures of the stadium sub-screens (objects 0-3, <see cref="StadiumFrame"/>) as T358 parts at their OAM position
        /// (X relative to the camera $F0, Y the OAM Y byte $03C2), facing by animation bit 7 as the original's builder. The character: on
        /// the score screens the object's own ($052C side, $0532), on the victory screen the winners' ($001F) slot 0 for object 1 and
        /// slot 1 for object 3 (a hypothesis). Writes the character's colours (slots 7-11) into the row the parts use. Returns whether a
        /// figure was emitted.
        /// </summary>
        public bool EmitStadium(Span<byte> ram, int frame, List<SpritePart> parts)
        {
            if (parts is null) throw new ArgumentNullException(nameof(parts));
            bool any = false;
            int camera = ram[0xF0] | ram[0xF1] << 8;
            Span<byte> character = stackalloc byte[15];
            for (int o = 0; o < 4; o++)
            {
                int m = StadiumFrame(ram, o, frame);
                if (m < 0 || !_image.PlayerFrame(m, _pieces)) continue;
                int side = o & 1, slot = o;
                if (ram[0x59] == 0x0A)
                {
                    side = ram[0x1F] & 1;
                    slot = side + (o >> 1) * 2;
                }
                (int team, int c) = Who(ram, side, slot);
                _image.CharacterColours(team, c, character);
                character.CopyTo(_palettes.Row(slot).Slice(21));
                int x = (ram[0x314 + o] | ram[0x327 + o] << 8) - camera, lifted = ram[0x3C2 + o];
                bool mirrored = ram[0x74 + o] < 0x80;
                int flip = mirrored ? 0x40 : 0;
                var painted = _image.PaintedFrame(team, c, m, false);
                if (!painted.IsEmpty)
                {
                    EmitCell(painted, ram, slot, x, lifted, 0xFF, flip, mirrored ? 0 : 128, parts, false, stadium: true);
                    any = true;
                    continue;
                }
                for (int k = 0; k < _pieces.Count; k++)
                {
                    T358Piece p = _pieces[k];
                    int y = ((byte)p.Dy + lifted) & 0xFF;
                    int dx = (byte)p.Dx;
                    if (mirrored) dx = ((dx ^ 0xFF) - 7) & 0xFF;
                    int sdx = dx >= 0x80 ? dx - 0x100 : dx;
                    int row = (p.Attributes & 0x0F) != 0 ? p.Attributes & 0x0F : slot;
                    parts.Add(SpritePart.T358(x + sdx, y, _image.PlayerTile(team, c, m, p.Tile, false), (byte)((p.Attributes ^ flip) & 0xE0), (byte)row));
                }
                any = true;
            }
            return any;
        }

        /// <summary>Colour slot of a pixel of a T358 part.</summary>
        public int Pixel(int tile, int row, int column) => _image.Pixel(tile, row, column);

        private readonly int[] _artTeams = { -1, -1 };

        /// <summary>E7.u: draws RAM side <paramref name="side"/>'s players with the image's team <paramref name="team"/> (a mod team's own
        /// art, <see cref="T358SpriteImage.AddArt"/>) instead of the engine team; -1 back to the engine team.</summary>
        public void SetArtTeam(int side, int team) => _artTeams[side & 1] = team;

        private (int Team, int Character) Who(ReadOnlySpan<byte> ram, int side, int slot)
        {
            (int team, int c) = Teams.FromEngine(ram[0x52C + side], ram[0x532 + slot] % 12);
            return (_artTeams[side] >= 0 ? _artTeams[side] : team, c);
        }

        // 0C:$9D29
        // Same shape: equal command bytes (durations, effects, ends) step by step and equal FC targets; the frame values may differ.
        /// <summary>The match screen in play: $58 = 0, $59 neither 5 nor 8 and above.</summary>
        public static bool InPlay(ReadOnlySpan<byte> ram) => ram[0x58] == 0 && ram[0x59] != 5 && ram[0x59] < 8;

        private bool Same(Span<byte> ram, ClassicPrgRom rom, int index, int direction, int script)
        {
            int key = (index & 0x7F) << 8 | direction;
            if (_sameShape.TryGetValue(key, out bool same)) return same;
            byte[] copy = ram.Slice(0, 0x800).ToArray();
            Func<int, byte> original = a => ClassicCpuSpace.Read(copy, rom, a, 6);
            int table = original(0xA5C2) | original(0xA5C3) << 8;
            // An index or direction outside the original's lists can point anywhere: such a script has no shape to share.
            int entry = Entry(table, index), theirs = -1;
            if (entry >= 0x8000)
            {
                int ptr = original(entry) | original(entry + 1) << 8;
                if (ptr >= 0x8000 && original(ptr) == 0xFD)
                {
                    int at = ptr + 1 + ((direction << 1) & 0xFF);
                    ptr = at >= 0x8000 ? original(at) | original(at + 1) << 8 : -1;
                }
                theirs = ptr >= 0x8000 && ptr <= 0xFF00 ? ptr : -1;
            }
            same = false;
            for (int y = 0; y < 256 && theirs >= 0x8000; y += 2)
            {
                byte a = original(theirs + y), b = _image.Script(script + y);
                if (a != b) break;
                if (a == 0xFC) { same = original(theirs + y + 1) == _image.Script(script + y + 1); break; }
                if (a == 0 || a == 0xFF || a == 0xFE) { same = true; break; }
            }

            _sameShape[key] = same;
            return same;
        }

        private static int Entry(int table, int index) => table + ((index << 1) & 0xFF);

    }
}
