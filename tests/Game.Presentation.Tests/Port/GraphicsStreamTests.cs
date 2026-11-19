using Kunio.Game.Core;
using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

public sealed class GraphicsStreamTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var random = new Random(0xDE47);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var rom = PortTestKit.Prg();
        var paths = new HashSet<string>();
        for (int i = 0; i < 5000; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            // Field records 05:BCCE/BCE6/BCFE use banks 1/2; bank 2 has map zero,
            // while bank 1's field-map table at 8014 has four entries.
            ram[0x5F3] = (byte)(i % 2 + 1);
            ram[0x5E5] = ram[0x5F3] == 2 ? (byte)0 : (byte)random.Next(4);
            int map = ram[0x5E5] * 2;
            ram[0x40] = rom.ReadByte(ClassicRomAddress.Source(1, (ushort)(0x8014 + map)));
            ram[0x41] = rom.ReadByte(ClassicRomAddress.Source(1, (ushort)(0x8015 + map)));
            // Adjacent camera positions on the field's first three 256-pixel pages.
            int previous = random.Next(16, 0x2F0), current = previous + random.Next(-16, 17);
            ram[0xF0] = (byte)previous; ram[0xF1] = (byte)(previous >> 8);
            ram[0xEC] = (byte)current; ram[0xED] = (byte)(current >> 8);
            ram[0x59] = i % 3 == 0 ? (byte)2 : i % 3 == 1 ? (byte)6 : (byte)0;
            ram[0x5FD] = i % 4 == 0 ? (byte)0 : (byte)random.Next(1, 256);
            // Force all three time paths, which random clocks alone almost never exercise.
            if ((i / 3) % 3 != 0) Array.Clear(ram, 0x5BF, 3);
            if ((i / 3) % 3 == 2) Array.Clear(ram, 0x5C2, 4);
            Compare(ram, $"random #{i}", paths);
        }
        int[] branches = [0xDE55, 0xDE59, 0xDE70, 0xDE8C, 0xDE9A, 0xDEE2, 0xDEF3,
            0xDF0D, 0xDF73, 0xDFA9, 0xDFB8, 0xDFBF, 0xDFDF, 0xE00C, 0xE01F,
            0xE071, 0xE0A7, 0xE0DA, 0xE114, 0xE12C, 0xE144, 0xE167, 0xE169];
        var expected = branches.SelectMany(pc => new[] { $"{pc:X4}:F", $"{pc:X4}:T" })
            .Append("EEFE:F"); // EED3's mismatch branch hangs and cannot occur with the verified banks.
        Assert.Equal(expected.Order(), paths.Order());
        output.WriteLine("07:DE47: 5000 random complete ROM calls match RAM and ordered mapper writes; all 46 outcomes of the 23 stream/helper branches, plus EED3's valid return, asserted.");

        void Compare(byte[] before, string context, HashSet<string> coverage)
        {
            byte[] original = (byte[])before.Clone(), port = (byte[])before.Clone();
            var result = runner.Call(0xDE47, original, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, context);
            var log = new List<string>();
            ClassicGraphicsStream.Run(port, rom, PortTestKit.RecordingBus(log));
            PortTestKit.AssertRam(original, port, context);
            PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, context);
            Cover(before, coverage);
        }
    }

    [SkippableTheory]
    [InlineData(7)]
    [InlineData(255)]
    public void UnsupportedFieldBanksAreRejected(int bank)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var ram = new byte[0x800]; ram[0x5F3] = (byte)bank;
        Assert.Throws<NotSupportedException>(() => ClassicGraphicsStream.Run(ram, PortTestKit.Prg(), PortTestKit.RecordingBus([])));
    }

    [SkippableTheory]
    [InlineData(0x2000)]
    [InlineData(0x6000)]
    [InlineData(0x01C0)]
    public void UnsupportedMapPointersAreRejected(int pointer)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var ram = new byte[0x800];
        ram[0x5F3] = 1;
        ram[0xEC] = 8; // crosses a tile boundary from old camera X=0
        ram[0x40] = (byte)pointer; ram[0x41] = (byte)(pointer >> 8);
        Assert.Throws<NotSupportedException>(() => ClassicGraphicsStream.Run(ram, PortTestKit.Prg(), PortTestKit.RecordingBus([])));
    }

    [Fact]
    public void InvalidArgumentsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => ClassicGraphicsStream.Run(new byte[1], null!, null!));
        Assert.Throws<ArgumentNullException>(() => ClassicGraphicsStream.Run(new byte[0x800], null!, null!));
        Assert.Throws<ArgumentNullException>(() => ClassicGraphicsStream.Run(new byte[0x800], new ClassicPrgRom(new byte[0x20000]), null!));
    }

    [SkippableFact]
    public void CaptureStartsMatchRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] files = Directory.Exists(LocalAssets.TracesDirectory)
            ? Directory.GetFiles(LocalAssets.TracesDirectory, "*.csv.start.txt").Order().ToArray() : [];
        Skip.If(files.Length == 0, "Private capture sidecars are absent.");
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var rom = PortTestKit.Prg();
        foreach (string file in files)
        {
            byte[] original = CaptureStart.Load(file).Ram;
            byte[] port = (byte[])original.Clone();
            var result = runner.Call(0xDE47, original, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, file);
            var log = new List<string>();
            ClassicGraphicsStream.Run(port, rom, PortTestKit.RecordingBus(log));
            PortTestKit.AssertRam(original, port, Path.GetFileName(file));
            PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, file);
        }
        output.WriteLine($"07:DE47: {files.Length} unmodified capture RAM images match ROM.");
    }

    private static void Cover(byte[] ram, HashSet<string> paths)
    {
        var bus = new NesBus(LocalAssets.Rom!);
        bus.LoadRam(ram); bus.Mapper.SetState(0, 12, 13);
        bus.PokeRam(0x1FD, 0xFF); bus.PokeRam(0x1FC, 0xFF);
        var cpu = new Cpu6502(bus) { PC = 0xDE47, S = 0xFB };
        for (int steps = 0; cpu.PC != 0 || cpu.S != 0xFD; steps++)
        {
            Assert.True(steps < 1_000_000, "Coverage oracle did not return.");
            ushort pc = cpu.PC;
            Assert.True(bus.Mapper.TryRead(pc, out byte op));
            cpu.Step();
            if ((op & 0x1F) == 0x10) paths.Add($"{pc:X4}:{(cpu.PC != pc + 2 ? "T" : "F")}");
        }
        Assert.False(bus.UnknownRead);
    }
}
