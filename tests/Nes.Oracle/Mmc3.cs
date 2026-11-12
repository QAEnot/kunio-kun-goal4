namespace Kunio.Nes.Oracle;

/// <summary>
/// MMC3 PRG banking model with explicit "unknown" state.
/// After a warm reset or at the start of a mid-game trace, register values are
/// not known; reads from a window whose bank cannot be determined are reported
/// as unknown instead of guessing. A window may be "learned" from an observed
/// emulator PRG offset; any later mapper write recomputes mappings from registers.
/// IRQ counter, CHR banking and mirroring are recorded but not emulated.
/// </summary>
public sealed class Mmc3
{
    private const int WindowSize = 0x2000;

    private readonly byte[] _prg;
    private readonly int _bankCount;
    private readonly int?[] _registers = new int?[8];
    private readonly int?[] _learned = new int?[4];
    private int? _bankSelect;
    private bool? _seededSwap;

    public Mmc3(byte[] prg)
    {
        if (prg.Length % WindowSize != 0 || prg.Length == 0)
        {
            throw new ArgumentException("PRG size must be a multiple of 8 KiB.", nameof(prg));
        }

        _prg = prg;
        _bankCount = prg.Length / WindowSize;
    }

    public int BankCount => _bankCount;

    public int? BankSelect => _bankSelect;

    public int? Register(int index) => _registers[index];

    public byte? IrqLatch { get; private set; }
    public bool IrqEnabled { get; private set; }

    /// <summary>Sets a fully known register state (for subroutine calls).</summary>
    public void SetState(int bankSelect, int r6, int r7)
    {
        _bankSelect = bankSelect & 0xFF;
        _registers[6] = r6;
        _registers[7] = r7;
        _seededSwap = null;
        Array.Clear(_learned);
    }

    /// <summary>
    /// Seeds the PRG mapping observed at the start of a capture: the $8000 bank
    /// mode (bit 6 of bank select) and R6/R7. The bank-select index stays
    /// unknown until the game writes $8000; an earlier $8001 invalidates R6/R7.
    /// </summary>
    public void SeedPrg(bool swapped, int r6, int r7)
    {
        _bankSelect = null;
        _seededSwap = swapped;
        _registers[6] = r6;
        _registers[7] = r7;
        Array.Clear(_learned);
    }

    /// <summary>
    /// Seeds from the physical 8 KiB bank in each CPU window ($8000/$A000/$C000/$E000).
    /// Returns false (and changes nothing) when the windows are not a valid MMC3 PRG layout.
    /// </summary>
    public bool TrySeedFromWindows(IReadOnlyList<int> banks)
    {
        if (banks.Count != 4 || banks[3] != _bankCount - 1) return false;
        if (banks.Any(b => b < 0 || b >= _bankCount)) return false;
        int secondLast = _bankCount - 2;
        // Both windows holding the second-last bank map identically in either mode;
        // the mode only matters after the next $8000 write, which sets it exactly.
        if (banks[2] == secondLast)
        {
            SeedPrg(false, banks[0], banks[1]);
            return true;
        }

        if (banks[0] == secondLast)
        {
            SeedPrg(true, banks[2], banks[1]);
            return true;
        }

        return false;
    }

    /// <summary>Records that CPU <paramref name="window"/> (0..3 for $8000/$A000/$C000/$E000) maps physical bank.</summary>
    public void Learn(int window, int physicalBank) => _learned[window] = physicalBank;

    /// <summary>Physical 8 KiB bank mapped at window 0..3, or null when unknown.</summary>
    public int? WindowBank(int window)
    {
        int? computed = ComputeWindow(window);
        return computed ?? _learned[window];
    }

    private int? ComputeWindow(int window)
    {
        int last = _bankCount - 1;
        int mask = _bankCount - 1;
        switch (window)
        {
            case 3:
                return last;
            case 1:
                return _registers[7] & mask;
        }

        bool swapped;
        if (_bankSelect is int select) swapped = (select & 0x40) != 0;
        else if (_seededSwap is bool seeded) swapped = seeded;
        else return null;

        bool r6Window = (window == 0) != swapped;
        return r6Window ? _registers[6] & mask : last - 1;
    }

    /// <summary>Reads PRG at CPU address $8000-$FFFF. Returns false when the mapping is unknown.</summary>
    public bool TryRead(ushort address, out byte value)
    {
        int window = (address - 0x8000) / WindowSize;
        int? bank = WindowBank(window);
        if (bank is not int b)
        {
            value = 0;
            return false;
        }

        value = _prg[(b * WindowSize) + (address & (WindowSize - 1))];
        return true;
    }

    /// <summary>PRG-relative offset for a CPU address, or null when unknown.</summary>
    public int? PrgOffset(ushort address)
    {
        if (address < 0x8000)
        {
            return null;
        }

        int window = (address - 0x8000) / WindowSize;
        return WindowBank(window) is int b ? (b * WindowSize) + (address & (WindowSize - 1)) : null;
    }

    public void WriteRegister(ushort address, byte value)
    {
        switch (address & 0xE001)
        {
            case 0x8000:
                _bankSelect = value;
                _seededSwap = null;
                Array.Clear(_learned);
                break;
            case 0x8001:
                if (_bankSelect is int select)
                {
                    _registers[select & 0x07] = value;
                }
                else
                {
                    // The unknown selected register may be R6 or R7. Keeping
                    // their old values would silently claim a stale mapping.
                    _registers[6] = null;
                    _registers[7] = null;
                }

                Array.Clear(_learned);
                break;
            case 0xC000:
                IrqLatch = value;
                break;
            case 0xE000:
                IrqEnabled = false;
                break;
            case 0xE001:
                IrqEnabled = true;
                break;
            default:
                // $A000 mirroring, $A001 PRG-RAM protect, $C001 IRQ reload: no effect on CPU-visible PRG.
                break;
        }
    }

    public Mmc3State Save() => new(_bankSelect, _seededSwap, (int?[])_registers.Clone(), (int?[])_learned.Clone(), IrqLatch, IrqEnabled);

    public void Restore(Mmc3State state)
    {
        _bankSelect = state.BankSelect;
        _seededSwap = state.SeededSwap;
        Array.Copy(state.Registers, _registers, 8);
        Array.Copy(state.Learned, _learned, 4);
        IrqLatch = state.IrqLatch;
        IrqEnabled = state.IrqEnabled;
    }
}

public sealed record Mmc3State(int? BankSelect, bool? SeededSwap, int?[] Registers, int?[] Learned, byte? IrqLatch, bool IrqEnabled);
