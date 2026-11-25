namespace Kunio.Nes.Oracle;

/// <summary>Where an unknown read came from.</summary>
[Flags]
public enum UnknownSource
{
    None = 0,
    Ram = 1,
    Ppu = 2,
    Controller = 4,
    Apu = 8,
    PrgRam = 16,
    PrgMapping = 32,
}

/// <summary>One CPU-visible bus write.</summary>
public readonly record struct BusWrite(ushort Address, byte Value);

/// <summary>
/// CPU address space of an MMC3 cartridge with "known value" tracking.
/// Every read that returns data the oracle cannot know (uninitialised RAM,
/// PPU/APU/controller registers, unknown PRG mapping) sets <see cref="UnknownRead"/>.
/// The PPU and APU are not emulated; their register writes are only recorded.
/// </summary>
public sealed class NesBus : ICpuBus
{
    private readonly byte[] _ram = new byte[0x800];
    private readonly bool[] _ramKnown = new bool[0x800];
    private readonly byte[] _prgRam = new byte[0x2000];
    private readonly bool[] _prgRamKnown = new bool[0x2000];

    public NesBus(NesRomImage rom)
        : this(rom.Prg)
    {
        if (rom.Mapper != 4)
        {
            throw new NotSupportedException($"Mapper {rom.Mapper} is not supported by the oracle.");
        }
    }

    public NesBus(byte[] prg) => Mapper = new Mmc3(prg);

    public Mmc3 Mapper { get; }

    /// <summary>Optional CPU-visible PPU model; without it every PPU register read is unknown.</summary>
    public MiniPpu? Ppu { get; set; }

    /// <summary>True when any read since the last reset of this flag returned unknown data.</summary>
    public bool UnknownRead { get; set; }

    /// <summary>Accumulated sources of unknown reads; cleared by the caller together with <see cref="UnknownRead"/>.</summary>
    public UnknownSource UnknownSources { get; set; }

    /// <summary>
    /// The PPU open bus (I/O latch): the last value written to a PPU register, returned by reads of the write-only
    /// registers. -1: unknown (no write yet; such reads are unknown). Decay and the refill by $2002/$2004/$2007 reads
    /// are not modelled. Mesen agrees for 07:E77E reading $2CB6 after the NMI's <c>STA $2000</c> (E4.12).
    /// </summary>
    public int PpuOpenBus { get; set; } = -1;

    /// <summary>The CPU address of the last PPU register read whose value is unknown (-1: none).</summary>
    public int LastUnknownPpuAddress { get; set; } = -1;

    private void Unknown(UnknownSource source)
    {
        UnknownRead = true;
        UnknownSources |= source;
    }

    /// <summary>When true, every CPU write is appended to <see cref="Writes"/>.</summary>
    public bool RecordWrites { get; set; }

    public List<BusWrite> Writes { get; } = new();

    /// <summary>
    /// When true, sprite DMA triggered by a $4014 write runs at the next
    /// <see cref="RunPendingDma"/> call instead of immediately. Mesen logs the
    /// 256 $2004 writes under the instruction that follows the $4014 store.
    /// </summary>
    public bool DeferDma { get; set; }

    private int? _pendingDmaPage;

    /// <summary>Runs a deferred sprite DMA, if any.</summary>
    public void RunPendingDma()
    {
        if (_pendingDmaPage is int page)
        {
            _pendingDmaPage = null;
            OamDma((byte)page);
        }
    }

    /// <summary>Optional source for $4016/$4017 reads (controller ports). Null means unknown.</summary>
    public Func<ushort, byte?>? InputPort { get; set; }

    public ReadOnlySpan<byte> Ram => _ram;

    public byte PeekRam(int address) => _ram[address & 0x7FF];

    public bool IsRamKnown(int address) => _ramKnown[address & 0x7FF];

    /// <summary>Sets internal RAM and marks it known (test setup; not a CPU write).</summary>
    public void PokeRam(int address, byte value)
    {
        _ram[address & 0x7FF] = value;
        _ramKnown[address & 0x7FF] = true;
    }

    public void LoadRam(ReadOnlySpan<byte> image)
    {
        if (image.Length != _ram.Length)
        {
            throw new ArgumentException("RAM image must be 2048 bytes.", nameof(image));
        }

        image.CopyTo(_ram);
        Array.Fill(_ramKnown, true);
    }

    public byte Read(ushort address)
    {
        if (address < 0x2000)
        {
            int i = address & 0x7FF;
            if (!_ramKnown[i]) Unknown(UnknownSource.Ram);
            return _ram[i];
        }

        if (address < 0x4000)
        {
            // $2000/$2001/$2003/$2005/$2006 are write-only: the CPU reads the PPU open bus (E4.12).
            if (((1 << (address & 7)) & 0x6B) != 0 && PpuOpenBus >= 0) return (byte)PpuOpenBus;
            if (Ppu is not null && Ppu.TryRead(address, Mapper, out byte ppuValue)) return ppuValue;
            LastUnknownPpuAddress = address;
            Unknown(UnknownSource.Ppu); // PPU registers are not emulated (or the value is not known).
            return 0;
        }

        if (address == 0x4016 || address == 0x4017)
        {
            byte? v = InputPort?.Invoke(address);
            if (v is null) Unknown(UnknownSource.Controller);
            return v ?? 0;
        }

        if (address < 0x6000)
        {
            Unknown(UnknownSource.Apu); // APU status / open bus.
            return 0;
        }

        if (address < 0x8000)
        {
            int i = address - 0x6000;
            if (!_prgRamKnown[i]) Unknown(UnknownSource.PrgRam);
            return _prgRam[i];
        }

        if (!Mapper.TryRead(address, out byte value))
        {
            Unknown(UnknownSource.PrgMapping);
        }

        return value;
    }

    public void Write(ushort address, byte value)
    {
        if (RecordWrites)
        {
            Writes.Add(new BusWrite(address, value));
        }

        if (address < 0x2000)
        {
            int i = address & 0x7FF;
            if (_journalMapper is not null) _journal.Add((false, i, _ram[i], _ramKnown[i]));
            _ram[i] = value;
            _ramKnown[i] = true;
        }
        else if (address < 0x4000)
        {
            PpuOpenBus = value;
            Ppu?.Write(address, value);
        }
        else if (address == 0x4014)
        {
            if (DeferDma) _pendingDmaPage = value;
            else OamDma(value);
        }
        else if (address >= 0x6000 && address < 0x8000)
        {
            if (_journalMapper is not null) _journal.Add((true, address - 0x6000, _prgRam[address - 0x6000], _prgRamKnown[address - 0x6000]));
            _prgRam[address - 0x6000] = value;
            _prgRamKnown[address - 0x6000] = true;
        }
        else if (address >= 0x8000)
        {
            Mapper.WriteRegister(address, value);
        }
    }

    /// <summary>Sprite DMA: 256 reads from page <paramref name="page"/>, each written to $2004.</summary>
    private void OamDma(byte page)
    {
        int baseAddr = page << 8;
        for (int i = 0; i < 256; i++)
        {
            byte v = Read((ushort)(baseAddr + i));
            if (RecordWrites)
            {
                Writes.Add(new BusWrite(0x2004, v));
            }
        }
    }

    // ---- Undo journal (trace replay rolls back steps it cannot verify) ----

    private readonly List<(bool PrgRam, int Index, byte Old, bool OldKnown)> _journal = new();
    private Mmc3State? _journalMapper;

    /// <summary>Starts recording undo information for subsequent writes.</summary>
    public void BeginJournal()
    {
        _journal.Clear();
        _journalMapper = Mapper.Save();
    }

    /// <summary>Stops journaling and discards undo information.</summary>
    public void EndJournal()
    {
        _journal.Clear();
        _journalMapper = null;
    }

    /// <summary>Reverts every write since <see cref="BeginJournal"/>.</summary>
    public void Rollback()
    {
        _pendingDmaPage = null;
        for (int i = _journal.Count - 1; i >= 0; i--)
        {
            var (prgRam, index, old, oldKnown) = _journal[i];
            if (prgRam)
            {
                _prgRam[index] = old;
                _prgRamKnown[index] = oldKnown;
            }
            else
            {
                _ram[index] = old;
                _ramKnown[index] = oldKnown;
            }
        }

        _journal.Clear();
        if (_journalMapper is not null)
        {
            Mapper.Restore(_journalMapper);
        }
    }
}
