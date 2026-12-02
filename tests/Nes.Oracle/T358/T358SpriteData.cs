using System.Security.Cryptography;

namespace Kunio.Nes.Oracle.T358;

/// <summary>One 8 x 8 piece of a metasprite record: tile, attribute (bit 6 flip X, bit 7 flip Y, low nibble = fixed palette or 0),
/// signed offsets from the object position; Slot = index in the record (the uploader copies every tile of the record, slot by slot).</summary>
public readonly record struct T358Piece(byte Tile, byte Attr, sbyte Dx, sbyte Dy, int Slot);

/// <summary>One step of a shot animation script (bank $1C): a frame shown for <see cref="Frames"/> logic steps, or a command.</summary>
public readonly record struct T358ScriptStep(string Kind, int Frames, int Value);

/// <summary>
/// E12.f: the T358 hack's sprite data read statically from the ROM (research/notes/T358-SPRITES.md). Every address here was
/// read from the hack's code: the uploader in bank $20 ($9000-$9500), the record pointer routines ($800F-$82E7), the colour
/// loaders in bank $1A ($8000, $8130, $9DF0, $9F00), the super chooser (08/09 $BA40-$BAD3) and the shot scripts (1C $8000/$8300).
/// Checked against <see cref="T358Machine"/> by T358SpriteTests. The ROM is read only.
/// </summary>
public sealed class T358SpriteData
{
    public const int Teams = 14, PlayersPerTeam = 6;
    private const int PrgSize = 0x200000;
    private readonly byte[] _prg, _chr;

    public T358SpriteData(byte[] file)
    {
        if (Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant() != T358Machine.ExpectedSha256) throw new InvalidDataException("Not the known T358 file.");
        _prg = file.AsSpan(16, PrgSize).ToArray();
        _chr = file.AsSpan(16 + PrgSize).ToArray();
    }

    /// <summary>Byte of 8 KiB PRG bank <paramref name="bank"/> at CPU address <paramref name="address"/> (any window).</summary>
    public byte Prg(int bank, int address) => _prg[bank * 0x2000 + (address & 0x1FFF)];

    private byte B20(int address) => Prg(0x20, address);
    private byte B1A(int address) => Prg(address < 0xA000 ? 0x1A : 0x1B, address);

    // ---- Metasprite records ----

    /// <summary>Player frame (object types 0 and 4): bank $807C[m / 64], pointer $8500/$8600[m] (bank $20 $8050).</summary>
    public IReadOnlyList<T358Piece>? PlayerFrame(int m) => Record(B20(0x807C + (m >> 6)), B20(0x8500 + m) << 8 | B20(0x8600 + m));

    /// <summary>Ball frame (object type 1): bank $810D[0 / 1 / 2 from $55, $AA], pointer $8700/$8800[m] (bank $20 $80CE).</summary>
    public IReadOnlyList<T358Piece>? BallFrame(int m) =>
        Record(B20(0x810D + (m >= 0x55 ? 1 : 0) + (m >= 0xAA ? 1 : 0)), B20(0x8700 + m) << 8 | B20(0x8800 + m));

    /// <summary>Header text of a record (the 20 bytes before it, e.g. "PLAYER ANIMAT 1 #00").</summary>
    public string RecordLabel(bool ball, int m)
    {
        int bank = ball ? B20(0x810D + (m >= 0x55 ? 1 : 0) + (m >= 0xAA ? 1 : 0)) : B20(0x807C + (m >> 6));
        int ptr = ball ? B20(0x8700 + m) << 8 | B20(0x8800 + m) : B20(0x8500 + m) << 8 | B20(0x8600 + m);
        return new string(Enumerable.Range(ptr - 0x14, 0x14).Select(a => Prg(bank, a)).Select(c => c is >= 32 and < 127 ? (char)c : '.').ToArray());
    }

    // Record: count, then four big-endian pointers (tiles, attributes, X offsets, Y offsets) in the same bank ($A000 window).
    private IReadOnlyList<T358Piece>? Record(int bank, int ptr)
    {
        if (ptr < 0xA000 || ptr >= 0xC000) return null;
        int n = Prg(bank, ptr);
        if (n == 0 || n >= 0x80) return null;
        int P(int k) => Prg(bank, ptr + 1 + 2 * k) << 8 | Prg(bank, ptr + 2 + 2 * k);
        int tiles = P(0), attrs = P(1), xs = P(2), ys = P(3);
        if (new[] { tiles, attrs, xs, ys }.Any(p => p < 0xA000 || p >= 0xC000)) return null;
        var list = new List<T358Piece>(n);
        for (int i = 0; i < n; i++)
        {
            byte attr = Prg(bank, attrs + i);
            if (attr == 0xFF) continue;                                       // unused slot of the record
            list.Add(new T358Piece(Prg(bank, tiles + i), attr, (sbyte)Prg(bank, xs + i), (sbyte)Prg(bank, ys + i), i));
        }
        return list;
    }

    // ---- Tile sources (bank $20 $912B players, $91A0 ball; CHR file offsets) ----

    /// <summary>
    /// Player tile: below $80 from the character's head banks (table 0, R0 = (index &amp; 63) x 4 + $9700[m], mapper nibble
    /// index / 64 + 2), from $80 the shared body banks (table 1, R4 = low nibble x 16 + m / 4 of $9600[team] or, for a
    /// goalkeeper, $9630[team]; the high nibble is the mapper nibble). index = team x 6 + character.
    /// </summary>
    public int PlayerTileOffset(int team, int character, int m, byte tile, bool keeper)
    {
        if (tile < 0x80)
        {
            int index = team * PlayersPerTeam + character;
            int r0 = ((index & 63) * 4 + B20(0x9700 + m)) & 0xFF, unit = tile >> 6;
            int outer = (index / 64 + 2) & 0x0F;
            return ChrOffset(outer, (r0 & 0xFE) | unit, tile);
        }
        int v = B20((keeper ? 0x9630 : 0x9600) + team);
        int unit1 = ((tile * 32) & 0x1FFF) >> 11;
        if (unit1 != 2) throw new NotSupportedException($"Player tile ${tile:X2} is in R5, which the uploader does not set.");
        return ChrOffset(v >> 4, ((v & 0x0F) * 16 + m / 4) & 0xFF, tile);
    }

    /// <summary>Ball tile: table 0, R0 = (m &amp; $F0) / 4, R1 = R0 + 2, mapper nibble 1 (8 on the alternate frames of super $1E: $0525 set and $0300 odd).</summary>
    public int BallTileOffset(int m, byte tile, bool alternate)
    {
        int r0 = (m & 0xF0) / 4, unit = tile >> 6, reg = unit < 2 ? r0 : r0 + 2;
        return ChrOffset(alternate ? 8 : 1, (reg & 0xFE) | (unit & 1), tile);
    }

    private int ChrOffset(int outer, int bank, byte tile) => ((outer << 8 | bank) << 11 | ((tile * 32) & 0x7FF)) & (_chr.Length - 1);

    /// <summary>Colour slot 0-15 of a 32-byte tile pixel (planes at +0, +8, +16, +24: the order T358Machine renders correctly).</summary>
    public int Pixel(int chrOffset, int row, int col)
    {
        int bit = 7 - col, a = chrOffset + row;
        return ((_chr[a] >> bit) & 1) | ((_chr[a + 8] >> bit) & 1) << 1 | ((_chr[a + 16] >> bit) & 1) << 2 | ((_chr[a + 24] >> bit) & 1) << 3;
    }

    // ---- Colours ($401B definitions; RGB triples) ----

    /// <summary>Five colours of a character (palette slots 7-11): bank $1A $8400/$8500[team x 6 + character] (1A $8090).</summary>
    public byte[] CharacterColours(int team, int character)
    {
        int index = team * PlayersPerTeam + character;
        return Bytes(B1A(0x8400 + index) << 8 | B1A(0x8500 + index), 15);
    }

    /// <summary>Shirt colours (slots 3, 4): $8BF0/$8CF0[kit low nibble] (1A $80A0).</summary>
    public byte[] ShirtColours(int kit) => Bytes(B1A(0x8BF0 + (kit & 0x0F)) << 8 | B1A(0x8CF0 + (kit & 0x0F)), 6);

    /// <summary>Shorts colours (slots 5, 6): $8C60/$8D60[kit high nibble] (1A $9E2F).</summary>
    public byte[] ShortsColours(int kit) => Bytes(B1A(0x8C60 + (kit >> 4)) << 8 | B1A(0x8D60 + (kit >> 4)), 6);

    /// <summary>
    /// Effect colours $1F-$22 of a ball frame (1A $9F00): bank $9FE0[y], x = m - $9FE4[y], pointer ($9FF0[x &amp; 7] + (x / 8) x 3,
    /// $9FF8[x &amp; 7]); y counts the thresholds $10, $60, $B0. Variant +$10 / +$20 is the $050D adjustment, +$30 the alternate ball.
    /// </summary>
    public byte[] BallEffectColours(int m, int variantOffset = 0)
    {
        int y = (m >= 0x10 ? 1 : 0) + (m >= 0x60 ? 1 : 0) + (m >= 0xB0 ? 1 : 0);
        int bank = B1A(0x9FE0 + y), x = (m - B1A(0x9FE4 + y)) & 0xFF;
        int lo = B1A(0x9FF8 + (x & 7)), hi = ((x & 0xF8) / 8 * 3 + B1A(0x9FF0 + (x & 7))) & 0xFF;
        int address = (hi << 8 | lo) + variantOffset;
        return Enumerable.Range(0, 12).Select(i => Prg(bank, address + i)).ToArray();
    }

    /// <summary>Stage colours of 1A $8130 (indices $81A0[i], RGB at $81C0 + 3i; the $05AE overrides are not applied).</summary>
    public IReadOnlyDictionary<int, byte[]> SharedColours()
    {
        var map = new SortedDictionary<int, byte[]>();
        for (int i = 0; i < 0x12; i++) map[B1A(0x81A0 + i)] = Bytes(0x81C0 + 3 * i, 3);
        return map;
    }

    private byte[] Bytes(int address, int count) => Enumerable.Range(0, count).Select(i => B1A(address + i)).ToArray();

    // ---- Supers ----

    /// <summary>Super of a character (08/09 $BAC4: $BEF0[team x 6 + character]); power at $BE20.</summary>
    public int SuperOf(int team, int character) => Prg(0x09, 0xBEF0 + team * PlayersPerTeam + character);
    public int SuperPower(int team, int character) => Prg(0x09, 0xBE20 + team * PlayersPerTeam + character);

    /// <summary>Chain entry and subtype of a super (08 $8400 + 2s; read at $BCE8 and $BBF1). Bit 7 of the chain: only after the flight timer.</summary>
    public (int Next, int Subtype) Chain(int super) => (Prg(0x08, 0x8400 + 2 * super), Prg(0x08, 0x8401 + 2 * super));

    /// <summary>Shot animation script of a super (1C $8300 table, big-endian pointers; interpreter 1C $8000).</summary>
    public IReadOnlyList<T358ScriptStep>? Script(int super, int direction = 0)
    {
        int ptr = ScriptByte(0x8300 + 2 * super) << 8 | ScriptByte(0x8301 + 2 * super);
        if (ptr < 0x8000 || ptr >= 0xC000) return null;
        if (ScriptByte(ptr) == 0xFD) ptr = ScriptByte(ptr + 1 + 2 * direction) << 8 | ScriptByte(ptr + 2 + 2 * direction);
        var steps = new List<T358ScriptStep>();
        for (int y = 0; y < 256;)
        {
            int c = ScriptByte(ptr + y);
            switch (c)
            {
                case 0xFF: steps.Add(new("end", 0, 0)); return steps;
                case 0xFE: steps.Add(new("loop", 0, 0)); return steps;
                case 0xFC: steps.Add(new("goto", 0, ScriptByte(ptr + y + 1))); return steps;
                case 0xF0: case 0xF1: case 0xF2: steps.Add(new(c == 0xF1 ? "sound" : c == 0xF2 ? "flags" : "f0", 0, ScriptByte(ptr + y + 1))); y += 2; continue;
            }
            steps.Add(new("frame", c, ScriptByte(ptr + y + 1)));
            if (c == 0) return steps;                                           // held frame
            y += 2;
        }
        return steps;
    }

    /// <summary>PPU address of the uploaded tile slot of object <paramref name="obj"/> (bank $20 $94C1: $9530/$9540[obj] + slot x 32).</summary>
    public int UploadAddress(int obj, int slot) => (B20(0x9530 + obj) << 8 | B20(0x9540 + obj)) + slot * 32;

    /// <summary>The 32 bytes of a tile.</summary>
    public ReadOnlySpan<byte> Tile(int chrOffset) => _chr.AsSpan(chrOffset, 32);

    private byte ScriptByte(int address) => Prg(address < 0xA000 ? 0x1C : 0x1F, address);
}
