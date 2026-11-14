namespace Kunio.Nes.Oracle;

/// <summary>
/// The CPU-visible part of the PPU that screen loaders use, for subroutine tests: PPUCTRL
/// ($2000, only the VRAM increment and the NMI enable bit), the $2006 address latch reset by
/// $2002, $2007 writes and buffered $2007 reads. Pattern reads go to CHR ROM through the MMC3
/// CHR registers; name-table/palette reads return unknown unless the address was written in
/// this run. The read buffer starts as a known 0 (loaders discard the first, buffered read). Status ($2002) reads return 0 and are meant only for the latch reset — code
/// that polls the status value is not supported. No rendering, OAM, scrolling or timing.
/// </summary>
public sealed class MiniPpu
{
    private readonly byte[] _chr;
    private readonly byte[] _vram = new byte[0x1000];
    private readonly bool[] _vramKnown = new bool[0x1000];
    private readonly byte[] _palette = new byte[0x20];
    private readonly bool[] _paletteKnown = new bool[0x20];
    private bool _latch;
    private bool _bufferKnown = true;                                     // starts as 0: the first read after $2006 is the dummy read

    public MiniPpu(byte[] chr) => _chr = chr ?? throw new ArgumentNullException(nameof(chr));

    public byte Control { get; private set; }
    public int Address { get; private set; }
    public byte Buffer { get; private set; }
    public bool NmiEnabled => (Control & 0x80) != 0;

    /// <summary>Returns false when the value depends on state this model does not know.</summary>
    public bool TryRead(int register, Mmc3 mapper, out byte value)
    {
        value = 0;
        switch (register & 7)
        {
            case 2:
                _latch = false;
                return true;
            case 7:
                value = Buffer;
                bool known = _bufferKnown;
                int a = Address & 0x3FFF;
                if (a >= 0x3F00)
                {
                    int p = PaletteIndex(a);
                    value = _palette[p];                                     // palette reads are not buffered
                    known = _paletteKnown[p];
                    _bufferKnown = false;
                }
                else _bufferKnown = TryFetch(a, mapper, out _);
                if (a < 0x3F00) Buffer = LastFetch;
                Address = (Address + Increment) & 0x7FFF;
                return known;
            default:
                return false;
        }
    }

    public void Write(int register, byte value)
    {
        switch (register & 7)
        {
            case 0:
                Control = value;
                break;
            case 6:
                Address = _latch ? (Address & 0x7F00) | value : ((value & 0x3F) << 8) | (Address & 0xFF);
                _latch = !_latch;
                break;
            case 7:
                int a = Address & 0x3FFF;
                if (a >= 0x3F00) { int p = PaletteIndex(a); _palette[p] = value; _paletteKnown[p] = true; }
                else if (a >= 0x2000) { _vram[a & 0x0FFF] = value; _vramKnown[a & 0x0FFF] = true; }
                Address = (Address + Increment) & 0x7FFF;
                break;
        }
    }

    private int Increment => (Control & 0x04) != 0 ? 32 : 1;

    private byte LastFetch { get; set; }

    private bool TryFetch(int a, Mmc3 mapper, out byte value)
    {
        value = 0;
        if (a >= 0x2000)
        {
            value = _vram[a & 0x0FFF];
            LastFetch = value;
            return _vramKnown[a & 0x0FFF];
        }
        int? bank = ChrBank(a, mapper);
        if (bank is null) { LastFetch = 0; return false; }
        value = _chr[((bank.Value << 10) | (a & 0x3FF)) % _chr.Length];
        LastFetch = value;
        return true;
    }

    /// <summary>1 KiB CHR bank for pattern address <paramref name="a"/> (MMC3 R0..R5, $8000 bit 7 inversion).</summary>
    private static int? ChrBank(int a, Mmc3 mapper)
    {
        if (mapper.BankSelect is not int select) return null;
        if ((select & 0x80) != 0) a ^= 0x1000;
        int? r;
        if (a < 0x0800) { r = mapper.Register(0); return r is int r0 ? (r0 & 0xFE) | (a >> 10) : null; }
        if (a < 0x1000) { r = mapper.Register(1); return r is int r1 ? (r1 & 0xFE) | ((a >> 10) & 1) : null; }
        r = mapper.Register(2 + ((a >> 10) & 3));
        return r;
    }

    private static int PaletteIndex(int a)
    {
        int p = a & 0x1F;
        return (p & 0x13) == 0x10 ? p & 0x0F : p;
    }
}
