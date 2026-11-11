using System.Globalization;
using System.Text;

namespace Kunio.Nes.Oracle;

/// <summary>One executed instruction from a Mesen capture (research/notes/TRACE_FORMAT.md).</summary>
public sealed record TraceExec(
    int Line,
    int Frame,
    ushort Pc,
    byte A,
    byte X,
    byte Y,
    byte S,
    byte P,
    long InstructionId,
    int? PrgOffset,
    List<BusWrite> Writes);

public static class TraceReader
{
    /// <summary>Reads exec rows and attaches write rows to their instruction.</summary>
    public static List<TraceExec> Read(string path)
    {
        var result = new List<TraceExec>();
        using var reader = new StreamReader(path, Encoding.UTF8);
        string? header = reader.ReadLine() ?? throw new InvalidDataException("Empty trace.");
        string[] names = header.Split(',');
        int Col(string name) => Array.IndexOf(names, name);
        int cFrame = Col("frame"), cPc = Col("pc"), cA = Col("a"), cX = Col("x"), cY = Col("y");
        int cSp = Col("sp"), cP = Col("p"), cWa = Col("write_addr"), cWv = Col("write_value");
        int cEvent = Col("event"), cId = Col("instruction_id"), cOff = Col("pc_prg_offset");

        string? line;
        int lineNo = 1;
        long legacyId = 0;
        while ((line = reader.ReadLine()) != null)
        {
            lineNo++;
            if (line.Length == 0) continue;
            string[] f = line.Split(',');
            string ev = cEvent >= 0 ? f[cEvent] : "exec";
            if (ev == "write")
            {
                if (result.Count == 0) continue; // write before first exec: no context.
                result[^1].Writes.Add(new BusWrite((ushort)Num(f[cWa]), (byte)Num(f[cWv])));
                continue;
            }

            if (ev != "exec") continue;
            var exec = new TraceExec(
                lineNo,
                (int)Num(f[cFrame]),
                (ushort)Num(f[cPc]),
                (byte)Num(f[cA]),
                (byte)Num(f[cX]),
                (byte)Num(f[cY]),
                (byte)Num(f[cSp]),
                (byte)Num(f[cP]),
                cId >= 0 ? Num(f[cId]) : ++legacyId,
                cOff >= 0 && f[cOff].Length > 0 ? (int)Num(f[cOff]) : null,
                new List<BusWrite>());
            if (cEvent < 0 && cWa >= 0 && f[cWa].Length > 0)
            {
                exec.Writes.Add(new BusWrite((ushort)Num(f[cWa]), (byte)Num(f[cWv])));
            }

            result.Add(exec);
        }

        return result;
    }

    private static long Num(string s) =>
        s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? long.Parse(s.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            : long.Parse(s, CultureInfo.InvariantCulture);
}

/// <summary>Outcome of replaying a trace through the oracle.</summary>
public sealed class TraceReplayReport
{
    /// <summary>Steps whose registers and writes matched without depending on unknown data.</summary>
    public long Verified { get; set; }

    /// <summary>Steps that read unknown data (uninitialised RAM, PPU/APU/IO) and adopted the trace result.</summary>
    public long Adopted { get; set; }

    /// <summary>Steps that read unknown data but still matched.</summary>
    public long UnknownButMatched { get; set; }

    public long NmiEntries { get; set; }
    public long IrqEntries { get; set; }

    /// <summary>Instruction fetches whose PRG window was learned from the trace's pc_prg_offset.</summary>
    public long LearnedWindows { get; set; }

    /// <summary>Real disagreements: the oracle had all inputs and produced a different result.</summary>
    public List<string> Mismatches { get; } = new();

    public override string ToString() =>
        $"verified={Verified} unknown-but-matched={UnknownButMatched} adopted={Adopted} " +
        $"nmi={NmiEntries} irq={IrqEntries} learned-windows={LearnedWindows} mismatches={Mismatches.Count}";
}

/// <summary>
/// Replays a Mesen trace instruction by instruction. Each step starts from the
/// trace's own register snapshot, executes one instruction (plus an interrupt
/// entry when the next row is the interrupt handler) and compares registers,
/// program counter, MMC3 mapping and the full bus write sequence with the trace.
/// Memory starts unknown; it becomes known through writes observed in the trace.
/// </summary>
public sealed class TraceReplay
{
    private const byte FlagMask = 0xCF; // B and bit 5 are not stored in the CPU.

    private readonly NesRomImage _rom;

    public TraceReplay(NesRomImage rom) => _rom = rom;

    public int MaxMismatches { get; set; } = 50;

    public TraceReplayReport Run(IReadOnlyList<TraceExec> trace)
    {
        var report = new TraceReplayReport();
        var bus = new NesBus(_rom) { RecordWrites = true, DeferDma = true };
        var cpu = new Cpu6502(bus);

        ushort nmiEntry = VectorTarget(0xFFFA);
        ushort irqEntry = VectorTarget(0xFFFE);

        for (int i = 0; i + 1 < trace.Count && report.Mismatches.Count < MaxMismatches; i++)
        {
            TraceExec row = trace[i];
            TraceExec next = trace[i + 1];

            cpu.A = row.A;
            cpu.X = row.X;
            cpu.Y = row.Y;
            cpu.S = row.S;
            cpu.P = (byte)(row.P | Cpu6502.FlagU);
            cpu.PC = row.Pc;

            CheckMapping(bus.Mapper, row, report);

            bus.Writes.Clear();
            bus.UnknownRead = false;
            bus.BeginJournal();

            string? error = null;
            bus.RunPendingDma(); // a $4014 store in the previous step
            try
            {
                cpu.Step();
            }
            catch (UnsupportedOpcodeException ex)
            {
                error = ex.Message;
            }

            if (error is null && next.Pc != cpu.PC)
            {
                if (next.Pc == nmiEntry)
                {
                    cpu.Nmi();
                    report.NmiEntries++;
                }
                else if (next.Pc == irqEntry)
                {
                    cpu.Irq(force: true);
                    report.IrqEntries++;
                }
            }

            error ??= Compare(cpu, bus.Writes, row, next);
            bool unknown = bus.UnknownRead;

            if (error is null)
            {
                if (unknown) report.UnknownButMatched++;
                else report.Verified++;
                bus.EndJournal();
                continue;
            }

            if (!unknown)
            {
                report.Mismatches.Add($"line {row.Line} pc ${row.Pc:X4}: {error}");
            }
            else
            {
                report.Adopted++;
            }

            // Adopt the trace: undo the oracle's writes and apply the observed ones.
            bus.Rollback();
            bus.EndJournal();
            bool record = bus.RecordWrites;
            bus.RecordWrites = false;
            foreach (BusWrite w in row.Writes)
            {
                if (w.Address == 0x2004) continue; // DMA side effect only.
                bus.Write(w.Address, w.Value);
            }


            bus.RecordWrites = record;
        }

        return report;
    }

    private void CheckMapping(Mmc3 mapper, TraceExec row, TraceReplayReport report)
    {
        if (row.Pc < 0x8000 || row.PrgOffset is not int observed)
        {
            return;
        }

        int window = (row.Pc - 0x8000) / 0x2000;
        int? predicted = mapper.PrgOffset(row.Pc);
        if (predicted is null)
        {
            mapper.Learn(window, observed / 0x2000);
            report.LearnedWindows++;
        }
        else if (predicted != observed)
        {
            report.Mismatches.Add(
                $"line {row.Line} pc ${row.Pc:X4}: mapping predicts PRG 0x{predicted:X5}, trace 0x{observed:X5}");
            mapper.Learn(window, observed / 0x2000);
        }
    }

    private static string? Compare(Cpu6502 cpu, List<BusWrite> writes, TraceExec row, TraceExec next)
    {
        var sb = new StringBuilder();
        if (cpu.PC != next.Pc) sb.Append($" PC ${cpu.PC:X4}!=${next.Pc:X4}");
        if (cpu.A != next.A) sb.Append($" A {cpu.A:X2}!={next.A:X2}");
        if (cpu.X != next.X) sb.Append($" X {cpu.X:X2}!={next.X:X2}");
        if (cpu.Y != next.Y) sb.Append($" Y {cpu.Y:X2}!={next.Y:X2}");
        if (cpu.S != next.S) sb.Append($" S {cpu.S:X2}!={next.S:X2}");
        if ((cpu.P & FlagMask) != (next.P & FlagMask)) sb.Append($" P {cpu.P:X2}!={next.P:X2}");

        if (writes.Count != row.Writes.Count)
        {
            sb.Append($" writes {writes.Count}!={row.Writes.Count}");
        }
        else
        {
            for (int k = 0; k < writes.Count; k++)
            {
                if (writes[k] != row.Writes[k])
                {
                    sb.Append($" write#{k} ${writes[k].Address:X4}={writes[k].Value:X2} != ${row.Writes[k].Address:X4}={row.Writes[k].Value:X2}");
                    break;
                }
            }
        }

        return sb.Length == 0 ? null : sb.ToString().Trim();
    }

    private ushort VectorTarget(ushort vector)
    {
        var bus = new NesBus(_rom);
        ushort addr = (ushort)(bus.Read(vector) | (bus.Read((ushort)(vector + 1)) << 8));
        return addr;
    }
}
