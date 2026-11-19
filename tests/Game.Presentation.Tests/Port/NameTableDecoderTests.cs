using Kunio.Game.Core;
using Kunio.Game.Presentation.Port;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

public sealed class NameTableDecoderTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void AllScreensMatchRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = PortTestKit.Prg();
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var random = new Random(0xE8E6);
        var paths = new HashSet<string>();
        int table = Word(0xEA18), screens = (0xEB42 - table) / 8;
        Assert.Equal(37, screens); // EA1A..EB41: 37 eight-byte loader records
        for (int i = 0; i < screens * 6; i++)
        {
            byte[] original = PortTestKit.RandomRam(random);
            int screen = i % screens, record = table + screen * 8;
            original[0x1F] = Read(record); original[0x20] = Read(record + 1);
            Assert.NotEqual(0, original[0x1F] & 0x40); // every current record chooses E8E6
            int destination = Word(0xEA12 + Read(record + 2) * 2);
            original[0x2E] = (byte)destination; original[0x2F] = (byte)(destination >> 8);
            byte[] before = (byte[])original.Clone(), port = (byte[])original.Clone();
            // Boundary is immediately before E895's JSR E8E6, after E828 read the record.
            // PPUCTRL increment is 1 and the address latch/read buffer may start cleared:
            // E8E6 sets every CHR bank, and E9D2/E9F9 reset address and discard stale reads.
            var result = runner.Call(0xE8E6, original, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"screen {screen}, case {i}");
            var log = new List<string>();
            ClassicNameTableDecoder.E8E6(port, rom, PortTestKit.RecordingBus(log));
            PortTestKit.AssertRam(original, port, $"E8E6 screen {screen}, #{i}");
            PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, $"E8E6 #{i}");
            if (i < screens) Execute(0xE8E6, before, paths, false);
        }
        int[] both = [0xE94B, 0xE96A, 0xE97B, 0xE996, 0xE99E, 0xE9C9, 0xE9CD, 0xE9F4, 0xEA0D];
        Assert.Equal(both.SelectMany(pc => new[] { $"{pc:X4}:F", $"{pc:X4}:T" }).Append("E9D8:F").Order(), paths.Order());
        output.WriteLine($"07:E8E6: {screens * 6} complete ROM calls match (all {screens} screens, RAM and ordered PPU/mapper writes).");
        output.WriteLine("All 19 CHR decoder branch outcomes asserted (all four command handlers).");

        byte Read(int address) => rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
        int Word(int address) => Read(address) | Read(address + 1) << 8;
    }

    [SkippableFact]
    public void ByteHelpersMatchRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = PortTestKit.Prg();
        var random = new Random(0xE9D2);
        var paths = new HashSet<string>();
        foreach (ushort entry in new ushort[] { 0xE9D2, 0xE9F9 })
        {
            for (int i = 0; i < 2048; i++)
            {
                byte[] original = PortTestKit.RandomRam(random);
                original[0x2A] = (byte)(i % 2 == 0 ? 0 : 0xFF);
                int pointer = i % 2 == 0 ? i & 0x1FFF : 0x8000 + i;
                original[0x2C] = (byte)pointer; original[0x2D] = (byte)(pointer >> 8);
                original[0x2E] = (byte)i; original[0x2F] = (byte)(0x20 + i % 16);
                byte[] port = (byte[])original.Clone();
                var result = Execute(entry, original, paths, true);
                Assert.False(result.UnknownRead, $"{entry:X4} #{i}");
                var log = new List<string>();
                var bus = PortTestKit.RecordingBus(log);
                Configure(bus); log.Clear();
                if (entry == 0xE9D2) ClassicNameTableDecoder.E9D2(port, rom, bus);
                else ClassicNameTableDecoder.E9F9(port, bus);
                PortTestKit.AssertRam(original, port, $"{entry:X4} #{i}");
                PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, $"{entry:X4} #{i}");
            }
        }
        int[] both = [0xE9D8, 0xE9F4, 0xEA0D];
        Assert.Equal(both.SelectMany(pc => new[] { $"{pc:X4}:F", $"{pc:X4}:T" }).Order(), paths.Order());
        output.WriteLine("07:E9D2 and E9F9: 2048 complete ROM calls each match RAM and ordered PPU writes.");
        output.WriteLine("Both outcomes of all three byte-helper branches asserted.");
    }

    [SkippableFact]
    public void PrgZeroCountsMatchRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        // An in-memory PRG copy supplies a synthetic stream; original ROM and fixed-bank code stay unchanged.
        byte[] prg = (byte[])LocalAssets.Rom!.Prg.Clone();
        var stream = new List<byte> { 0x40 }; // literal count 0 => 256
        stream.AddRange(Enumerable.Repeat((byte)0x55, 256));
        stream.AddRange(new byte[] { 0x80, 0, 0x6A }); // two zero-length byte counters => 256+256
        stream.AddRange(new byte[] { 0xC0, 1, 0x31 }); // zero block-repeat counter => 256 repeats
        stream.AddRange(new byte[] { 0xC1, 0 }); // zero literal-block length => 256
        stream.AddRange(Enumerable.Repeat((byte)0x77, 256));
        stream.Add(0);
        stream.CopyTo(prg, ClassicRomAddress.Source(1, 0x8000).PrgOffset);
        var original = new byte[0x800];
        original[0x2A] = 0xFF; original[0x2D] = 0x80; original[0x2F] = 0x20;
        byte[] port = (byte[])original.Clone();
        var result = Execute(0xE941, original, [], false, prg, 1);
        var log = new List<string>();
        ClassicNameTableDecoder.E941(port, new ClassicPrgRom(prg), PortTestKit.RecordingBus(log), 1);
        PortTestKit.AssertRam(original, port, "PRG zero counters");
        PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, "PRG zero counters");
        Assert.Equal(1280, result.Writes.Count(w => w.Address == 0x2007));
        output.WriteLine("07:E941: synthetic PRG stream matches ROM, including zero counters and 1280 output bytes.");
    }

    [Fact]
    public void InvalidArgumentsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => ClassicNameTableDecoder.E8E6(new byte[1], null!, null!));
        Assert.Throws<ArgumentException>(() => ClassicNameTableDecoder.E9D2(new byte[1], null!, null!));
        Assert.Throws<ArgumentException>(() => ClassicNameTableDecoder.E941(new byte[1], null!, null!));
        Assert.Throws<ArgumentException>(() => ClassicNameTableDecoder.E9F9(new byte[1], null!));
        Assert.Throws<ArgumentNullException>(() => ClassicNameTableDecoder.E9F9(new byte[0x800], null!));
    }

    [SkippableFact]
    public void UnterminatedChrStreamIsRejected()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var chr = Enumerable.Repeat((byte)1, 0x2000).ToArray(); // only count-one runs, never a terminator
        var bus = new PpuBus(new PpuState(chr));
        var ram = new byte[0x800]; ram[0x2F] = 0x20;
        Assert.Throws<NotSupportedException>(() => ClassicNameTableDecoder.E8E6(ram, PortTestKit.Prg(), bus));
    }

    [SkippableTheory]
    [InlineData(0x2000, 0)]
    [InlineData(0x6000, 0xFF)]
    [InlineData(0x01C0, 0xFF)]
    public void UnsupportedSourcesAreRejected(int pointer, int mode)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var ram = new byte[0x800]; ram[0x2A] = (byte)mode;
        ram[0x2C] = (byte)pointer; ram[0x2D] = (byte)(pointer >> 8);
        Assert.Throws<NotSupportedException>(() => ClassicNameTableDecoder.E9D2(ram, PortTestKit.Prg(), PortTestKit.RecordingBus([])));
    }

    private static void Configure(PpuBus bus)
    {
        for (int r = 0; r < 6; r++) { bus.Write(0x8000, (byte)r); bus.Write(0x8001, (byte)(r < 2 ? r * 2 : r + 2)); }
    }

    private static SubroutineResult Execute(ushort entry, byte[] ram, HashSet<string> paths, bool configure, byte[]? prg = null, int sourceBank = 6)
    {
        var bus = new NesBus(prg ?? LocalAssets.Rom!.Prg) { Ppu = new MiniPpu(LocalAssets.Rom!.Chr), RecordWrites = true };
        bus.LoadRam(ram); bus.Mapper.SetState(0, sourceBank * 2, sourceBank * 2 + 1);
        if (configure)
            for (int r = 0; r < 6; r++) { bus.Write(0x8000, (byte)r); bus.Write(0x8001, (byte)(r < 2 ? r * 2 : r + 2)); }
        bus.Writes.Clear();
        bus.PokeRam(0x1FD, 0xFF); bus.PokeRam(0x1FC, 0xFF);
        var cpu = new Cpu6502(bus) { PC = entry, S = 0xFB };
        for (int steps = 0; cpu.PC != 0 || cpu.S != 0xFD; steps++)
        {
            Assert.True(steps < 2_000_000, "Coverage oracle did not return.");
            ushort pc = cpu.PC;
            Assert.True(bus.Mapper.TryRead(pc, out byte op));
            cpu.Step();
            if ((op & 0x1F) == 0x10) paths.Add($"{pc:X4}:{(cpu.PC != pc + 2 ? "T" : "F")}");
        }
        Assert.False(bus.UnknownRead);
        bus.Ram.CopyTo(ram);
        return new SubroutineResult(new CpuRegisters(cpu.A, cpu.X, cpu.Y, cpu.P, cpu.S), cpu.InstructionCount, bus.UnknownRead, bus.Writes.ToArray());
    }
}
