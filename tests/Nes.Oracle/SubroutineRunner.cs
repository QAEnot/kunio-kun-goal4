namespace Kunio.Nes.Oracle;

/// <summary>CPU registers passed to and returned from an original subroutine.</summary>
public record struct CpuRegisters(byte A, byte X, byte Y, byte P = Cpu6502.FlagI | Cpu6502.FlagU, byte S = 0xFD);

/// <summary>
/// Calls one original subroutine from the ROM on a fully known RAM image and
/// runs until it returns (RTS to a sentinel return address).
/// </summary>
public sealed class SubroutineRunner
{
    /// <summary>Sentinel return address; never executed.</summary>
    public const ushort ReturnSentinel = 0x0000;

    private readonly NesRomImage _rom;

    public SubroutineRunner(NesRomImage rom) => _rom = rom;

    /// <summary>Maximum instructions before the call is considered runaway.</summary>
    public int InstructionLimit { get; set; } = 1_000_000;

    /// <summary>
    /// Model the PPU registers with <see cref="MiniPpu"/> (pattern reads from the ROM's CHR).
    /// </summary>
    public bool Ppu { get; set; }

    /// <summary>
    /// Raise an NMI when the CPU reaches a branch to itself with PPUCTRL bit 7 set (a
    /// wait-for-vblank loop such as 07:ECBF). Requires <see cref="Ppu"/>.
    /// </summary>
    public bool NmiOnWaitLoop { get; set; }

    /// <summary>
    /// Raise an NMI when the CPU reaches one of these addresses with PPUCTRL bit 7 set, once per arrival (not again
    /// right after the handler's RTI returns there): for wait loops that are not a branch to itself, such as
    /// 07:D191 (<c>CMP $06D9 / BEQ</c>). Requires <see cref="Ppu"/>.
    /// </summary>
    public IReadOnlySet<ushort>? NmiAt { get; set; }

    /// <summary>
    /// Code of the waits in <see cref="NmiAt"/> that lie in a switchable bank ($8000-$BFFF): when an address has an entry,
    /// the NMI is raised there only if the bytes the CPU sees at it equal the entry (the wait's bank is mapped). Without
    /// it a wait such as 02:AE41 would also fire when bank 06 code passes $AE41.
    /// </summary>
    public IReadOnlyDictionary<ushort, byte[]>? NmiAtCode { get; set; }

    /// <summary>Source for $4016/$4017 reads (controller ports), as <see cref="NesBus.InputPort"/>; null = unknown.</summary>
    public Func<ushort, byte?>? InputPort { get; set; }

    /// <summary>PPUCTRL ($2000) written to the PPU model before the call (the game's value, e.g. its shadow $4C, so
    /// NMIs are enabled in code that waits without writing $2000 first). Requires <see cref="Ppu"/>.</summary>
    public byte? InitialPpuControl { get; set; }

    /// <summary>The PPU open bus at the call (see <see cref="NesBus.PpuOpenBus"/>); with <see cref="InitialPpuControl"/>
    /// it is that value (the $2000 write). Core's model of a main-code read is the <c>$4C</c> shadow (E4.12).</summary>
    public byte? InitialPpuOpenBus { get; set; }

    /// <summary>When set, the call ends as soon as the CPU reaches this address (before executing it);
    /// <see cref="LastStopped"/> tells whether that happened.</summary>
    public ushort? StopAt { get; set; }

    /// <summary>True when the last call ended at <see cref="StopAt"/>.</summary>
    public bool LastStopped { get; private set; }

    /// <summary>NMIs raised by <see cref="NmiOnWaitLoop"/> in the last call.</summary>
    public int LastNmiCount { get; private set; }

    /// <summary>Per entry of the last call's <see cref="SubroutineResult.Writes"/>: true when an NMI handler made it
    /// (from the NMI entry until the stack pointer is back at its level before the NMI: an RTI, or an exit that pulls
    /// the interrupt frame itself such as 07:FBCB).</summary>
    public IReadOnlyList<bool> LastWriteInNmi => _writeInNmi;
    private readonly List<bool> _writeInNmi = new();

    /// <param name="entry">CPU address of the subroutine.</param>
    /// <param name="ram">2048-byte RAM image; updated in place with the result.</param>
    /// <param name="registers">Registers on entry.</param>
    /// <param name="bankSelect">MMC3 $8000 value (only bit 6, PRG mode, matters).</param>
    /// <param name="r6">MMC3 R6 physical 8 KiB bank.</param>
    /// <param name="r7">MMC3 R7 physical 8 KiB bank.</param>
    /// <summary>Sources of unknown reads in the last <see cref="Call"/>.</summary>
    public UnknownSource LastUnknownSources { get; private set; }

    /// <summary>The CPU address of the last unknown PPU register read of the last call (-1: none).</summary>
    public int LastUnknownPpuAddress { get; private set; } = -1;

    /// <summary>The PPU model of the last call when <see cref="Ppu"/> is set.</summary>
    public MiniPpu? LastPpu { get; private set; }

    private static bool IsBranchToSelf(NesBus bus, ushort pc)
    {
        if (!bus.Mapper.TryRead(pc, out byte op) && pc >= 0x8000) return false;
        if (pc < 0x8000) return false;
        bool relative = (op & 0x1F) == 0x10;                                   // BPL BMI BVC BVS BCC BCS BNE BEQ
        return relative && bus.Mapper.TryRead((ushort)(pc + 1), out byte offset) && offset == 0xFE;
    }

    public SubroutineResult Call(ushort entry, byte[] ram, CpuRegisters registers, int bankSelect, int r6, int r7)
    {
        var bus = new NesBus(_rom) { RecordWrites = true, InputPort = InputPort };
        if (Ppu) bus.Ppu = new MiniPpu(_rom.Chr);
        if (InitialPpuControl is byte control) { bus.Ppu?.Write(0x2000, control); bus.PpuOpenBus = control; }
        if (InitialPpuOpenBus is byte openBus) bus.PpuOpenBus = openBus;
        LastNmiCount = 0;
        _writeInNmi.Clear();
        var nmiStack = new Stack<byte>();
        bus.LoadRam(ram);
        bus.Mapper.SetState(bankSelect, r6, r7);

        var cpu = new Cpu6502(bus)
        {
            A = registers.A,
            X = registers.X,
            Y = registers.Y,
            P = registers.P,
            S = registers.S,
        };

        // Emulate JSR from the sentinel: push (sentinel - 1).
        ushort ret = unchecked((ushort)(ReturnSentinel - 1));
        bus.PokeRam(0x100 | cpu.S, (byte)(ret >> 8));
        cpu.S--;
        bus.PokeRam(0x100 | cpu.S, (byte)ret);
        cpu.S--;
        byte entryS = cpu.S;
        cpu.PC = entry;

        long executed = 0;
        bool afterRti = false;
        LastStopped = false;
        while (!(cpu.PC == ReturnSentinel && cpu.S == unchecked((byte)(entryS + 2))))
        {
            if (StopAt is ushort stop && cpu.PC == stop)
            {
                LastStopped = true;
                break;
            }

            if (++executed > InstructionLimit)
            {
                throw new InvalidOperationException($"Subroutine ${entry:X4} exceeded {InstructionLimit} instructions (PC ${cpu.PC:X4}).");
            }

            if (NmiOnWaitLoop && bus.Ppu is { NmiEnabled: true } && IsBranchToSelf(bus, cpu.PC))
            {
                MarkWrites(bus, nmiStack.Count);
                nmiStack.Push(cpu.S);
                cpu.Nmi();
                LastNmiCount++;
                continue;
            }

            if (NmiAt is not null && !afterRti && bus.Ppu is { NmiEnabled: true } && NmiAt.Contains(cpu.PC) && WaitMapped(bus, cpu.PC))
            {
                MarkWrites(bus, nmiStack.Count);
                nmiStack.Push(cpu.S);
                cpu.Nmi();
                LastNmiCount++;
                continue;
            }

            afterRti = bus.Mapper.TryRead(cpu.PC, out byte opcode) && opcode == 0x40;
            cpu.Step();
            if (nmiStack.Count > 0 && cpu.S >= nmiStack.Peek()) { MarkWrites(bus, nmiStack.Count); nmiStack.Pop(); }
        }
        MarkWrites(bus, nmiStack.Count);

        bus.Ram.CopyTo(ram);
        if (bus.Ppu is not null) LastPpu = bus.Ppu;
        LastUnknownSources = bus.UnknownSources;
        LastUnknownPpuAddress = bus.LastUnknownPpuAddress;
        return new SubroutineResult(
            new CpuRegisters(cpu.A, cpu.X, cpu.Y, cpu.P, cpu.S),
            executed,
            bus.UnknownRead,
            bus.Writes.ToArray());
    }

    private void MarkWrites(NesBus bus, int nmiDepth)
    {
        while (_writeInNmi.Count < bus.Writes.Count) _writeInNmi.Add(nmiDepth > 0);
    }

    /// <summary>The main-loop waits of the game that lie in switchable banks, for <see cref="NmiAtCode"/>: 02:AE41
    /// (AE3D, <c>CMP $51 / BEQ</c>), 05:930D and 05:ACFC (menus 4 and $0D wait for the VRAM queue); 4 bytes each.</summary>
    public static IReadOnlyDictionary<ushort, byte[]> BankedWaits(NesRomImage rom)
    {
        ArgumentNullException.ThrowIfNull(rom);
        byte[] Code(int sourceBank, ushort address) => rom.Prg.AsSpan(sourceBank * 0x4000 + (address - 0x8000), 4).ToArray();
        return new Dictionary<ushort, byte[]> { [0xAE41] = Code(2, 0xAE41), [0x930D] = Code(5, 0x930D), [0xACFC] = Code(5, 0xACFC) };
    }

    private bool WaitMapped(NesBus bus, ushort pc)
    {
        if (NmiAtCode is null || !NmiAtCode.TryGetValue(pc, out byte[]? code)) return true;
        for (int i = 0; i < code.Length; i++)
            if (!bus.Mapper.TryRead((ushort)(pc + i), out byte b) || b != code[i]) return false;
        return true;
    }
}

/// <param name="UnknownRead">True if the routine read PPU/APU/IO or unmapped data, so the result depends on hardware not modelled.</param>
public sealed record SubroutineResult(CpuRegisters Registers, long Instructions, bool UnknownRead, BusWrite[] Writes);
