using System;
using System.Collections.Generic;
using System.Linq;

namespace Kunio.Game.Core.Sprites
{
    /// <summary>One 8 × 8 piece of a T358 metasprite record: CHR tile, attribute (bit 6 flip X, bit 7 flip Y, low nibble a fixed
    /// colour row or 0), signed offsets from the object position.</summary>
    public readonly struct T358Piece
    {
        public T358Piece(byte tile, byte attributes, sbyte dx, sbyte dy)
        {
            Tile = tile; Attributes = attributes; Dx = dx; Dy = dy;
        }

        public byte Tile { get; }
        public byte Attributes { get; }
        public sbyte Dx { get; }
        public sbyte Dy { get; }
    }

    /// <summary>
    /// E16.c: the player graphics of the T358 hack, from the developer's own T358 ROM (research/notes/T358-SPRITES.md): the PRG banks
    /// of the records, colours and animation scripts and the CHR the players use. Addresses are CPU addresses with the 8 KiB bank
    /// named (20:$8500 = bank $20). Presentation data only; the simulation never reads it.
    /// <para>File: "KT358SP1", PRG bank count (1 byte), per bank its number (1 byte) and 8 KiB; CHR unit count (2 bytes, little
    /// endian), per unit its number (2 bytes, the CHR offset / 2 KiB) and 2 KiB.</para>
    /// </summary>
    public sealed class T358SpriteImage
    {
        public const int Teams = 14, PlayersPerTeam = 6, PrgBank = 0x2000, ChrUnit = 0x800;
        private static readonly byte[] Magic = { (byte)'K', (byte)'T', (byte)'3', (byte)'5', (byte)'8', (byte)'S', (byte)'P', (byte)'1' };

        /// <summary>The PRG banks the image holds: colours ($1A, $1B), scripts ($1C, $1D, $1E), tables ($20), records ($21-$24).</summary>
        public static readonly int[] PrgBanks = { 0x1A, 0x1B, 0x1C, 0x1D, 0x1E, 0x20, 0x21, 0x22, 0x23, 0x24 };

        /// <summary>E14.q: banks an image may hold since then: the type-6 and type-9 records ($28: emblems, flags, vehicles, the monk), the
        /// menu records ($29, $2A, E18.d), the presentation screen's tables ($16, E18.e) and the ball's first records ($25, E18.g). The shot
        /// scripts, remaining ball records and tile banks ($1F, $26-$27, $30-$33) are optional since E42.aa.</summary>
        public static readonly int[] OptionalPrgBanks = { 0x16, 0x1F, 0x25, 0x26, 0x27, 0x28, 0x29, 0x2A, 0x30, 0x31, 0x32, 0x33 };

        /// <summary>E18.d: object types of the hack's menu screens (20:$800F record pointers, 20:$9040 tile uploaders by type).</summary>
        public const int PlayerType = 0, BallType = 1, MenuType = 5, PresentationType = 6, VictoryType = 7, LogoType = 8, MonkType = 9;

        /// <summary>E18.g: the ball frames whose records are in bank $25 (20:$810D: bank $25 below $55, $26 below $AA, else $27); older images
        /// hold only these (the menus' ball is frame 0).</summary>
        public const int MenuBallFrames = 0x55;
        private const int BallBank = 0x25;

        /// <summary>E18.e: the kit bytes the menus use ($07AC/$07AD, set at boot, not by the team): side 0 shirt 0 shorts 0, side 1 shirt
        /// $A shorts 3.</summary>
        public static readonly byte[] MenuKits = { 0x00, 0x3A };

        /// <summary>E18.e: the colour blocks (<see cref="ColourBlock"/>) the screens' code writes to $05AE: the intro's monk (05:$8BA0, 01/03)
        /// and the cheerleader of the music screen (0B:$85AA, 02/8B).</summary>
        public const int MonkBlock = 0x31, CheerleaderBlock = 0x35;

        /// <summary>E18.e: the VS logo of the presentation screen (02/83): background tiles, 6 × 3 cells.</summary>
        public const int VersusWidth = 48, VersusHeight = 24;

        /// <summary>E14.q: a team emblem's size in pixels (7 × 7 pieces).</summary>
        public const int EmblemSize = 56;

        /// <summary>Player scripts: table 1C:$8200 (big-endian pointers), index $0459,X, read with banks $1C/$1D.</summary>
        public const int PlayerScripts = 0x8200;

        private readonly Dictionary<int, byte[]> _prg;
        private readonly Func<int, byte> _chr;
        private readonly Func<int, bool> _hasChr;
        private readonly int _chrMask;

        /// <summary>E7.u: CHR offsets from here name a head tile of a team's own art (<see cref="AddArt"/>), not the image's CHR.</summary>
        public const int ArtBase = 0x40000000;

        private readonly List<(TeamArt Art, int Body)> _art = new List<(TeamArt, int)>();
        private readonly Dictionary<(int Team, int Character, int Frame, bool Keeper), byte[]> _cells =
            new Dictionary<(int, int, int, bool), byte[]>();

        /// <summary>E7.u: the teams the image draws: the 14 classic teams, then the art added with <see cref="AddArt"/>.</summary>
        public int TeamCount => Teams + _art.Count;

        /// <summary>Registers a loaded team's artwork. Unmodified poses use the template's body.</summary>
        public int AddArt(TeamArt art, int classicTeam)
        {
            if (art is null) throw new ArgumentNullException(nameof(art));
            if (classicTeam < 0 || classicTeam >= Teams) throw new ArgumentOutOfRangeException(nameof(classicTeam));
            _art.Add((art, classicTeam));
            return Teams + _art.Count - 1;
        }

        /// <summary>E7.u: removes every added art.</summary>
        public void ClearArt() { _art.Clear(); _cells.Clear(); }

        /// <summary>Precompose only poses with custom paint, once per loaded team and role.</summary>
        public ReadOnlyMemory<byte> PaintedFrame(int team, int character, int frame, bool keeper)
        {
            var art = Art(team);
            if (art == null) return default;
            var key = (team, character, frame, keeper);
            if (_cells.TryGetValue(key, out var cached)) return cached;
            var drawing = art.Drawing(character, frame, keeper);
            if (drawing == null) return default;
            if (drawing.Base == null && !drawing.Layers.Any(l => l.Visible && l.Pixels.Any(s => s != 0)))
            {
                _cells.Add(key, Array.Empty<byte>());
                return default;
            }
            var slots = new PlayerCell(this, art, Classic(team), character, frame, keeper).Index;
            for (int i = 0; i < slots.Length; i++) slots[i] &= 15;
            _cells.Add(key, slots);
            return slots;
        }

        /// <summary>E7.u: the art of team <paramref name="team"/>, null for a classic team.</summary>
        public TeamArt? Art(int team) => team >= Teams && team < TeamCount ? _art[team - Teams].Art : null;

        /// <summary>E7.u: the classic team whose bodies, flags and vehicle team <paramref name="team"/> uses.</summary>
        public int Classic(int team) => team >= Teams && team < TeamCount ? _art[team - Teams].Body : team;

        /// <summary>E7.u: the byte offset in a character's 8 KiB of heads of tile <paramref name="tile"/> (below $80) of player frame
        /// <paramref name="m"/>: half 20:$9700[m] &amp; 2, 2 KiB bank tile / 64, then (tile &amp; 63) × 32 (as <see cref="PlayerTile"/>).</summary>
        public int HeadOffset(int m, byte tile) => ((B20(0x9700 + (m & 0xFF)) & 2) | (tile >> 6 & 1)) * ChrUnit + (tile & 63) * 32;

        /// <summary>E7.u: copies classic team <paramref name="team"/>'s character heads (4 banks of 2 KiB, 8 KiB).</summary>
        public void CopyHeads(int team, int character, Span<byte> heads)
        {
            if (team < 0 || team >= Teams) throw new ArgumentOutOfRangeException(nameof(team));
            int index = team * PlayersPerTeam + character;
            for (int k = 0; k < 4; k++)
            {
                int start = Chr((index / 64 + 2) & 0x0F, ((index & 63) * 4 + k) & 0xFF, 0);
                for (int i = 0; i < ChrUnit; i++) heads[k * ChrUnit + i] = _chr(start + i);
            }
        }

        /// <summary>Colour slot 0-15 of a 32-byte planar tile at <paramref name="tile"/> in <paramref name="bytes"/>.</summary>
        public static int PlanarPixel(byte[] bytes, int tile, int row, int column)
        {
            int bit = 7 - column, a = tile + row;
            return (bytes[a] >> bit & 1) | (bytes[a + 8] >> bit & 1) << 1 | (bytes[a + 16] >> bit & 1) << 2 | (bytes[a + 24] >> bit & 1) << 3;
        }

        private T358SpriteImage(Dictionary<int, byte[]> prg, Func<int, byte> chr, Func<int, bool> hasChr, int chrMask)
        {
            _prg = prg; _chr = chr; _hasChr = hasChr; _chrMask = chrMask;
        }

        /// <summary>Reads an image file; throws <see cref="FormatException"/> for anything <see cref="Build"/> cannot produce.</summary>
        public static T358SpriteImage Parse(ReadOnlySpan<byte> file)
        {
            if (file.Length < Magic.Length + 3 || !file.Slice(0, Magic.Length).SequenceEqual(Magic)) throw new FormatException("Not a T358 sprite image.");
            int at = Magic.Length;
            var prg = new Dictionary<int, byte[]>();
            int banks = file[at++];
            for (int i = 0; i < banks; i++)
            {
                if (file.Length < at + 1 + PrgBank) throw new FormatException("A T358 sprite image is cut short.");
                int bank = file[at++];
                if (prg.ContainsKey(bank)) throw new FormatException($"PRG bank ${bank:X2} twice.");
                prg[bank] = file.Slice(at, PrgBank).ToArray();
                at += PrgBank;
            }

            if (file.Length < at + 2) throw new FormatException("A T358 sprite image is cut short.");
            int units = file[at] | file[at + 1] << 8;
            at += 2;
            var chr = new Dictionary<int, byte[]>();
            for (int i = 0; i < units; i++)
            {
                if (file.Length < at + 2 + ChrUnit) throw new FormatException("A T358 sprite image is cut short.");
                int unit = file[at] | file[at + 1] << 8;
                if (chr.ContainsKey(unit)) throw new FormatException($"CHR unit {unit} twice.");
                chr[unit] = file.Slice(at + 2, ChrUnit).ToArray();
                at += 2 + ChrUnit;
            }

            if (at != file.Length) throw new FormatException("Bytes after the last CHR unit.");
            foreach (int bank in PrgBanks)
                if (!prg.ContainsKey(bank)) throw new FormatException($"PRG bank ${bank:X2} is missing.");
            return new T358SpriteImage(prg, offset => chr.TryGetValue(offset / ChrUnit, out byte[]? u) ? u[offset % ChrUnit] : (byte)0,
                offset => chr.ContainsKey(offset / ChrUnit), -1);
        }

        /// <summary>Builds the image file from a T358 ROM's PRG (2 MiB) and CHR: the banks of <see cref="PrgBanks"/> and every CHR unit
        /// a player of any team can use.</summary>
        public static byte[] Build(byte[] prg, byte[] chr)
        {
            if (prg is null) throw new ArgumentNullException(nameof(prg));
            if (chr is null) throw new ArgumentNullException(nameof(chr));
            if (chr.Length == 0 || (chr.Length & (chr.Length - 1)) != 0) throw new ArgumentException("The CHR size is not a power of two.", nameof(chr));
            var banks = new Dictionary<int, byte[]>();
            foreach (int bank in PrgBanks.Concat(OptionalPrgBanks)) banks[bank] = prg.AsSpan(bank * PrgBank, PrgBank).ToArray();
            var full = new T358SpriteImage(banks, offset => chr[offset], _ => true, chr.Length - 1);
            var units = new SortedSet<int>();
            var pieces = new List<T358Piece>();
            for (int m = 0; m < 256; m++)
            {
                if (!full.PlayerFrame(m, pieces)) continue;
                foreach (T358Piece p in pieces)
                    for (int team = 0; team < Teams; team++)
                    {
                        for (int character = 0; character < PlayersPerTeam; character++) units.Add(full.PlayerTile(team, character, m, p.Tile, false) / ChrUnit);
                        units.Add(full.PlayerTile(team, 0, m, p.Tile, true) / ChrUnit);
                        units.Add(full.PlayerTile(team, PlayersPerTeam - 1, m, p.Tile, true) / ChrUnit);
                    }
            }

            for (int team = 0; team < Teams; team++)
                foreach (int bank in EmblemBanks(team)) units.Add(full.Chr(EmblemOuter, bank, 0) / ChrUnit);

            // E18.e: the flags, vehicles, monk and VS logo.
            foreach (int unit in full.PresentationUnits()) units.Add(unit);

            // 20:91A0 can switch to the alternate CHR while $0525 is active.
            foreach (int unit in full.BallUnits(256, true)) units.Add(unit);

            // E18.q: the boy of the intro logo.
            foreach (int unit in full.LogoUnits()) units.Add(unit);

            // E33.c: optional portrait sheet. Keep HasMenuObjects compatible with older packs.
            units.Add(full.CommentatorSheet / ChrUnit);
            // E22.v: the two extended-hand poses cross the boundary between units $52 and $53.
            units.Add(full.MisakoSheet / ChrUnit);
            units.Add(full.MisakoSheet / ChrUnit + 1);

            // E18.d: the menu objects' own tiles and the heads the small type-5 frames take.
            foreach (int bank in MenuBanks) units.Add(full.Chr(MenuOuter, bank, 0) / ChrUnit);
            for (int frame = 0; frame < MenuOwnFrames; frame++)
            {
                if (!full.ObjectFrame(MenuType, frame, pieces)) continue;
                foreach (T358Piece p in pieces)
                    if (p.Tile < 0x80)
                        for (int team = 0; team < Teams; team++)
                            for (int character = 0; character < PlayersPerTeam; character++) units.Add(full.ObjectTile(MenuType, frame, p.Tile, team, character, false) / ChrUnit);
            }

            var file = new List<byte>(Magic);
            file.Add((byte)banks.Count);
            foreach (int bank in banks.Keys.OrderBy(b => b))
            {
                file.Add((byte)bank);
                file.AddRange(banks[bank]);
            }

            file.Add((byte)units.Count);
            file.Add((byte)(units.Count >> 8));
            foreach (int unit in units)
            {
                file.Add((byte)unit);
                file.Add((byte)(unit >> 8));
                file.AddRange(new ArraySegment<byte>(chr, unit * ChrUnit, ChrUnit));
            }

            return file.ToArray();
        }

        /// <summary>The byte of PRG bank <paramref name="bank"/> at CPU address <paramref name="address"/> (any window).</summary>
        public byte Prg(int bank, int address) =>
            _prg.TryGetValue(bank, out byte[]? b) ? b[address & (PrgBank - 1)] : throw new InvalidOperationException($"PRG bank ${bank:X2} is not in the image.");

        private byte B20(int address) => Prg(0x20, address);

        private byte B1A(int address) => Prg(address < 0xA000 ? 0x1A : 0x1B, address);

        /// <summary>Bit 16 of a script address from <see cref="PlayerScript"/>: the movement index &amp; $7F is $46 or more, and the hack
        /// maps bank $1E at $A000 instead of $1D (FE:$0EE5: CMP #$46, BCS; the ball, object 12, gets $1F).</summary>
        public const int HighScripts = 0x10000;
        private const int BallScripts = 0x20000;

        /// <summary>Older packs contain only the menu ball.</summary>
        public bool HasSuperShots => _prg.ContainsKey(0x1F) && _prg.ContainsKey(0x25) &&
            _prg.ContainsKey(0x26) && _prg.ContainsKey(0x27) && _prg.ContainsKey(0x30) &&
            _prg.ContainsKey(0x31) && _prg.ContainsKey(0x32) && _prg.ContainsKey(0x33);

        /// <summary>1C:8300, object 12. The second window for shot scripts is bank $1F.</summary>
        public int BallScript(int id) => BallScripts | Word(0x1C, 0x8300 + (id & 0x7F) * 2);

        /// <summary>A script byte as the interpreter 1C:$8000 reads it: bank $1C at $8000, at $A000 bank $1D, or $1E with
        /// <see cref="HighScripts"/> in <paramref name="address"/>.</summary>
        public byte Script(int address)
        {
            int cpu = address & 0xFFFF;
            return Prg(cpu < 0xA000 ? 0x1C : (address & BallScripts) != 0 ? 0x1F : (address & HighScripts) != 0 ? 0x1E : 0x1D, cpu);
        }

        /// <summary>The script of a player (interpreter 1C:$8000): table 1C:$8200 entry (index × 2) &amp; $FF, big-endian; a script that
        /// starts with FD is a list of scripts by direction ($046C,X). With <see cref="HighScripts"/> for the indices from $46.</summary>
        public int PlayerScript(int index, int direction)
        {
            int high = (index & 0x7F) >= 0x46 ? HighScripts : 0;
            int entry = PlayerScripts + ((index << 1) & 0xFF);
            int ptr = (Script(entry) << 8 | Script(entry + 1)) | high;
            if (Script(ptr) == 0xFD)
            {
                int at = ptr + 1 + ((direction << 1) & 0xFF);
                ptr = (Script(at) << 8 | Script(at + 1)) | high;
            }

            return ptr;
        }

        /// <summary>The frame a script shows at step <paramref name="step"/> ($94,X) after the interpreter ran: the value of the step's
        /// command, at an end (FF) the value before it.</summary>
        public byte FrameAt(int script, int step)
        {
            int y = (step << 1) & 0xFF;
            return Script(script + ((Script(script + y) == 0xFF ? y - 1 : y + 1) & 0xFF));
        }

        /// <summary>One frame of the interpreter 1C:$8000 on its own step and timer, without its effects: F0-F2 and the hack's FA/FB are
        /// skipped, FF holds the last frame (the caller's next movement restarts it).</summary>
        public byte Tick(int script, ref int step, ref int timer)
        {
            for (int i = 0; i < 256; i++)
            {
                int y = (step << 1) & 0xFF;
                byte command = Script(script + y);
                switch (command)
                {
                    case 0: return Script(script + ((y + 1) & 0xFF));
                    case 0xFF: return Script(script + ((y - 1) & 0xFF));
                    case 0xFE: step = timer = 0; continue;
                    case 0xFC: step = Script(script + ((y + 1) & 0xFF)); timer = 0; continue;
                    case 0xF0: case 0xF1: case 0xF2: case 0xFA: case 0xFB: step++; continue;
                }

                timer++;
                if (timer <= command) return Script(script + ((y + 1) & 0xFF));
                step++;
                timer = 0;
            }

            return 0;
        }

        /// <summary>The facing byte the hack's OAM builder mirrors by (0C:$9D29 into $7B70,X): bit 7 set = not mirrored.</summary>
        public static int Facing(ReadOnlySpan<byte> ram, int x)
        {
            var cpu = ClassicImage.From(ram);
            int state = cpu.Slot(x).StateFlags;
            if ((state & 0x40) != 0 && ((state & 0x80) != 0 || (state & 0x08) == 0) && (cpu.Ball.Movement & 0x7F) == 9)
            {
                int ball = cpu.Ball.X, me = cpu.Slot(x).X;
                return ((ball - me) & 0x8000) != 0 ? 0x80 : 0;
            }

            return cpu.Slot(x).Facing & 0x80;
        }

        /// <summary>The pieces of player frame <paramref name="m"/> (object types 0 and 4): bank 20:$807C[m / 64], pointer
        /// 20:$8500/$8600[m]; a record is a count and four big-endian pointers (tiles, attributes, X, Y), attribute $FF = unused.
        /// False when the frame has no record.</summary>
        public bool PlayerFrame(int m, List<T358Piece> pieces)
        {
            if (pieces is null) throw new ArgumentNullException(nameof(pieces));
            pieces.Clear();
            m &= 0xFF;
            return Record(B20(0x807C + (m >> 6)), B20(0x8500 + m) << 8 | B20(0x8600 + m), pieces);
        }

        /// <summary>
        /// E18.d: the pieces of frame <paramref name="frame"/> of an object of <paramref name="type"/> (20:$800F):
        /// <list type="bullet">
        /// <item>players (0, 4) and the menu type 5 from frame $10 (20:$81D0 jumps to the players' $8050): <see cref="PlayerFrame"/>;</item>
        /// <item>type 5 below $10 (markers "1"/"2" and other small menu pieces): record in bank $29, pointer 20:$8930/$8A30[frame];</item>
        /// <item>type 7 (the cheerleader and the victory pictures, 20:$8240): the frame capped at $0C (the hack writes $0C back), bank
        /// 20:$828C[frame / 64] = $2A, pointer 20:$8500/$8600[frame &amp; $7F] (the players' table read into another bank).</item>
        /// <item>E18.e, type 6 (20:$8210: flags 0-7, emblems 8-B, vehicles $0C-$14) and type 9 (20:$82D0: the monk, 0-3): records in bank
        /// $28, pointers 20:$8970/$8A70 and 20:$89D0/$8AD0[frame &amp; $7F]. Their placing is the menu objects' (checked against the OAM).</item>
        /// <item>E18.q, type 8 (20:$82A0: the boy of the intro logo 01/01, frames 0-7): bank $28, pointer 20:$89B0/$8AB0[frame &amp; $7F].</item>
        /// </list>
        /// False for other types and for an image without the banks (built before E18.d). Placing (as the players' OAM builder, checked
        /// against the hack's OAM on the menus): every menu object has facing $7B70 = 0, mirrored, so a piece goes to x = -Dx - 8, y = Dy
        /// from the object position, with attribute bit 6 toggled; its colour row is the attribute's low nibble, or the object's number
        /// when that is 0.
        /// </summary>
        public bool ObjectFrame(int type, int frame, List<T358Piece> pieces)
        {
            if (pieces is null) throw new ArgumentNullException(nameof(pieces));
            pieces.Clear();
            frame &= 0xFF;
            switch (type)
            {
                case 0: case 4: return PlayerFrame(frame, pieces);
                case BallType:
                    int bank = B20(0x810D + (frame < 0x55 ? 0 : frame < 0xAA ? 1 : 2));
                    return Record(bank, B20(0x8700 + frame) << 8 | B20(0x8800 + frame), pieces);
                case MenuType when frame >= MenuOwnFrames: return PlayerFrame(frame, pieces);
                case MenuType: return Record(0x29, B20(0x8930 + frame) << 8 | B20(0x8A30 + frame), pieces);
                case VictoryType:
                    if (frame > 0x0C) frame = 0x0C;
                    return Record(B20(0x828C + (frame >> 6)), B20(0x8500 + (frame & 0x7F)) << 8 | B20(0x8600 + (frame & 0x7F)), pieces);
                case PresentationType when (frame & 0x7F) < FirstVehicleFrame + 3 * VehicleFrames:
                    return Record(0x28, B20(0x8970 + (frame & 0x7F)) << 8 | B20(0x8A70 + (frame & 0x7F)), pieces);
                case LogoType when (frame & 0x7F) < LogoFrames:
                    return Record(0x28, B20(0x89B0 + (frame & 0x7F)) << 8 | B20(0x8AB0 + (frame & 0x7F)), pieces);
                case MonkType when (frame & 0x7F) < MonkFrames:
                    return Record(0x28, B20(0x89D0 + (frame & 0x7F)) << 8 | B20(0x8AD0 + (frame & 0x7F)), pieces);
                default: return false;
            }
        }

        /// <summary>
        /// E18.d: the CHR offset of tile <paramref name="tile"/> of an object (the uploaders 20:$9120, $9260, $9310; the copier 20:$9400
        /// reads tile t at PPU t × 32, from the second table when $07A6 is not 0 and t ≥ $07A6). Players and type 5 from $10:
        /// <see cref="PlayerTile"/> (team $052C[object &amp; 1], character $0532[object], keeper body for objects 10 and 11). Type 5 below
        /// $10 ($07A6 = 0): tiles below $80 the character's head as for a player (20:$915F), from $80 CHR bank $58 (mapper nibble 1).
        /// Type 7 ($07A6 = 0, nibble 1): below $80 bank $54, from $80 bank $56. Each register maps 128 tiles (two 2 KiB banks).
        /// E18.e, type 6 (20:$92A0: $07A6 = $80, nibbles $11): flags (frames 0-7, tiles $80-$BF from the second table) bank R4 = $70 +
        /// <paramref name="team"/> / 4, the team $052C[object &amp; 1]; emblems (8-B) R0 = $7C + (team &amp; $FE), the team $052C for object 2,
        /// else $052D; vehicles (from $0C) R0 = $44 + 2 × frame. Type 9 (20:$93C0: $07A6 = $FF, every tile from the second table, nibble 1):
        /// R2 = $50 + (frame &amp; $7C) / 4 for tiles $00-$3F (the monk's), the next registers after it (not set by the hack: assumed).
        /// E18.q, type 8 (20:$9380: $07A6 = 0, nibble 1): R0 = $40 + (frame &amp; $7E) for tiles below $80 (the boy's; R1 is not set).
        /// E18.g, the ball (type 1, 20:$91A0: $07A6 = 0, nibble 1): R0 = (frame &amp; $F0) / 4 for tiles below $80, R1 = R0 + 2 from $80.
        /// </summary>
        public int ObjectTile(int type, int frame, byte tile, int team, int character, bool keeper)
        {
            frame &= 0xFF;
            if (type == PresentationType) team = Classic(team);
            switch (type)
            {
                case MenuType when frame < MenuOwnFrames:
                    if (tile < 0x80) return PlayerTile(team, character, frame, tile, false);
                    return Chr(MenuOuter, 0x58 | (tile >> 6 & 1), tile);
                case VictoryType:
                    return Chr(MenuOuter, (tile < 0x80 ? 0x54 : 0x56) | (tile >> 6 & 1), tile);
                case PresentationType when frame < 8:
                    return Chr(1, 0x70 + (team >> 2), tile);
                case PresentationType when frame < FirstVehicleFrame:
                    return Chr(EmblemOuter, ((0x7C + (team & 0xFE)) & 0xFE) | (tile >> 6 & 1), tile);
                case PresentationType:
                    return Chr(1, ((0x44 + 2 * frame) & 0xFE) | (tile >> 6 & 1), tile);
                case LogoType:
                    return Chr(1, ((0x40 + (frame & 0x7E)) & 0xFE) | (tile >> 6 & 1), tile);
                case MonkType:
                    return Chr(1, 0x50 + ((frame & 0x7C) >> 2) + (tile >> 6), tile);
                case BallType:
                    return BallTile(frame, tile, false);
                default:
                    return PlayerTile(team, character, frame, tile, keeper);
            }
        }

        /// <summary>E18.d: whether the image holds the menu objects (built since E18.d).</summary>
        public bool HasMenuObjects => _prg.ContainsKey(0x29) && _prg.ContainsKey(0x2A) && MenuBanks.All(b => _hasChr(Chr(MenuOuter, b, 0)));

        /// <summary>E18.g: whether the image holds the menus' ball (built since E18.g).</summary>
        public bool HasMenuBall => _prg.ContainsKey(BallBank) && BallUnits().All(u => _hasChr(u * ChrUnit));

        /// <summary>20:91A0, mapper nibble 8 for the alternate frames of $1E.</summary>
        public int BallTile(int frame, byte tile, bool alternate) =>
            Chr(alternate ? 8 : 1, ((frame & 0xF0) >> 2) | (tile >> 6), tile);

        /// <summary>1A:9F00-9F79. Four RGB triples for slots 12-15 of sprite row zero.</summary>
        public void BallColours(int frame, byte surface, bool alternate, Span<byte> rgb)
        {
            int group = frame < 0x10 ? 0 : frame < 0x60 ? 1 : frame < 0xB0 ? 2 : 3;
            int bank = B1A(0x9FE0 + group), x = (frame - B1A(0x9FE4 + group)) & 255;
            int hi = B1A(0x9FF0 + (x & 7)) + (x >> 3) * 3;
            int address = (hi << 8) | B1A(0x9FF8 + (x & 7));
            address += surface >= 0x80 ? 0x20 : surface >= 0x40 ? 0x10 : 0;
            if (alternate) address += 0x30;
            for (int i = 0; i < 12; i++) rgb[i] = Prg(bank, address + i);
        }

        private IEnumerable<int> BallUnits(int count = MenuBallFrames, bool includeAlternate = false)
        {
            var pieces = new List<T358Piece>();
            for (int frame = 0; frame < count; frame++)
            {
                if (!ObjectFrame(BallType, frame, pieces)) continue;
                foreach (T358Piece p in pieces)
                {
                    yield return BallTile(frame, p.Tile, false) / ChrUnit;
                    if (includeAlternate) yield return BallTile(frame, p.Tile, true) / ChrUnit;
                }
            }
        }

        /// <summary>E18.e: whether the image holds the flags, the vehicles, the VS logo and the monk (built since E18.e).</summary>
        public bool HasPresentationObjects => _prg.ContainsKey(0x16) && _prg.ContainsKey(0x28) && PresentationUnits().All(u => _hasChr(u * ChrUnit));

        // The CHR units of the flags (R4 = $70-$73), the vehicles (R0 = $44 + 2 × frame, frames $0C-$14), the monk (R2 = $50) and the VS logo.
        private IEnumerable<int> PresentationUnits()
        {
            for (int bank = 0x70; bank <= 0x73; bank++) yield return Chr(1, bank, 0) / ChrUnit;
            for (int frame = FirstVehicleFrame; frame < FirstVehicleFrame + 3 * VehicleFrames; frame++)
            {
                yield return Chr(1, (0x44 + 2 * frame) & 0xFE, 0) / ChrUnit;
                yield return Chr(1, ((0x44 + 2 * frame) & 0xFE) | 1, 0) / ChrUnit;
            }
            for (int frame = 0; frame < MonkFrames; frame++) yield return Chr(1, 0x50 + ((frame & 0x7C) >> 2), 0) / ChrUnit;
            yield return VersusCell(0) * 16 / ChrUnit;
        }

        /// <summary>E18.q: whether the image holds the boy of the intro logo (built since E18.q).</summary>
        public bool HasLogo => _prg.ContainsKey(0x28) && LogoUnits().All(u => _hasChr(u * ChrUnit));

        // The CHR units of the logo boy's frames (R0 = $40 + (frame & $7E), its two 2 KiB halves).
        private IEnumerable<int> LogoUnits()
        {
            for (int frame = 0; frame < LogoFrames; frame += 2)
            {
                yield return Chr(1, 0x40 + frame, 0) / ChrUnit;
                yield return Chr(1, (0x40 + frame) | 1, 0) / ChrUnit;
            }
        }

        /// <summary>E18.q: the frames of the intro logo's boy (type 8, 01/01).</summary>
        public const int LogoFrames = 8;

        /// <summary>E18.e: the vehicles' first frame (type 6: ship $0C-$0E, jeep $0F-$11, second ship $12-$14) and frames per vehicle; the
        /// monk's frames (type 9).</summary>
        public const int FirstVehicleFrame = 0x0C, VehicleFrames = 3, MonkFrames = 4;

        /// <summary>
        /// E18.e: the vehicle of the presentation screen (02/83, 16:$9365): by the left team $052C, $0461 = 16:$93E0[team] (4, 3 or 2)
        /// and the colour block of palette row A, $05B0 = 16:$9410[team]. The first frame is $0C + 3 × (4 - $0461): 4 the ship, 3 the
        /// jeep, 2 the second ship (checked for each value against the hack).
        /// </summary>
        public (int Frame, int Block) Vehicle(int team)
        {
            if (team < 0 || team >= TeamCount) throw new ArgumentOutOfRangeException(nameof(team));
            team = Classic(team);
            int kind = Prg(0x16, 0x93E0 + team) & 0x7F;
            return (FirstVehicleFrame + VehicleFrames * (4 - kind), Prg(0x16, 0x9410 + team));
        }

        /// <summary>
        /// E18.e: the kit colours (RGB, 12 bytes: shirt light and dark, shorts light and dark) of kit byte <paramref name="kit"/> (low nibble
        /// shirt, high nibble shorts), as the loader 1A:$80BC writes palette slots 3-6: pointers 1A:$8BF0/$8CF0[shirt] and $8C60/$8D60[shorts]
        /// (1A:$9E2F), 6 bytes each, in bank $1B.
        /// </summary>
        public void KitColours(int kit, Span<byte> rgb12)
        {
            if (rgb12.Length < 12) throw new ArgumentException("Too small.", nameof(rgb12));
            int shirt = B1A(0x8BF0 + (kit & 0x0F)) << 8 | B1A(0x8CF0 + (kit & 0x0F));
            int shorts = B1A(0x8C60 + (kit >> 4 & 0x0F)) << 8 | B1A(0x8D60 + (kit >> 4 & 0x0F));
            for (int i = 0; i < 6; i++)
            {
                rgb12[i] = B1A(shirt + i);
                rgb12[6 + i] = B1A(shorts + i);
            }
        }

        /// <summary>
        /// E18.e: colour block <paramref name="block"/> (1-$3F), palette slots 3-15 (RGB, 39 bytes). The loader 1A:$8000 takes it for the
        /// rows 4, 5, A and B when $05AE + side (rows 4, 5; A, B: + 2) is not 0, slots 7-15 from pointer 1A:$8600/$8640[block] (1A:$810D),
        /// and, when $7B3B allows (1A:$80A0), the kit slots 3-6 of those rows from 12 bytes before it (1A:$811F). Block team + 1 is the
        /// team's colours (its flag and emblem). False for 0 or a block without a pointer.
        /// </summary>
        public bool ColourBlock(int block, Span<byte> rgb39)
        {
            if (rgb39.Length < 39) throw new ArgumentException("Too small.", nameof(rgb39));
            if (block <= 0 || block >= 0x40) return false;
            int pointer = B1A(0x8600 + block) << 8 | B1A(0x8640 + block);
            if (pointer == 0xFFFF || pointer < 0x800C) return false;
            for (int i = 0; i < 39; i++) rgb39[i] = B1A(pointer - 12 + i);
            return true;
        }

        /// <summary>
        /// E18.e: the VS logo of the presentation screen as colour slots (<see cref="VersusWidth"/> × <see cref="VersusHeight"/>): background
        /// cells 13-18 of rows 9-11, 32-byte tiles from CHR offset cell × 16 (cells $1C14 + 2 column + $20 row). On 02/83 slot 0 is black,
        /// 1 white and 2 the menu background (checked against the hack's frame). False without the tiles.
        /// </summary>
        public bool VersusLogo(Span<byte> slots)
        {
            if (slots.Length < VersusWidth * VersusHeight) throw new ArgumentException("Too small.", nameof(slots));
            if (!_hasChr(VersusCell(0) * 16)) return false;
            for (int row = 0; row < 3; row++)
                for (int column = 0; column < 6; column++)
                {
                    int offset = VersusCell(row * 6 + column) * 16;
                    for (int y = 0; y < 8; y++)
                        for (int x = 0; x < 8; x++) slots[(row * 8 + y) * VersusWidth + column * 8 + x] = (byte)Pixel(offset, y, x);
                }

            return true;
        }

        private static int VersusCell(int index) => 0x1C14 + 2 * (index % 6) + 0x20 * (index / 6);

        private const int MenuOuter = 1;

        /// <summary>Four 32 × 32 poses across CHR 1:$51. Older sprite files omit this unit.</summary>
        public int CommentatorSheet => Chr(MenuOuter, 0x51, 0);
        public bool HasCommentator => _hasChr(CommentatorSheet);

        private int MisakoSheet => Chr(MenuOuter, 0x52, 0);
        public bool HasMisako => _hasChr(MisakoSheet) && _hasChr(MisakoSheet + ChrUnit);
        public const int MisakoWidth = 26, MisakoHeight = 37;

        /// <summary>Palette indices of the settings guide. The two poses start at (29,14) and (61,14)
        /// relative to CHR 1:$52, on a sheet 16 tiles across. Index zero is transparent.</summary>
        public byte[] MisakoPose(bool speaking)
        {
            if (!HasMisako) throw new InvalidOperationException("The sprite image has no settings guide.");
            var pose = new byte[MisakoWidth * MisakoHeight];
            for (int y = 0; y < MisakoHeight; y++)
                for (int x = 0; x < MisakoWidth; x++)
                {
                    int sx = (speaking ? 29 : 61) + x, sy = 14 + y;
                    int tile = MisakoSheet + ((sy >> 3) * 16 + (sx >> 3)) * 32;
                    pose[y * MisakoWidth + x] = (byte)Pixel(tile, sy & 7, sx & 7);
                }
            return pose;
        }

        public const int MenuOwnFrames = 0x10;

        private static readonly int[] MenuBanks = { 0x54, 0x55, 0x56, 0x57, 0x58, 0x59 };

        private bool Record(int bank, int ptr, List<T358Piece> pieces)
        {
            if (ptr < 0xA000 || ptr >= 0xC000 || !_prg.ContainsKey(bank)) return false;
            int n = Prg(bank, ptr);
            if (n == 0 || n >= 0x80) return false;
            int tiles = Word(bank, ptr + 1), attributes = Word(bank, ptr + 3), xs = Word(bank, ptr + 5), ys = Word(bank, ptr + 7);
            if (Outside(tiles) || Outside(attributes) || Outside(xs) || Outside(ys)) return false;
            for (int i = 0; i < n; i++)
            {
                byte attribute = Prg(bank, attributes + i);
                if (attribute == 0xFF) continue;
                pieces.Add(new T358Piece(Prg(bank, tiles + i), attribute, (sbyte)Prg(bank, xs + i), (sbyte)Prg(bank, ys + i)));
            }

            return true;
        }

        private static bool Outside(int pointer) => pointer < 0xA000 || pointer >= 0xC000;

        private int Word(int bank, int address) => Prg(bank, address) << 8 | Prg(bank, address + 1);

        /// <summary>
        /// The CHR offset of a player tile (uploader 20:$912B): below $80 the character's head banks (R0 = (index &amp; 63) × 4 +
        /// 20:$9700[m], mapper nibble index / 64 + 2, index = team × 6 + character), from $80 the shared bodies (R4 = low nibble × 16 + m / 4
        /// of 20:$9600[team], a goalkeeper's 20:$9630[team]; the high nibble is the mapper nibble).
        /// </summary>
        public int PlayerTile(int team, int character, int m, byte tile, bool keeper)
        {
            if (team < 0 || team >= TeamCount) throw new ArgumentOutOfRangeException(nameof(team));
            if (character < 0 || character >= PlayersPerTeam) throw new ArgumentOutOfRangeException(nameof(character));
            m &= 0xFF;
            if (team >= Teams)
            {
                if (tile < 0x80) return ArtBase + ((team - Teams) * PlayersPerTeam + character) * TeamArt.HeadBytes + HeadOffset(m, tile);
                team = Classic(team);
            }
            if (tile < 0x80)
            {
                int index = team * PlayersPerTeam + character;
                int r0 = ((index & 63) * 4 + B20(0x9700 + m)) & 0xFF;
                return Chr((index / 64 + 2) & 0x0F, (r0 & 0xFE) | tile >> 6, tile);
            }

            int v = B20((keeper ? 0x9630 : 0x9600) + team);
            return Chr(v >> 4, ((v & 0x0F) * 16 + m / 4) & 0xFF, tile);
        }

        /// <summary>
        /// E14.q: the emblem of <paramref name="team"/> as the hack's presentation screen (02/83) draws it, <see cref="EmblemSize"/> square,
        /// RGB, opaque: the type-6 record 8 + (team &amp; 1) (20:$8970/$8A70 big-endian pointer into bank $28 at $A000; count, then tiles,
        /// attributes, X and Y), its X offsets counting leftwards (x = -X - 8, checked pixel for pixel against the hack's frame); tiles
        /// from CHR bank $7C + (team &amp; $FE) (20:$92E8, mapper nibble 1: $4567 = $11 at 20:$92A5), the second for tiles $40-$7F; colour
        /// slots 1-2 the stage colours $31/$32, slots 3-15 1A:$8930 + team × $30 (3 bytes each). False when the image has no such data
        /// (an image built before E14.q).
        /// </summary>
        public bool Emblem(int team, Span<byte> rgb)
        {
            if (team < 0 || team >= TeamCount) throw new ArgumentOutOfRangeException(nameof(team));
            if (rgb.Length < EmblemSize * EmblemSize * 3) throw new ArgumentException("Too small.", nameof(rgb));
            var slots = new byte[EmblemSize * EmblemSize];
            var own = new byte[39];
            if (Art(team) is { } art)
            {
                art.Emblem.CopyTo(slots, 0);
                art.BadgeLayers.Overlay(slots);
                art.EmblemColours.CopyTo(own, 0);
            }
            else if (!EmblemSlots(team, slots, own)) return false;
            Span<byte> colours = stackalloc byte[16 * 3];
            if (!StageColour(0x31, colours.Slice(3, 3)) || !StageColour(0x32, colours.Slice(6, 3))) return false;
            own.AsSpan().CopyTo(colours.Slice(9));
            rgb.Slice(0, EmblemSize * EmblemSize * 3).Clear();
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != 0) colours.Slice(slots[i] * 3, 3).CopyTo(rgb.Slice(i * 3, 3));
            return true;
        }

        /// <summary>E7.u: classic team <paramref name="team"/>'s emblem as colour slots (0 = no piece) and its 13 colours (slots 3-15, RGB),
        /// placed as <see cref="Emblem"/> describes.</summary>
        public bool EmblemSlots(int team, Span<byte> slots, Span<byte> rgb39)
        {
            if (team < 0 || team >= Teams) throw new ArgumentOutOfRangeException(nameof(team));
            if (!_prg.ContainsKey(0x28)) return false;
            foreach (int bank in EmblemBanks(team))
                if (!_hasChr(Chr(EmblemOuter, bank, 0))) return false;
            for (int i = 0; i < 39; i++) rgb39[i] = B1A(0x8930 + team * 0x30 + i);

            int frame = 8 + (team & 1);
            int record = B20(0x8970 + frame) << 8 | B20(0x8A70 + frame);
            int count = B28(record);
            Span<int> pointers = stackalloc int[4];
            for (int k = 0; k < 4; k++) pointers[k] = B28(record + 1 + 2 * k) << 8 | B28(record + 2 + 2 * k);
            slots.Slice(0, EmblemSize * EmblemSize).Clear();
            int first = EmblemBanks(team)[0];
            for (int i = 0; i < count; i++)
            {
                byte tile = B28(pointers[0] + i);
                if (B28(pointers[1] + i) == 0xFF) continue;
                int left = -(sbyte)B28(pointers[2] + i) - 8 + EmblemSize / 2, top = (sbyte)B28(pointers[3] + i) + EmblemSize - 8;
                int offset = Chr(EmblemOuter, (first & 0xFE) | tile >> 6, tile);
                for (int row = 0; row < 8; row++)
                    for (int column = 0; column < 8; column++)
                    {
                        int x = left + column, y = top + row, slot = Pixel(offset, row, column);
                        if (slot == 0 || x < 0 || y < 0 || x >= EmblemSize || y >= EmblemSize) continue;
                        slots[y * EmblemSize + x] = (byte)slot;
                    }
            }

            return true;
        }

        private const int EmblemOuter = 1;

        private static int[] EmblemBanks(int team) => new[] { 0x7C + (team & 0xFE), 0x7D + (team & 0xFE) };

        private byte B28(int address) => Prg(0x28, address);

        private int Chr(int outer, int bank, byte tile) => ((outer << 8 | bank) << 11 | ((tile * 32) & 0x7FF)) & _chrMask;

        /// <summary>Colour slot 0-15 of a 32-byte tile pixel (planes at +0, +8, +16, +24).</summary>
        public int Pixel(int tile, int row, int column)
        {
            if (tile >= ArtBase)
            {
                int o = tile - ArtBase, head = o / TeamArt.HeadBytes;
                return _art[head / PlayersPerTeam].Art.HeadPixel(head % PlayersPerTeam, o % TeamArt.HeadBytes, row, column);
            }
            int bit = 7 - column, a = tile + row;
            return (_chr(a) >> bit & 1) | (_chr(a + 8) >> bit & 1) << 1 | (_chr(a + 16) >> bit & 1) << 2 | (_chr(a + 24) >> bit & 1) << 3;
        }

        /// <summary>The five colours (RGB) of a character, palette slots 7-11: 1A:$8400/$8500[team × 6 + character].</summary>
        public void CharacterColours(int team, int character, Span<byte> rgb15)
        {
            if (Art(team) is { } art) { art.Colours[character].AsSpan().CopyTo(rgb15); return; }
            int index = team * PlayersPerTeam + character;
            int address = B1A(0x8400 + index) << 8 | B1A(0x8500 + index);
            for (int i = 0; i < 15; i++) rgb15[i] = B1A(address + i);
        }

        /// <summary>The RGB of a stage colour value (1A:$8130: values 1A:$81A0[i], RGB at 1A:$81C0 + 3i); false when the value has none.</summary>
        public bool StageColour(byte value, Span<byte> rgb)
        {
            for (int i = 0; i < 0x12; i++)
            {
                if (B1A(0x81A0 + i) != value) continue;
                for (int k = 0; k < 3; k++) rgb[k] = B1A(0x81C0 + 3 * i + k);
                return true;
            }

            return false;
        }
    }
}
