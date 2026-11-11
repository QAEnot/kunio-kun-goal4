namespace Kunio.Nes.Oracle;

/// <summary>A complete, uninterrupted mapped 06:9B95 call and its observed inputs.</summary>
public sealed record MotionReference(
    TraceExec Caller, IReadOnlyList<TraceExec> Body, TraceExec AfterReturn,
    byte[] InitialRam, bool[] KnownRam, IReadOnlyList<InferredRamInput> Inputs)
{
    public TraceExec Entry => Body[0];
    public TraceExec Return => Body[^1];
}

/// <summary>Value derived from CPU state transitions or an RMW old-value write, not a bus-read log.</summary>
public sealed record InferredRamInput(int Address, byte Value, int Line, string Origin);

public sealed class MotionReferenceReport
{
    public int Entries { get; set; }
    public List<MotionReference> Calls { get; } = new();
    public List<string> Excluded { get; } = new();
}

/// <summary>
/// Extracts inputs without assuming unknown RAM is zero. Only the audited
/// integrator instruction range is supported. Every result must subsequently
/// pass Verify, which advances CPU state autonomously through the whole call.
/// No register adoption, mapper learning or inference from Core is used there.
/// </summary>
public static class MotionReferenceExtractor
{
    public static MotionReferenceReport Extract(NesRomImage rom, IReadOnlyList<TraceExec> trace)
    {
        var report = new MotionReferenceReport();
        for (int start = 0; start < trace.Count; start++)
        {
            TraceExec entry = trace[start];
            if (entry.Pc != 0x9B95 || entry.PrgOffset != 0x19B95) continue;
            report.Entries++;
            try
            {
                if (start == 0) throw new InvalidDataException("Missing caller.");
                TraceExec caller = trace[start - 1];
                int callerOffset = Offset(rom, caller);
                if (rom.Prg[callerOffset] != 0x20 || rom.Prg[callerOffset + 1] != 0x95 ||
                    rom.Prg[callerOffset + 2] != 0x9B || caller.InstructionId + 1 != entry.InstructionId)
                    throw new InvalidDataException("Entry is not preceded by a recorded JSR $9B95.");
                if (entry.X > 13 || entry.S != unchecked((byte)(caller.S - 2)))
                    throw new InvalidDataException("Unsupported object index or caller stack.");

                int end = start;
                for (; end < trace.Count; end++)
                {
                    TraceExec row = trace[end];
                    if (row.Pc < 0x9B95 || row.Pc > 0x9CC8 || row.PrgOffset != row.Pc + 0x10000)
                        throw new InvalidDataException("Call interrupted, mapping changed, or execution left audited range.");
                    if (end > start && trace[end - 1].InstructionId + 1 != row.InstructionId)
                        throw new InvalidDataException("Instruction ID gap inside call.");
                    if (row.Pc == 0x9CC8) break;
                }
                if (end + 1 >= trace.Count)
                    throw new InvalidDataException("Truncated call or missing after-return snapshot.");
                TraceExec after = trace[end + 1];
                if (after.InstructionId != trace[end].InstructionId + 1 ||
                    after.Pc != unchecked((ushort)(caller.Pc + 3)) || after.S != caller.S)
                    throw new InvalidDataException("Return does not reach the recorded caller continuation.");

                var initial = new byte[0x800];
                var known = new bool[0x800];
                var shadow = new byte[0x800];
                var shadowKnown = new bool[0x800];
                var inputs = new List<InferredRamInput>();

                void Observe(int address, byte value, int line, string origin)
                {
                    if (address >= 0x2000) return; // ROM tables do not supply RAM input.
                    address &= 0x7FF;
                    if (shadowKnown[address])
                    {
                        if (shadow[address] != value)
                            throw new InvalidDataException($"Conflicting RAM evidence at ${address:X4}, line {line}.");
                        return;
                    }
                    initial[address] = shadow[address] = value;
                    known[address] = shadowKnown[address] = true;
                    inputs.Add(new InferredRamInput(address, value, line, origin));
                }

                // Actual JSR bus writes establish the real return stack, not a sentinel.
                ushort returnMinusOne = unchecked((ushort)(caller.Pc + 2));
                BusWrite[] expectedStack =
                {
                    new((ushort)(0x100 | caller.S), (byte)(returnMinusOne >> 8)),
                    new((ushort)(0x100 | unchecked((byte)(caller.S - 1))), (byte)returnMinusOne),
                };
                if (!caller.Writes.SequenceEqual(expectedStack))
                    throw new InvalidDataException("Caller JSR writes are missing or inconsistent.");
                foreach (BusWrite w in caller.Writes)
                    Observe(w.Address, w.Value, caller.Line, "recorded JSR stack write");

                for (int i = start; i < end; i++)
                {
                    TraceExec row = trace[i];
                    TraceExec next = trace[i + 1];
                    int offset = Offset(rom, row);
                    byte op = rom.Prg[offset];
                    int absolute = rom.Prg[offset + 1] | (rom.Prg[offset + 2] << 8);
                    int address = op switch
                    {
                        0xA5 => rom.Prg[offset + 1],
                        0xAD or 0x6D or 0x0E or 0x2E => absolute,
                        0xBD or 0x7D or 0xFD or 0xDE => (absolute + row.X) & 0xFFFF,
                        0xF9 => (absolute + row.Y) & 0xFFFF,
                        _ => -1,
                    };
                    if (address >= 0)
                    {
                        switch (op)
                        {
                            case 0xA5: case 0xAD: case 0xBD:
                                Observe(address, next.A, row.Line, "LDA result in next exec A");
                                break;
                            case 0x6D: case 0x7D:
                                Observe(address, unchecked((byte)(next.A - row.A - (row.P & 1))),
                                    row.Line, "ADC operand inferred from before/after A and carry");
                                break;
                            case 0xFD: case 0xF9:
                                Observe(address, unchecked((byte)(row.A - next.A - (1 - (row.P & 1)))),
                                    row.Line, "SBC operand inferred from before/after A and carry");
                                break;
                            default:
                                if (row.Writes.Count != 2 || row.Writes[0].Address != address ||
                                    row.Writes[1].Address != address)
                                    throw new InvalidDataException($"Missing RMW old/new writes at line {row.Line}.");
                                Observe(address, row.Writes[0].Value, row.Line, "recorded RMW old-value write");
                                break;
                        }
                    }
                    foreach (BusWrite w in row.Writes)
                    {
                        if (w.Address >= 0x2000)
                            throw new InvalidDataException("Unexpected non-RAM write in integrator.");
                        int a = w.Address & 0x7FF;
                        shadow[a] = w.Value;
                        shadowKnown[a] = true;
                    }
                }

                if (trace[end].Writes.Count != 0 || rom.Prg[Offset(rom, trace[end])] != 0x60)
                    throw new InvalidDataException("Return row is not a write-free RTS.");
                report.Calls.Add(new MotionReference(caller, trace.Skip(start).Take(end - start + 1).ToArray(),
                    after, initial, known, inputs));
            }
            catch (InvalidDataException ex)
            {
                report.Excluded.Add($"line {entry.Line}: {ex.Message}");
            }
        }
        return report;
    }

    /// <summary>Strict CPU replay including RTS; no unknown read or state adoption is accepted.</summary>
    public static void Verify(NesRomImage rom, MotionReference call)
    {
        var bus = new NesBus(rom) { RecordWrites = true };
        for (int i = 0; i < call.KnownRam.Length; i++)
            if (call.KnownRam[i]) bus.PokeRam(i, call.InitialRam[i]);
        bus.Mapper.SetState(0, 12, 13);
        TraceExec entry = call.Entry;
        var cpu = new Cpu6502(bus) { PC = entry.Pc, A = entry.A, X = entry.X,
            Y = entry.Y, S = entry.S, P = entry.P };
        for (int i = 0; i < call.Body.Count; i++)
        {
            TraceExec row = call.Body[i];
            TraceExec next = i + 1 < call.Body.Count ? call.Body[i + 1] : call.AfterReturn;
            bus.Writes.Clear();
            cpu.Step();
            if (bus.UnknownRead)
                throw new InvalidDataException($"Unknown read in strict replay at line {row.Line}.");
            if (cpu.PC != next.Pc || cpu.A != next.A || cpu.X != next.X || cpu.Y != next.Y ||
                cpu.S != next.S || (cpu.P & 0xCF) != (next.P & 0xCF) || !bus.Writes.SequenceEqual(row.Writes))
                throw new InvalidDataException($"Strict replay mismatch at line {row.Line}, PC ${row.Pc:X4}.");
        }
    }

    private static int Offset(NesRomImage rom, TraceExec row)
    {
        if (row.PrgOffset is not int offset || offset < 0 || offset + 2 >= rom.Prg.Length ||
            (offset & 0x1FFF) != (row.Pc & 0x1FFF))
            throw new InvalidDataException($"Invalid observed PRG mapping at line {row.Line}.");
        return offset;
    }
}
