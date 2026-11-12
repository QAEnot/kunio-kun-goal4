using System.Text;
using Kunio.Nes.Oracle;

namespace Kunio.Nes.Oracle.Tests;

/// <summary>Start snapshot sidecar (capture.lua, stage A5) and replay seeded from it. Synthetic data only.</summary>
public class CaptureStartTests
{
    private const int Bank = 0x2000;

    private static string Snapshot(byte[] ram, string w0 = "16384", string w1 = "40960", string w2 = "114688",
                                   string w3 = "122880", string extra = "")
    {
        var sb = new StringBuilder();
        sb.Append("format=kunio-capture-start/1\nframe=7\npc=40960\na=0\nx=1\ny=2\nsp=253\np=36\n");
        sb.Append($"prg_window0={w0}\nprg_window1={w1}\nprg_window2={w2}\nprg_window3={w3}\n");
        sb.Append("ram=").Append(Convert.ToHexString(ram)).Append('\n');
        sb.Append(extra);
        return sb.ToString();
    }

    [Fact]
    public void ParsesRegistersWindowsRamAndKeepsRawMapperKeys()
    {
        byte[] ram = new byte[0x800];
        ram[0x10] = 0x5A;
        CaptureStart start = CaptureStart.Parse(Snapshot(ram, extra: "state.mapper.reg0=3\r\n"));

        Assert.Equal(7, start.Frame);
        Assert.Equal(0xA000, start.Pc);
        Assert.Equal((1, 2, 253, 36), (start.X, start.Y, start.S, start.P));
        Assert.Equal(new int?[] { 2 * Bank, 5 * Bank, 14 * Bank, 15 * Bank }, start.PrgWindowOffsets);
        Assert.Equal(0x5A, start.Ram[0x10]);
        Assert.Equal("3", start.Extra["state.mapper.reg0"]);
    }

    [Theory]
    [InlineData("format=other/1\n")]
    [InlineData("format=kunio-capture-start/1\nframe=1\n")]                  // missing keys
    [InlineData("format=kunio-capture-start/1\nformat=kunio-capture-start/1\n")]
    [InlineData("garbage\n")]
    public void RejectsMalformedSnapshots(string text) =>
        Assert.Throws<InvalidDataException>(() => CaptureStart.Parse(text));

    [Fact]
    public void RejectsShortRamAndUnalignedWindow()
    {
        string shortRam = Snapshot(new byte[0x800]).Replace("ram=" + new string('0', 0x1000), "ram=00");
        Assert.Throws<InvalidDataException>(() => CaptureStart.Parse(shortRam));
        Assert.Throws<InvalidDataException>(() => CaptureStart.Parse(Snapshot(new byte[0x800], w0: "100")));
    }

    [Fact]
    public void SeedFromWindowsKeepsModeUntilNextBankSelectWrite()
    {
        NesBus bus = Mmc3Bus();
        Assert.True(bus.Mapper.TrySeedFromWindows(new[] { 14, 5, 3, 15 })); // mode 1: R6 at $C000
        Assert.Equal(3, bus.Read(0xC000));
        Assert.Equal(14, bus.Read(0x8000));
        Assert.Equal(5, bus.Read(0xA000));
        Assert.False(bus.UnknownRead);

        bus.Write(0x8000, 0x06);                                             // mode 0 now explicit
        Assert.Equal(3, bus.Read(0x8000));
        Assert.Equal(14, bus.Read(0xC000));

        Assert.False(Mmc3Bus().Mapper.TrySeedFromWindows(new[] { 1, 2, 3, 15 })); // no second-last bank
        Assert.False(Mmc3Bus().Mapper.TrySeedFromWindows(new[] { 1, 2, 14, 9 }));  // $E000 not fixed
    }

    [Fact]
    public void ReplayWithSnapshotVerifiesStepsThatOtherwiseReadUnknownState()
    {
        // Bank 5 at $A000: LDA $10 ; STA $0300 ; NOP
        byte[] prg = new byte[16 * Bank];
        byte[] code = { 0xA5, 0x10, 0x8D, 0x00, 0x03, 0xEA };
        code.CopyTo(prg, 5 * Bank);
        NesRomImage rom = NesRomImage.Parse(INes(prg));

        var trace = new List<TraceExec>
        {
            Row(2, 0xA000, a: 0x00, id: 1),
            Row(3, 0xA002, a: 0x5A, id: 2, new BusWrite(0x0300, 0x5A)),
            Row(5, 0xA005, a: 0x5A, id: 3),
        };
        TraceReplayReport cold = new TraceReplay(rom).Run(trace);
        Assert.Equal(0, cold.Verified);
        Assert.Equal(2, cold.Adopted);
        Assert.Contains(UnknownSource.PrgMapping, cold.AdoptedBySource.Keys);

        byte[] ram = new byte[0x800];
        ram[0x10] = 0x5A;
        CaptureStart start = CaptureStart.Parse(Snapshot(ram, w1: (5 * Bank).ToString()));
        TraceReplayReport seeded = new TraceReplay(rom).Run(trace, start);

        Assert.True(seeded.StartSnapshotApplied);
        Assert.True(seeded.StartMappingSeeded);
        Assert.Equal(2, seeded.Verified);
        Assert.Equal(0, seeded.Adopted);
        Assert.Empty(seeded.Mismatches);
    }

    [Fact]
    public void ReplayRejectsSnapshotOfAnotherInstruction()
    {
        NesRomImage rom = NesRomImage.Parse(INes(new byte[16 * Bank]));
        CaptureStart start = CaptureStart.Parse(Snapshot(new byte[0x800]));
        var trace = new List<TraceExec> { Row(2, 0xA001, 0, 1), Row(3, 0xA002, 0, 2) };
        Assert.Throws<InvalidDataException>(() => new TraceReplay(rom).Run(trace, start));
    }

    [Fact]
    public void UnknownBankSelectWriteInvalidatesSeededSwitchableBanks()
    {
        NesBus bus = Mmc3Bus();
        Assert.True(bus.Mapper.TrySeedFromWindows(new[] { 2, 5, 14, 15 }));
        bus.Write(0x8001, 7);
        Assert.Null(bus.Mapper.WindowBank(0));
        Assert.Null(bus.Mapper.WindowBank(1));
        Assert.False(Mmc3Bus().Mapper.TrySeedFromWindows(new[] { 16, 5, 14, 15 }));
        Assert.False(Mmc3Bus().Mapper.TrySeedFromWindows(new[] { 2, -1, 14, 15 }));
    }

    [Fact]
    public void ReplayUsesRecordedControllerReadsWithoutAdoptingCpuResults()
    {
        byte[] prg = new byte[16 * Bank];
        new byte[] { 0xAD, 0x16, 0x40, 0xEA }.CopyTo(prg, 5 * Bank); // LDA $4016; NOP
        NesRomImage rom = NesRomImage.Parse(INes(prg));
        var trace = new[] { Row(2, 0xA000, 0, 1), Row(3, 0xA003, 0x41, 2) };
        trace[0].ControllerReads.Add(new BusWrite(0x4016, 0x41));
        CaptureStart start = CaptureStart.Parse(Snapshot(new byte[0x800]));
        TraceReplayReport report = new TraceReplay(rom).Run(trace, start);
        Assert.Empty(report.Mismatches);
        Assert.Equal(1, report.Verified);
        Assert.Equal(0, report.Adopted);
        Assert.Equal(1, report.RecordedControllerReads);
        Assert.Empty(report.UnknownReadsBySource);

        // An observed input is not permission to adopt an incorrect CPU result.
        trace[0].ControllerReads[0] = new BusWrite(0x4016, 0x40);
        Assert.NotEmpty(new TraceReplay(rom).Run(trace, start).Mismatches);

        // A guessed zero input may happen to match; it must stay explicitly unknown.
        trace[0].ControllerReads.Clear();
        trace[1] = trace[1] with { A = 0, P = 0x26 };
        TraceReplayReport unknown = new TraceReplay(rom).Run(trace, start);
        Assert.Equal(1, unknown.UnknownButMatched);
        Assert.Equal(1, unknown.UnknownReadsBySource[UnknownSource.Controller]);
    }

    [Fact]
    public void TraceReaderAttachesPortReadsAndRejectsForeignInstructionIds()
    {
        string path = Path.Combine(Path.GetTempPath(), $"kunio-{Guid.NewGuid():N}.csv");
        try
        {
            File.WriteAllText(path, "frame,pc,a,x,y,sp,p,write_addr,write_value,event,instruction_id,pc_prg_offset\n" +
                                    "7,40960,0,1,2,253,36,,,exec,1,40960\n");
            File.WriteAllText(path + ".ports.csv", "instruction_id,address,value\n1,16406,65\n");
            Assert.Equal(new BusWrite(0x4016, 0x41), Assert.Single(Assert.Single(TraceReader.Read(path)).ControllerReads));
            File.WriteAllText(path + ".ports.csv", "instruction_id,address,value\n2,16406,65\n");
            Assert.Throws<InvalidDataException>(() => TraceReader.Read(path));
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".ports.csv");
        }
    }

    private static NesBus Mmc3Bus()
    {
        byte[] prg = new byte[16 * Bank];
        for (int i = 0; i < prg.Length; i++) prg[i] = (byte)(i / Bank);
        return new NesBus(prg);
    }

    private static TraceExec Row(int line, ushort pc, byte a, long id, params BusWrite[] writes) =>
        new(line, 7, pc, a, 1, 2, 253, 0x24, id, null, writes.ToList());

    private static byte[] INes(byte[] prg)
    {
        byte[] file = new byte[16 + prg.Length];
        "NES"u8.CopyTo(file);
        file[3] = 0x1A;
        file[4] = (byte)(prg.Length / 0x4000);
        file[6] = 0x40; // mapper 4
        prg.CopyTo(file, 16);
        return file;
    }
}
