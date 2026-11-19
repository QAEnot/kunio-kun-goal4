using Kunio.Game.Core;
using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

public sealed class SpriteOamTests(ITestOutputHelper output)
{
    // Pointer-table boundaries in bank 04: 83EC,84E0,856C,8570,8492,857A,85B6,85E4,ACCF,866E.
    // Type 3 uses its separate five-tile table at 83CE rather than its pointer table.
    private static readonly int[] FrameCounts = [83, 70, 2, 5, 39, 30, 23, 69, 7, 4];

    [SkippableFact]
    public void MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = PortTestKit.Prg();
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0x8031);
        var paths = new HashSet<string>();
        for (int i = 0; i < 6000; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            ram[0x5C] = (byte)(i % 17 == 0 ? 0x80 : 0);
            ram[0xF4] = (byte)(i % 21);
            ram[0x466] = (byte)(i % 2 == 0 ? 0 : 1);
            for (int id = 0; id < 19; id++)
            {
                int type = random.Next(10);
                ram[0x61 + id] = (byte)type;
                ram[0x74 + id] = (byte)(random.Next(FrameCounts[type]) | (random.Next(2) << 7));
                ram[0x55C + id] = (byte)random.Next(41); // (83BC-82C6)/6 face records
                ram[0x3AF + id] = (byte)random.Next(256);
                ram[0x3C2 + id] = (byte)random.Next(256);
                ram[0x3D5 + id] = (byte)random.Next(256);
            }
            for (int j = 0; j < ram[0xF4]; j++)
                ram[0xA1 + j] = (byte)(random.Next(19) | (new[] { 0, 0x20, 0x40, 0x80 })[random.Next(4)]);
            Check(ram, $"random #{i}");
        }
        int[] both = [0x8033, 0x803F, 0x8046, 0x806D, 0x8073, 0x807A, 0x808E, 0x80B7,
            0x810A, 0x8111, 0x8120, 0x8148, 0x8156, 0x815E, 0x8162, 0x816C, 0x8170,
            0x817B, 0x8183, 0x818E, 0x819B, 0x81AB, 0x81AF, 0x81B6, 0x81B8, 0x81CA,
            0x81DE, 0x820D, 0x8223, 0x8247, 0x826A];
        var expected = both.SelectMany(pc => new[] { $"{pc:X4}:F", $"{pc:X4}:T" })
            .Concat(new[] { "8164:T", "8276:T" });
        // 8164 follows a failed BPL on the same LDA flags: BMI must be taken.
        // 8276 repeats the already-passed 8247 comparison with unchanged operands.
        Assert.Equal(expected.Order(), paths.Order());
        output.WriteLine("04:8031: 6000 random ROM calls match (all non-stack RAM, no PPU/mapper writes); 64 reachable outcomes across all 33 conditional branches asserted.");

        void Check(byte[] before, string context)
        {
            byte[] original = (byte[])before.Clone(), port = (byte[])before.Clone();
            var result = runner.Call(0x8031, original, new CpuRegisters(0, 0, 0), 0, 8, 9);
            Assert.False(result.UnknownRead, context);
            ClassicSpriteOam.Run(port, rom);
            PortTestKit.AssertRam(original, port, context);
            Assert.Empty(PortTestKit.RomPpuWrites(result));
            Cover(before, paths);
        }
    }

    [Theory]
    [InlineData(0x2000)]
    [InlineData(0x6000)]
    [InlineData(0x01C0)]
    public void UnsupportedAnimationPointersAreRejected(int pointer)
    {
        // Fully synthetic PRG: point the type-zero table at unsupported I/O, PRG RAM or CPU stack.
        // No private ROM bytes are copied or modified.
        var prg = new byte[0x20000];
        int offset = ClassicRomAddress.Source(4, 0x83D8).PrgOffset;
        prg[offset] = (byte)pointer;
        prg[offset + 1] = (byte)(pointer >> 8);
        var ram = new byte[0x800];
        ram[0xF4] = 1;
        Assert.Throws<NotSupportedException>(() => ClassicSpriteOam.Run(ram, new ClassicPrgRom(prg)));
    }

    [Fact]
    public void InvalidArgumentsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => ClassicSpriteOam.Run(new byte[1], null!));
        Assert.Throws<ArgumentNullException>(() => ClassicSpriteOam.Run(new byte[0x800], null!));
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
            var result = runner.Call(0x8031, original, new CpuRegisters(0, 0, 0), 0, 8, 9);
            Assert.False(result.UnknownRead, file);
            ClassicSpriteOam.Run(port, rom);
            PortTestKit.AssertRam(original, port, Path.GetFileName(file));
            Assert.Empty(PortTestKit.RomPpuWrites(result));
        }
        output.WriteLine($"04:8031: {files.Length} unmodified capture RAM images match ROM.");
    }

    // Independent coverage observation on the existing oracle CPU. No production code hooks or
    // inferred branch names: record the actual conditional instruction's next PC in the ROM.
    private static void Cover(byte[] ram, HashSet<string> paths)
    {
        var bus = new NesBus(LocalAssets.Rom!);
        bus.LoadRam(ram);
        bus.Mapper.SetState(0, 8, 9);
        bus.PokeRam(0x1FD, 0xFF); bus.PokeRam(0x1FC, 0xFF);
        var cpu = new Cpu6502(bus) { PC = 0x8031, S = 0xFB };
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
