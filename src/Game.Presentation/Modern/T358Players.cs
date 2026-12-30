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
        private const int Ball = Objects;
        private int _ballFrame = -1;
        private readonly int[] _key = new int[Objects + 1], _step = new int[Objects + 1], _timer = new int[Objects + 1];
        private ScriptState[]? _history;
        private int _nextNetworkStep = -1;

        private sealed class ScriptState
        {
            public int Number;
            public readonly int[] Keys = new int[Objects + 1], Steps = new int[Objects + 1], Timers = new int[Objects + 1];
        }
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

        /// <summary>Remember the shadow interpreter before a predicted step. Restore it once
        /// at the start of a rollback, then rebuild the following states from the corrected run.</summary>
        public void BeginNetworkStep(int step)
        {
            if (step < 0)
            {
                // A server snapshot has no local step until the next tap sync.
                if (_nextNetworkStep >= 0) Array.Fill(_key, -1);
                _history = null;
                _nextNetworkStep = -1;
                return;
            }

            const int capacity = 32; // covers the 16-step prediction window
            var history = _history ??= new ScriptState[capacity];
            int i = step % capacity;
            if (_nextNetworkStep >= 0 && step != _nextNetworkStep)
            {
                if (step < _nextNetworkStep && history[i] is { } before && before.Number == step)
                {
                    before.Keys.CopyTo(_key, 0);
                    before.Steps.CopyTo(_step, 0);
                    before.Timers.CopyTo(_timer, 0);
                }
                else
                {
                    // A discontinuity beyond local history. Restart the affected scripts.
                    Array.Fill(_key, -1);
                    Array.Clear(history, 0, capacity);
                }
            }
            var saved = history[i] ??= new ScriptState();
            saved.Number = step;
            _key.CopyTo(saved.Keys, 0);
            _step.CopyTo(saved.Steps, 0);
            _timer.CopyTo(saved.Timers, 0);
            _nextNetworkStep = step + 1;
        }

        /// <summary>Advances the frames and the colours but the kit's; once per frame, before the parts are built.</summary>
        public void Update(Span<byte> ram, ClassicPrgRom rom, PpuState ppu, ClassicStepState? stepState = null)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (ppu is null) throw new ArgumentNullException(nameof(ppu));
            // Only the match screen in play, where the field view is drawn (ClassicPresentation.RenderField): the score sub-screens
            // ($59 = 5 after a goal, >= 8) animate the players with other tables, so $0459 is not an index of the player table there.
            if (!InPlay(ram)) { _key[Ball] = _ballFrame = -1; return; }
            SelectFrames(ram, rom, stepState, stepState?.FieldPaused(ram) != true);
            UpdateColours(ram);
        }

        // Evaluate the newly computed pose without advancing script history a second time.
        internal void Preview(Span<byte> ram, ClassicPrgRom rom, ClassicStepState stepState) =>
            SelectFrames(ram, rom, stepState, false);

        private void SelectFrames(Span<byte> ram, ClassicPrgRom rom, ClassicStepState? stepState, bool advance)
        {
            SelectBall(ram, stepState, advance);
            for (int x = 0; x < Objects; x++)
            {
                _poses[x] = stepState?.Moves.Frame(stepState.Teams, x);
                if (_poses[x] != null && stepState != null) _phaseSteps[x] = stepState.Moves.PhaseStep(stepState.Teams, x);
                var player = new ClassicImageReader(ram).Slot(x);
                int index = player.Movement, direction = player.AnimationDirection;
                int key = (index & 0x7F) << 8 | direction;
                int script = _image.PlayerScript(index, direction);
                if (Same(ram, rom, index, direction, script))
                {
                    _frame[x] = _image.FrameAt(script, player.AnimationFrame);
                    if (advance) _key[x] = -1;
                    continue;
                }

                int step = _key[x] == key ? _step[x] : 0;
                int timer = _key[x] == key ? _timer[x] : 0;
                _frame[x] = _image.Tick(script, ref step, ref timer);
                if (advance) { _key[x] = key; _step[x] = step; _timer[x] = timer; }
            }
        }

        // Object 12 has its own script bank and full-byte frame numbers. Keep the visual
        // cursor alongside the player cursors so rollback and smooth previews use one tick.
        private void SelectBall(ReadOnlySpan<byte> ram, ClassicStepState? state, bool advance)
        {
            var cpu = new ClassicImageReader(ram);
            int id = cpu.SpecialShot & 0x7F;
            if (state?.Rules?.ShotRule != ShotRule.Hack || cpu.Ball.Movement != 0x85 || (cpu.MatchFlags & 0x40) != 0 ||
                id == 0 || id == 0x2D || id > 0x30 || !_image.HasSuperShots)
            {
                _ballFrame = -1;
                if (advance) _key[Ball] = -1;
                return;
            }

            // NextSuper writes an uninitialised link after drawing this step. Keep the
            // outgoing picture until the new shot has actually entered its handler.
            bool pending = cpu.SpecialShot < 0x80 && _key[Ball] > 0;
            if (pending) id = _key[Ball];
            int step = _key[Ball] == id ? _step[Ball] : 0;
            int timer = _key[Ball] == id ? _timer[Ball] : 0;
            _ballFrame = _image.Tick(_image.BallScript(id), ref step, ref timer);
            if (advance) { _key[Ball] = id; _step[Ball] = step; _timer[Ball] = timer; }
        }

        internal bool EmitBall(ReadOnlySpan<byte> ram, int x, int lifted, int limit, int flag, List<SpritePart> parts, bool full)
        {
            var cpu = new ClassicImageReader(ram);
            int m = _ballFrame;
            if (m < 0)
            {
                // 0C:9609 in T358 leaves the roll frame alone. The Japanese timer
                // overwrites it with 7, even on the tick which consumes the charge.
                // Recover the roll cursor (0C:9642) without touching simulation RAM.
                int frame = cpu.Ball.Animation & 0x7F;
                if ((cpu.Ball.Movement & 0x7F) == 5 || (cpu.ElectricTimer == 0 && frame != 7) ||
                    frame > 7 || !_image.HasSuperShots) return false;
                m = frame == 7 ? cpu.Ball.AnimationFrame & 3 : frame;
            }
            if (!_image.ObjectFrame(T358SpriteImage.BallType, m, _pieces)) return false;
            bool alternate = cpu.ElectricTimer != 0 && (cpu.Frame & 1) != 0;
            _image.BallColours(m, cpu.WetTimer, alternate, _palettes.Row(0).Slice(36));
            bool mirror = (cpu.Ball.Facing & 0x80) == 0;
            foreach (T358Piece piece in _pieces)
            {
                if (limit != 0xFF && (byte)piece.Dy >= limit) continue;
                int y = full ? lifted + piece.Dy : (lifted + piece.Dy) & 255;
                if (!full && y >= new ClassicImageReader(ram).FixedHudLine) continue;
                int dx = mirror ? -piece.Dx - 8 : piece.Dx;
                int attributes = (piece.Attributes ^ (mirror ? 0x40 : 0)) | flag;
                parts.Add(SpritePart.T358(x + dx, y, _image.BallTile(m, piece.Tile, alternate), (byte)(attributes & 0xE0), 0));
            }
            return true;
        }

        private void UpdateColours(Span<byte> ram)
        {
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

        // Slots 12-15 by object & 3 (1A:$8000). EmitBall replaces row zero's defaults with $1F-$22.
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
                if (!full && y >= new ClassicImageReader(ram).FixedHudLine) continue;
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
                if (!full && !stadium && y >= new ClassicImageReader(ram).FixedHudLine) continue;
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

        // The draw before a shootout uses the same $0C walk as half time (ClassicScoreScreenMotion.Prepare).
        internal static bool HasStadiumFigures(int sub) => sub == 5 || sub == 8 || sub == 0x0C;

        /// <summary>
        /// E22.d: the T358 player frame of the original's figure <paramref name="o"/> on a stadium sub-screen in its
        /// <paramref name="frame"/>-th frame (1 = the first), or -1 for none. Score screens 00/05 and 00/08 (sprite set 4): the hack's own
        /// cycles, from frame 7. T358 leaves every victory figure hidden.
        /// </summary>
        public static int StadiumFrame(ReadOnlySpan<byte> ram, int o, int frame)
        {
            var cpu = new ClassicImageReader(ram);
            int animation = cpu.Slot(o).Animation, set = cpu.Slot(o).SpriteSet, sub = cpu.Subscreen;
            if (cpu.Screen != 0 || animation == 0x7F) return -1;
            if (set == 4 && HasStadiumFigures(sub))
            {
                if (frame < 7) return -1;
                return (sub == 5 ? GoalCycle : HalfTimeCycle)[(frame - 7) / 9 % 4];
            }
            return -1;
        }

        /// <summary>05:B460 uses the scorer's slot ($0796) with the motion of the scoring
        /// side. On an own goal the side's first player takes over. The original's second
        /// object is hidden. Victory has no player objects in T358 (05:B59F).</summary>
        public bool EmitStadium(Span<byte> ram, int frame, List<SpritePart> parts, int scorer = -1)
        {
            if (parts is null) throw new ArgumentNullException(nameof(parts));
            var cpu = new ClassicImageReader(ram);
            if (!HasStadiumFigures(cpu.Subscreen)) return false;
            int camera = cpu.Camera.ProjectionX;
            Span<byte> character = stackalloc byte[15];
            int o = (cpu.Team(0).SideFlags & 1) != 0 ? 0 : 1;
            int m = StadiumFrame(ram, o, frame);
            if (m < 0 || !_image.PlayerFrame(m, _pieces)) return false;
            int side = o;
            int slot = cpu.Subscreen == 5 && (uint)scorer < Objects && (scorer & 1) == side ? scorer : side;
            bool keeper = slot >= 10;
            (int team, int c) = Who(ram, side, slot);
            _image.CharacterColours(team, c, character);
            character.CopyTo(_palettes.Row(slot).Slice(21));
            var figure = cpu.Slot(o);
            int x = figure.X - camera, lifted = figure.LiftedY;
            bool mirrored = (figure.Facing & 0x80) == 0;
            int flip = mirrored ? 0x40 : 0;
            var painted = _image.PaintedFrame(team, c, m, keeper);
            if (!painted.IsEmpty)
            {
                EmitCell(painted, ram, slot, x, lifted, 0xFF, flip, mirrored ? 0 : 128, parts, false, stadium: true);
                return true;
            }
            for (int k = 0; k < _pieces.Count; k++)
            {
                T358Piece p = _pieces[k];
                int y = ((byte)p.Dy + lifted) & 0xFF;
                int dx = (byte)p.Dx;
                if (mirrored) dx = ((dx ^ 0xFF) - 7) & 0xFF;
                int sdx = dx >= 0x80 ? dx - 0x100 : dx;
                int row = (p.Attributes & 0x0F) != 0 ? p.Attributes & 0x0F : slot;
                parts.Add(SpritePart.T358(x + sdx, y, _image.PlayerTile(team, c, m, p.Tile, keeper), (byte)((p.Attributes ^ flip) & 0xE0), (byte)row));
            }
            return true;
        }

        /// <summary>Colour slot of a pixel of a T358 part.</summary>
        public int Pixel(int tile, int row, int column) => _image.Pixel(tile, row, column);

        private readonly int[] _artTeams = { -1, -1 };

        /// <summary>E7.u: draws RAM side <paramref name="side"/>'s players with the image's team <paramref name="team"/> (a mod team's own
        /// art, <see cref="T358SpriteImage.AddArt"/>) instead of the engine team; -1 back to the engine team.</summary>
        public void SetArtTeam(int side, int team) => _artTeams[side & 1] = team;

        private (int Team, int Character) Who(ReadOnlySpan<byte> ram, int side, int slot)
        {
            var cpu = new ClassicImageReader(ram);
            (int team, int c) = Teams.FromEngine(cpu.Team(side).Identity, cpu.Roster(slot) % 12);
            return (_artTeams[side] >= 0 ? _artTeams[side] : team, c);
        }

        // 0C:$9D29
        // Same shape: equal command bytes (durations, effects, ends) step by step and equal FC targets; the frame values may differ.
        /// <summary>The match screen in play: $58 = 0, $59 neither 5 nor 8 and above.</summary>
        public static bool InPlay(ReadOnlySpan<byte> ram)
        {
            var image = new ClassicMatchState(ram);
            return image.Screen == 0 && image.Subscreen != 5 && image.Subscreen < 8;
        }

        private bool Same(Span<byte> ram, ClassicPrgRom rom, int index, int direction, int script)
        {
            int key = (index & 0x7F) << 8 | direction;
            if (_sameShape.TryGetValue(key, out bool same)) return same;
            static byte Read(Span<byte> image, ClassicPrgRom source, int address) =>
                ClassicCpuSpace.Read(image, source, address, 6);
            int table = Read(ram, rom, 0xA5C2) | Read(ram, rom, 0xA5C3) << 8;
            // An index or direction outside the original's lists can point anywhere: such a script has no shape to share.
            int entry = Entry(table, index), theirs = -1;
            if (entry >= 0x8000)
            {
                int ptr = Read(ram, rom, entry) | Read(ram, rom, entry + 1) << 8;
                if (ptr >= 0x8000 && Read(ram, rom, ptr) == 0xFD)
                {
                    int at = ptr + 1 + ((direction << 1) & 0xFF);
                    ptr = at >= 0x8000 ? Read(ram, rom, at) | Read(ram, rom, at + 1) << 8 : -1;
                }
                theirs = ptr >= 0x8000 && ptr <= 0xFF00 ? ptr : -1;
            }
            same = false;
            for (int y = 0; y < 256 && theirs >= 0x8000; y += 2)
            {
                byte a = Read(ram, rom, theirs + y), b = _image.Script(script + y);
                if (a != b) break;
                if (a == 0xFC) { same = Read(ram, rom, theirs + y + 1) == _image.Script(script + y + 1); break; }
                if (a == 0 || a == 0xFF || a == 0xFE) { same = true; break; }
            }

            _sameShape[key] = same;
            return same;
        }

        private static int Entry(int table, int index) => table + ((index << 1) & 0xFF);

    }
}
