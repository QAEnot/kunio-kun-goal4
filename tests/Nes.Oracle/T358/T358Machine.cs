using System.Security.Cryptography;

namespace Kunio.Nes.Oracle.T358;

/// <summary>
/// Runs the T358 hack (E12.a, research/notes/T358.md): extended 6502, MMC3 with 8-bit PRG banks and the mapper 12
/// register ($4100-$5FFF), 8 KiB RAM at $6000, a scanline PPU good enough to recognise screens (32-byte tiles, 256 sprites, 8 KiB RAM: emulator extensions). Research tool: timing is
/// coarse (3 CPU cycles per instruction) and the 480 extra idle lines of header byte 13 are run before vertical blank.
/// The ROM is read only.
/// </summary>
public sealed class T358Machine : ICpuBus
{
    public const string ExpectedSha256 = "9145c80712b027b796903a81e8a294256a6c2cb67779831982e06b97dba13a6a";
    private const int PrgSize = 0x200000, CyclesPerInstruction = 3, ExtraLines = 480;
    private const double CyclesPerLine = 341.0 / 3;

    private readonly byte[] _prg, _chr;
    /// <summary>Draws the background only (the menus' texts under sprites with unknown palettes).</summary>
    public bool HideSprites { get; set; }
    /// <summary>Skip pixel buffers only. CPU, IRQ, scroll and sprite-zero timing are unchanged.</summary>
    public bool SkipPixels { get; set; }

    private readonly byte[] _ram = new byte[0x2000], _wram = new byte[0x2000], _vram = new byte[0x1000], _palette = new byte[0x100], _oam = new byte[0x400];
    private readonly byte[] _r = new byte[8], _rOuter = new byte[8];

    /// <summary>
    /// E12.f: the mapper 12 register's nibble is taken when a CHR bank register is written (R0/R1 the low nibble, R2-R5 the high
    /// one), not applied to all banks at once. The player uploader (bank $20 $912B) writes $4567 twice, each time just before a
    /// bank register; only this reading gives the bodies (research/notes/T358-SPRITES.md, T358SpriteTests). Off by default:
    /// the earlier menu and font findings were made without it.
    /// </summary>
    public bool LatchedOuter { get; set; }
    private byte _select, _ctrl, _mask, _oamAddr, _buffer, _irqLatch, _irqCounter;
    private bool _irqReload, _irqEnabled, _irqLine, _horizontal, _vblank, _sprite0, _latch;
    private int _v, _t, _fineX, _strobe;
    private readonly byte[] _shift = new byte[2];
    private double _budget;
    private readonly string[] _trace = new string[4096];
    private long _traceCount;
    private ushort _lastPc;

    /// <summary>RAM address whose writes are logged in <see cref="WatchLog"/>; -1: none.</summary>
    public int WatchAddress { get; set; } = -1;
    /// <summary>Instruction address of a CPU read at WatchAddress in internal RAM, including indirect reads.</summary>
    public Action<ushort>? OnWatchRead { get; set; }
    /// <summary>E12.f: CPU RAM range whose writes are logged too.</summary>
    public int WatchFrom { get; set; }
    public int WatchTo { get; set; }
    public List<string> WatchLog { get; } = new();

    /// <summary>Keeps the last 4096 instructions for <see cref="Trace"/>.</summary>
    public bool Tracing { get; set; }

    /// <summary>E14.h.5: every write to $4000-$40FF as "frame pc bank address value" (sound research).</summary>
    public List<string>? ApuLog { get; set; }

    public IEnumerable<string> Trace() => Enumerable.Range(0, 4096).Select(i => _trace[(_traceCount + i) % 4096]).Where(t => t != null);

    public T358Machine(byte[] file) : this(file, ExpectedSha256) { }

    /// <summary>E28.f: explicit opt-in for the RU R5 CPU experiments. The default constructor still requires the E12 file.</summary>
    public static T358Machine LoadR5(byte[] file) =>
        new(file, "57cb922e1859362a3d581c15dcef511f09fc3504488b30c8db2c76cd5008b4fe");

    private T358Machine(byte[] file, string sha256)
    {
        if (Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant() != sha256) throw new InvalidDataException("Not the expected T358 file.");
        _prg = file.AsSpan(16, PrgSize).ToArray();
        _chr = file.AsSpan(16 + PrgSize).ToArray();
        _r[0] = 0; _r[1] = 2; _r[2] = 4; _r[3] = 5; _r[4] = 6; _r[5] = 7; _r[6] = 0; _r[7] = 1;
        Cpu = new Cpu6502(this) { Extended = true };
        Cpu.Reset();
    }

    public Cpu6502 Cpu { get; }

    /// <summary>NES colour indices of the last frame, 256 x 240.</summary>
    public byte[] Frame { get; } = new byte[256 * 240];

    /// <summary>Pad bytes (A B Select Start Up Down Left Right = bits 0-7, the shift order).</summary>
    public byte[] Pads { get; } = new byte[2];
    public long Frames { get; private set; }
    public byte Outer { get; private set; }

    /// <summary>$401C: the CPU runs without using up time (fast loads).</summary>
    public bool Turbo { get; private set; }
    public ReadOnlySpan<byte> Ram => _ram;
    /// <summary>E12.f: sprite memory (planar: Y[256], tile[256], attribute[256], X[256]) and palette RAM ($3F00-$3FFF, values up to $FF).</summary>
    public ReadOnlySpan<byte> Oam => _oam;
    public ReadOnlySpan<byte> Palette => _palette;
    /// <summary>E22.c: name tables and attributes ($2000-$2FFF as stored, mirrored by <see cref="NameTableIndex"/>).</summary>
    public ReadOnlySpan<byte> Vram => _vram;
    /// <summary>E22.c: index into <see cref="Vram"/> of PPU address <paramref name="address"/> ($2000-$2FFF) under the current mirroring.</summary>
    public int NameTableIndex(int address) => NameTable(address);
    /// <summary>E22.c: CHR file offset (after the PRG) of background tile byte <paramref name="offset"/> of table <paramref name="table"/> now.</summary>
    public int BackgroundChrOffset(int table, int offset) => ChrOffset(table, offset);
    /// <summary>E22.c: PPU control and scroll (t) registers.</summary>
    public (int Ctrl, int T, int FineX) Scroll => (_ctrl, _t, _fineX);
    /// <summary>E12.f: writes through $2007 to PPU $4000-$FFFF (v), last value per address; $A000-$BFFF holds the uploaded sprite tiles.</summary>
    public byte[] ExtraPpu { get; } = new byte[0x10000];
    /// <summary>E12.f: called before every instruction (research breakpoints).</summary>
    public Action<T358Machine>? OnStep { get; set; }

    /// <summary>E12.f: RGB of each palette value as defined through $401B (groups of four writes: value, R, G, B).</summary>
    public byte[] Colours { get; } = new byte[256 * 3];
    private int _colourStep, _colourIndex;
    public ReadOnlySpan<byte> Wram => _wram;

    /// <summary>Writes CPU RAM ($0000-$1FFF): configured experiments such as a short clock; not a menu-reachable state.</summary>
    public void Poke(int address, byte value) => _ram[address & 0x1FFF] = value;

    /// <summary>Accesses to addresses this machine does not model: "W4567" → count (writes) or "R401B" (reads).</summary>
    public SortedDictionary<string, int> UnknownIo { get; } = new();

    /// <summary>Values written to the mapper 12 register, with counts.</summary>
    public SortedDictionary<int, int> OuterValues { get; } = new();

    public int PrgBank(int window) => window switch
    {
        0 => (_select & 0x40) == 0 ? _r[6] : 254,
        1 => _r[7],
        2 => (_select & 0x40) == 0 ? 254 : _r[6],
        _ => 255,
    };

    public void RunFrame()
    {
        bool rendering() => (_mask & 0x18) != 0;
        // Vertical blank (20 lines), pre-render, 240 visible lines, the post-render and extra lines.
        _vblank = true;
        if ((_ctrl & 0x80) != 0) Cpu.Nmi();
        for (int i = 0; i < 20; i++) RunLine();
        _vblank = _sprite0 = false;
        if (rendering()) _v = _t;
        for (int y = 0; y < 240; y++)
        {
            if (!SkipPixels) RenderLine(y);
            if (rendering())
            {
                if (_oam[0] + 1 <= y && y < _oam[0] + 9 && _oam[0] < 0xEF) _sprite0 = true;
                ClockIrq();
                NextLine();
            }
            RunLine();
        }
        for (int i = 0; i < 1 + ExtraLines; i++) RunLine();
        Frames++;
    }

    private void RunLine()
    {
        _budget += CyclesPerLine;
        int turboSteps = 0;
        while (_budget > 0)
        {
            if (_irqLine) Cpu.Irq();
            if (Cpu.PC < 0x6000) throw new InvalidOperationException($"PC ${Cpu.PC:X4}: execution outside ROM and $6000 RAM.");
            if (Tracing) Record();
            OnStep?.Invoke(this);
            _lastPc = Cpu.PC;
            Cpu.Step();
            if (!Turbo) _budget -= CyclesPerInstruction;
            else if (++turboSteps > 20_000_000) throw new InvalidOperationException("Turbo ($401C) does not end.");
        }
    }

    private void Record()
    {
        ushort pc = Cpu.PC;
        byte b(int i) => pc + i is >= 0x2000 and < 0x6000 ? (byte)0 : Read((ushort)(pc + i));
        _trace[_traceCount++ % 4096] = $"{pc:X4}: {b(0):X2} {b(1):X2} {b(2):X2}  A={Cpu.A:X2} X={Cpu.X:X2} Y={Cpu.Y:X2} Z={Cpu.Z:X2} P={Cpu.P:X2} S={Cpu.S:X2} bank={PrgBank(0):X2},{PrgBank(1):X2},{PrgBank(2):X2}";
    }

    private void ClockIrq()
    {
        if (_irqCounter == 0 || _irqReload) { _irqCounter = _irqLatch; _irqReload = false; }
        else _irqCounter--;
        if (_irqCounter == 0 && _irqEnabled) _irqLine = true;
    }

    private void NextLine()
    {
        // End of line: vertical increment, then horizontal bits from t.
        if ((_v & 0x7000) != 0x7000) _v += 0x1000;
        else
        {
            _v &= ~0x7000;
            int y = (_v & 0x03E0) >> 5;
            if (y == 29) { y = 0; _v ^= 0x0800; }
            else if (y == 31) y = 0;
            else y++;
            _v = (_v & ~0x03E0) | (y << 5);
        }
        _v = (_v & ~0x041F) | (_t & 0x041F);
    }

    /// <summary>CHR file offset (after the PRG) of the background tile shown in each 8 x 8 cell of the last frame (E15.b: the font's tiles).</summary>
    public int[] BackgroundChr { get; } = new int[30 * 32];

    private void RenderLine(int y)
    {
        RenderLineCore(y);
        Span<byte> line = Frame.AsSpan(y * 256, 256);
        line.CopyTo(FrameRaw.AsSpan(y * 256, 256));
        for (int x = 0; x < 256; x++) line[x] &= 0x3F;
    }

    private void RenderLineCore(int y)
    {
        Span<byte> line = Frame.AsSpan(y * 256, 256);
        line.Fill(_palette[0]);
        Span<bool> opaque = stackalloc bool[256];
        if ((_mask & 0x08) != 0)
        {
            int table = (_ctrl >> 4) & 1, fineY = (_v >> 12) & 7;
            for (int x = 0; x < 256; x++)
            {
                int sx = (_v & 0x1F) * 8 + _fineX + x + (((_v >> 10) & 1) << 8);
                int nt = ((_v >> 11) & 1) * 2 | ((sx >> 8) & 1);
                int tx = (sx & 0xFF) >> 3, ty = (_v >> 5) & 0x1F;
                byte tile = _vram[NameTable(0x2000 | nt << 10 | ty << 5 | tx)];
                byte attr = _vram[NameTable(0x23C0 | nt << 10 | (ty >> 2) << 3 | tx >> 2)];
                int pal = (attr >> (((ty & 2) << 1) | (tx & 2))) & 3; int c = Pixel(table, tile, fineY, 7 - (sx & 7));
                if (((sx & 7) == 0 || x == 0) && (y >> 3) < 30) BackgroundChr[(y >> 3) * 32 + (x >> 3)] = ChrOffset(table, tile << 5);
                if (c != 0) { line[x] = _palette[(pal << 4 | c) & 0x7F]; opaque[x] = true; }
            }
        }
        if ((_mask & 0x10) == 0 || HideSprites) return;
        if (PlanarSprites) { RenderPlanarSprites(y, line, opaque); return; }
        int height = (_ctrl & 0x20) != 0 ? 16 : 8;
        Span<bool> taken = stackalloc bool[256];
        for (int i = 0; i < 256; i++)
        {
            int row = y - 1 - _oam[i * 4];
            if (row < 0 || row >= height) continue;
            byte tile = _oam[i * 4 + 1], at = _oam[i * 4 + 2], sx = _oam[i * 4 + 3];
            if ((at & 0x80) != 0) row = height - 1 - row;
            int table = height == 16 ? tile & 1 : (_ctrl >> 3) & 1, t = height == 16 ? (tile & 0xFE) | row >> 3 : tile;
            for (int k = 0; k < 8 && sx + k < 256; k++)
            {
                int c = Pixel(table, t, row & 7, (at & 0x40) != 0 ? k : 7 - k);
                if (c == 0 || taken[sx + k]) continue;
                taken[sx + k] = true;
                if ((at & 0x20) == 0 || !opaque[sx + k]) line[sx + k] = _palette[(0x40 | (at & 3) << 4 | c) & 0x7F];
            }
        }
    }

    /// <summary>
    /// E12.f: the 1024-byte OAM is planar (Y[256], tile[256], attribute[256], X[256]); sprite patterns are the 32-byte tiles the
    /// game uploads to PPU $A000 + tile x 32; the attribute's low nibble selects palette row $40 + n x 16 (bit 6 flip X, bit 7 flip
    /// Y, bit 5 behind the background as usual). Matches the hack's own pictures in the emulator it was made for.
    /// Pixels are palette RAM values (may exceed $3F) in <see cref="FrameRaw"/>, RGB through <see cref="Colours"/>;
    /// <see cref="Frame"/> keeps the low 6 bits.
    /// </summary>
    public bool PlanarSprites { get; set; }
    public byte[] FrameRaw { get; } = new byte[256 * 240];

    private void RenderPlanarSprites(int y, Span<byte> line, Span<bool> opaque)
    {
        Span<bool> taken = stackalloc bool[256];
        for (int i = 0; i < 256; i++)
        {
            int row = y - 1 - _oam[i];
            if (row < 0 || row >= 8) continue;
            byte tile = _oam[0x100 + i], at = _oam[0x200 + i], sx = _oam[0x300 + i];
            if ((at & 0x80) != 0) row = 7 - row;
            for (int k = 0; k < 8 && sx + k < 256; k++)
            {
                int bit = (at & 0x40) != 0 ? k : 7 - k, a = 0xA000 + tile * 32 + row;
                int c = ((ExtraPpu[a] >> bit) & 1) | ((ExtraPpu[a + 8] >> bit) & 1) << 1 | ((ExtraPpu[a + 16] >> bit) & 1) << 2 | ((ExtraPpu[a + 24] >> bit) & 1) << 3;
                if (c == 0 || taken[sx + k]) continue;
                taken[sx + k] = true;
                if ((at & 0x20) == 0 || !opaque[sx + k]) line[sx + k] = _palette[(0x40 + (at & 0x0F) * 16 + c) & 0xFF];
            }
        }
    }

    // Header byte 13 bit 1: 32-byte tiles, two 8 KiB tables at PPU $0000 and $8000; an MMC3 bank is 2 KiB. $4100-$5FFF:
    // low nibble = outer bits of the table at $0000, high nibble = of the table at $8000 (T358.md).
    private int ChrOffset(int table, int offset)
    {
        int unit = offset >> 11, half = (_select & 0x80) != 0 ? table ^ 1 : table;
        int bank = half == 0 ? (_r[unit >> 1] & 0xFE) | (unit & 1) : _r[2 + unit];
        int outer = LatchedOuter ? _rOuter[half == 0 ? unit >> 1 : 2 + unit] : table == 0 ? Outer & 0x0F : Outer >> 4;
        return ((outer << 8 | bank) << 11 | (offset & 0x7FF)) & (_chr.Length - 1);
    }

    private byte ReadChr(int table, int offset) => _chr[ChrOffset(table, offset & 0x1FFF)];

    // Pixel of a 32-byte tile. The plane order (0, 1 then 2, 3, 16 bytes each) is an assumption, for viewing only.
    private int Pixel(int table, int tile, int row, int bit)
    {
        int a = tile << 5 | row;
        return ((ReadChr(table, a) >> bit) & 1) | ((ReadChr(table, a + 8) >> bit) & 1) << 1 | ((ReadChr(table, a + 16) >> bit) & 1) << 2 | ((ReadChr(table, a + 24) >> bit) & 1) << 3;
    }

    private int NameTable(int a) => _horizontal ? ((a >> 1) & 0x400) | (a & 0x3FF) : a & 0x7FF;

    private void Unknown(string kind, ushort address)
    {
        string key = $"{kind}{address:X4}";
        UnknownIo[key] = UnknownIo.TryGetValue(key, out int n) ? n + 1 : 1;
    }

    public byte Read(ushort address)
    {
        if (address < 0x2000)
        {
            if (address == WatchAddress) OnWatchRead?.Invoke(_lastPc);
            return _ram[address];
        }
        if (address >= 0x8000) return _prg[PrgBank((address - 0x8000) >> 13) * 0x2000 + (address & 0x1FFF)];
        if (address >= 0x6000) return _wram[address & 0x1FFF];
        if (address < 0x4000)
        {
            switch (address & 7)
            {
                case 2:
                    byte s = (byte)((_vblank ? 0x80 : 0) | (_sprite0 ? 0x40 : 0));
                    _vblank = false;
                    _latch = false;
                    return s;
                case 4: return _oam[_oamAddr];
                case 7:
                    int a = _v & 0xFFFF;
                    byte old = _buffer;
                    if (a is >= 0x8000 and < 0xA000) _buffer = ReadChr(1, a);
                    else if ((a & 0x3FFF) >= 0x3F00) { old = _palette[a & 0xFF]; _buffer = _vram[NameTable(a)]; }
                    else _buffer = (a & 0x3FFF) < 0x2000 ? ReadChr(0, a) : _vram[NameTable(a)];
                    _v = (_v + ((_ctrl & 4) != 0 ? 32 : 1)) & 0xFFFF;
                    return old;
                default: return 0;
            }
        }
        if (address == 0x4016 || address == 0x4017)
        {
            int p = address & 1;
            if (_strobe != 0) return (byte)(0x40 | (Pads[p] & 1));
            byte bit = (byte)(_shift[p] & 1);
            _shift[p] = (byte)(_shift[p] >> 1 | 0x80);
            return (byte)(0x40 | bit);
        }
        if (address != 0x4015) Unknown("R", address);
        return 0;
    }

    public void Write(ushort address, byte value)
    {
        if (address < 0x2000)
        {
            if (address == WatchAddress || (address >= WatchFrom && address < WatchTo)) WatchLog.Add($"frame {Frames} pc={Cpu.PC:X4} op@{_lastPc:X4} ${address:X4}={value:X2} bank={PrgBank(0):X2},{PrgBank(1):X2}");
            _ram[address] = value;
            return;
        }
        if (address >= 0x8000) { WriteMmc3(address, value); return; }
        if (address >= 0x6000)
        {
            if (address == WatchAddress || (address >= WatchFrom && address < WatchTo)) WatchLog.Add($"frame {Frames} pc={Cpu.PC:X4} op@{_lastPc:X4} ${address:X4}={value:X2} bank={PrgBank(0):X2},{PrgBank(1):X2}");
            _wram[address & 0x1FFF] = value;
            return;
        }
        if (address >= 0x4100)
        {
            Outer = value;
            OuterValues[value] = OuterValues.TryGetValue(value, out int n) ? n + 1 : 1;
            return;
        }
        if (address < 0x4000) { WritePpu(address & 7, value); return; }
        if (ApuLog != null && address != 0x4014 && address != 0x4016 && ApuLog.Count < 2_000_000)
            ApuLog.Add($"{Frames} {Cpu.PC:X4} {PrgBank(0):X2},{PrgBank(1):X2} {address:X4} {value:X2}");
        if (address == 0x4014) { for (int i = 0; i < 0x400; i++) _oam[(_oamAddr + i) & 0x3FF] = Read((ushort)((value << 8) + i)); return; }
        if (address == 0x4016)
        {
            _strobe = value & 1;
            if (_strobe != 0) Pads.CopyTo(_shift, 0);
            return;
        }
        if (address == 0x401C) { Turbo = value != 0; return; }
        if (address == 0x401B)
        {
            // E12.f: colour definitions, groups of four writes: palette value, R, G, B (bank $18 $804C/$8122).
            if (_colourStep == 0) _colourIndex = value;
            else Colours[_colourIndex * 3 + _colourStep - 1] = value;
            _colourStep = (_colourStep + 1) & 3;
        }
        if (address > 0x4017) Unknown("W", address);
    }

    private void WritePpu(int register, byte value)
    {
        switch (register)
        {
            case 0:
                bool nmi = (_ctrl & 0x80) == 0 && (value & 0x80) != 0 && _vblank;
                _ctrl = value;
                _t = (_t & ~0x0C00) | (value & 3) << 10;
                if (nmi) Cpu.Nmi();
                break;
            case 1: _mask = value; break;
            case 3: _oamAddr = value; break;
            case 4: _oam[_oamAddr++] = value; break;
            case 5:
                if (!_latch) { _t = (_t & ~0x1F) | value >> 3; _fineX = value & 7; }
                else _t = (_t & ~0x73E0) | (value & 7) << 12 | (value & 0xF8) << 2;
                _latch = !_latch;
                break;
            case 6:
                if (!_latch) _t = (_t & 0xFF) | value << 8;
                else { _t = (_t & 0xFF00) | value; _v = _t; }
                _latch = !_latch;
                break;
            case 7:
                int a = _v & 0x3FFF;
                if (_v < 0x4000 && a >= 0x3F00) _palette[a & 0xFF] = value;
                else if (_v < 0x4000 && a >= 0x2000) _vram[NameTable(a)] = value;
                else if (_v >= 0x2000) { Unknown("V", (ushort)(_v & 0xFF00)); ExtraPpu[_v & 0xFFFF] = value; }
                _v = (_v + ((_ctrl & 4) != 0 ? 32 : 1)) & 0xFFFF;
                break;
        }
    }

    private void WriteMmc3(ushort address, byte value)
    {
        switch (address & 0xE001)
        {
            case 0x8000: _select = value; break;
            case 0x8001:
                _r[_select & 7] = value;
                _rOuter[_select & 7] = (byte)((_select & 7) < 2 ? Outer & 0x0F : Outer >> 4);
                break;
            case 0xA000: _horizontal = (value & 1) != 0; break;
            case 0xC000: _irqLatch = value; break;
            case 0xC001: _irqReload = true; break;
            case 0xE000: _irqEnabled = _irqLine = false; break;
            case 0xE001: _irqEnabled = true; break;
        }
    }
}
