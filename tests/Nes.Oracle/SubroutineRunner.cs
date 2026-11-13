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

    /// <param name="entry">CPU address of the subroutine.</param>
    /// <param name="ram">2048-byte RAM image; updated in place with the result.</param>
    /// <param name="registers">Registers on entry.</param>
    /// <param name="bankSelect">MMC3 $8000 value (only bit 6, PRG mode, matters).</param>
    /// <param name="r6">MMC3 R6 physical 8 KiB bank.</param>
    /// <param name="r7">MMC3 R7 physical 8 KiB bank.</param>
    /// <summary>Sources of unknown reads in the last <see cref="Call"/>.</summary>
    public UnknownSource LastUnknownSources { get; private set; }

    public SubroutineResult Call(ushort entry, byte[] ram, CpuRegisters registers, int bankSelect, int r6, int r7)
    {
        var bus = new NesBus(_rom) { RecordWrites = true };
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
        while (!(cpu.PC == ReturnSentinel && cpu.S == unchecked((byte)(entryS + 2))))
        {
            if (++executed > InstructionLimit)
            {
                throw new InvalidOperationException($"Subroutine ${entry:X4} exceeded {InstructionLimit} instructions.");
            }

            cpu.Step();
        }

        bus.Ram.CopyTo(ram);
        LastUnknownSources = bus.UnknownSources;
        return new SubroutineResult(
            new CpuRegisters(cpu.A, cpu.X, cpu.Y, cpu.P, cpu.S),
            executed,
            bus.UnknownRead,
            bus.Writes.ToArray());
    }
}

/// <param name="UnknownRead">True if the routine read PPU/APU/IO or unmapped data, so the result depends on hardware not modelled.</param>
public sealed record SubroutineResult(CpuRegisters Registers, long Instructions, bool UnknownRead, BusWrite[] Writes);
