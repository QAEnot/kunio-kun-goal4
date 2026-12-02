using System;
using System.Collections.Generic;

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

        /// <summary>Player scripts: table 1C:$8200 (big-endian pointers), index $0459,X, read with banks $1C/$1D.</summary>
        public const int PlayerScripts = 0x8200;

        private readonly Dictionary<int, byte[]> _prg;
        private readonly Func<int, byte> _chr;
        private readonly int _chrMask;

        private T358SpriteImage(Dictionary<int, byte[]> prg, Func<int, byte> chr, int chrMask)
        {
            _prg = prg; _chr = chr; _chrMask = chrMask;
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
            return new T358SpriteImage(prg, offset => chr.TryGetValue(offset / ChrUnit, out byte[]? u) ? u[offset % ChrUnit] : (byte)0, -1);
        }

        /// <summary>Builds the image file from a T358 ROM's PRG (2 MiB) and CHR: the banks of <see cref="PrgBanks"/> and every CHR unit
        /// a player of any team can use.</summary>
        public static byte[] Build(byte[] prg, byte[] chr)
        {
            if (prg is null) throw new ArgumentNullException(nameof(prg));
            if (chr is null) throw new ArgumentNullException(nameof(chr));
            if (chr.Length == 0 || (chr.Length & (chr.Length - 1)) != 0) throw new ArgumentException("The CHR size is not a power of two.", nameof(chr));
            var banks = new Dictionary<int, byte[]>();
            foreach (int bank in PrgBanks) banks[bank] = prg.AsSpan(bank * PrgBank, PrgBank).ToArray();
            var full = new T358SpriteImage(banks, offset => chr[offset], chr.Length - 1);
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

            var file = new List<byte>(Magic);
            file.Add((byte)PrgBanks.Length);
            foreach (int bank in PrgBanks)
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

        /// <summary>A script byte as the interpreter 1C:$8000 reads it: bank $1C at $8000, at $A000 bank $1D, or $1E with
        /// <see cref="HighScripts"/> in <paramref name="address"/>.</summary>
        public byte Script(int address)
        {
            int cpu = address & 0xFFFF;
            return Prg(cpu < 0xA000 ? 0x1C : (address & HighScripts) != 0 ? 0x1E : 0x1D, cpu);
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
            int state = ram[0x486 + x];
            if ((state & 0x40) != 0 && ((state & 0x80) != 0 || (state & 0x08) == 0) && (ram[0x465] & 0x7F) == 9)
            {
                int ball = ram[0x314 + 12] | ram[0x327 + 12] << 8, me = ram[0x314 + x] | ram[0x327 + x] << 8;
                return ((ball - me) & 0x8000) != 0 ? 0x80 : 0;
            }

            return ram[0x4A3 + x] & 0x80;
        }

        /// <summary>The pieces of player frame <paramref name="m"/> (object types 0 and 4): bank 20:$807C[m / 64], pointer
        /// 20:$8500/$8600[m]; a record is a count and four big-endian pointers (tiles, attributes, X, Y), attribute $FF = unused.
        /// False when the frame has no record.</summary>
        public bool PlayerFrame(int m, List<T358Piece> pieces)
        {
            if (pieces is null) throw new ArgumentNullException(nameof(pieces));
            pieces.Clear();
            m &= 0xFF;
            int bank = B20(0x807C + (m >> 6)), ptr = B20(0x8500 + m) << 8 | B20(0x8600 + m);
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
            if (team < 0 || team >= Teams) throw new ArgumentOutOfRangeException(nameof(team));
            if (character < 0 || character >= PlayersPerTeam) throw new ArgumentOutOfRangeException(nameof(character));
            m &= 0xFF;
            if (tile < 0x80)
            {
                int index = team * PlayersPerTeam + character;
                int r0 = ((index & 63) * 4 + B20(0x9700 + m)) & 0xFF;
                return Chr((index / 64 + 2) & 0x0F, (r0 & 0xFE) | tile >> 6, tile);
            }

            int v = B20((keeper ? 0x9630 : 0x9600) + team);
            return Chr(v >> 4, ((v & 0x0F) * 16 + m / 4) & 0xFF, tile);
        }

        private int Chr(int outer, int bank, byte tile) => ((outer << 8 | bank) << 11 | ((tile * 32) & 0x7FF)) & _chrMask;

        /// <summary>Colour slot 0-15 of a 32-byte tile pixel (planes at +0, +8, +16, +24).</summary>
        public int Pixel(int tile, int row, int column)
        {
            int bit = 7 - column, a = tile + row;
            return (_chr(a) >> bit & 1) | (_chr(a + 8) >> bit & 1) << 1 | (_chr(a + 16) >> bit & 1) << 2 | (_chr(a + 24) >> bit & 1) << 3;
        }

        /// <summary>The five colours (RGB) of a character, palette slots 7-11: 1A:$8400/$8500[team × 6 + character].</summary>
        public void CharacterColours(int team, int character, Span<byte> rgb15)
        {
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
