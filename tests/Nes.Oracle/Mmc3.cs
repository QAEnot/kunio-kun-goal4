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
        Array.Clear(_learned);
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

        if (_bankSelect is not int select)
        {
            return null;
        }

        bool swapped = (select & 0x40) != 0;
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
                Array.Clear(_learned);
                break;
            case 0x8001:
                if (_bankSelect is int select)
                {
                    _registers[select & 0x07] = value;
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

    public Mmc3State Save() => new(_bankSelect, (int?[])_registers.Clone(), (int?[])_learned.Clone(), IrqLatch, IrqEnabled);

    public void Restore(Mmc3State state)
    {
        _bankSelect = state.BankSelect;
        Array.Copy(state.Registers, _registers, 8);
        Array.Copy(state.Learned, _learned, 4);
        IrqLatch = state.IrqLatch;
        IrqEnabled = state.IrqEnabled;
    }
}

public sealed record Mmc3State(int? BankSelect, int?[] Registers, int?[] Learned, byte? IrqLatch, bool IrqEnabled);
