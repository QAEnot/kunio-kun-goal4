using Kunio.Game.Core;
using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

public sealed class FieldNameTablesTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var rom = PortTestKit.Prg();
        var random = new Random(0xE3D9);
        var paths = new HashSet<string>();
        long writes = 0;
        for (int i = 0; i < 2000; i++)
        {
            byte[] original = PortTestKit.RandomRam(random);
            // Field records 05:BCCE/BCE6/BCFE use banks 1/2; valid bank-1 maps are 0..3,
            // bank 2 map zero. Camera pages 0..2 plus the adjacent page remain in the field tables.
            original[0x5F3] = (byte)(1 + i % 2);
            original[0x5E5] = original[0x5F3] == 2 ? (byte)0 : (byte)((i / 2) % 4);
            original[0xEC] = (byte)i; // cover all 32 tile and 8 attribute starting columns
            original[0xED] = (byte)(i % 3);
            byte[] before = (byte[])original.Clone(), port = (byte[])original.Clone();
            var result = runner.Call(0xE3D9, original, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"#{i}");
            var log = new List<string>();
            ClassicFieldNameTables.Run(port, rom, PortTestKit.RecordingBus(log));
            PortTestKit.AssertRam(original, port, $"E3D9 #{i}");
            var expected = PortTestKit.RomPpuWrites(result);
            PortTestKit.AssertWrites(expected, log, $"E3D9 #{i}");
            writes += expected.Count;
            if (i < 256) Cover(before, paths);
        }
        int[] branches = [0xE167, 0xE169, 0xE4DF, 0xE4E9, 0xE508, 0xE517, 0xE55C,
            0xE566, 0xE585, 0xE594, 0xE5B9, 0xE5D2, 0xE5EB, 0xE605];
        var expectedPaths = branches.SelectMany(pc => new[] { $"{pc:X4}:F", $"{pc:X4}:T" })
            .Append("EEFE:F"); // mismatch would hang in EED3; supported verified banks always match
        Assert.Equal(expectedPaths.Order(), paths.Order());
        output.WriteLine($"07:E3D9: 2000 complete ROM calls match all non-stack RAM and {writes} ordered PPU/mapper writes; both outcomes of all 14 loader/helper branches asserted, plus EED3's valid return.");
    }

    [SkippableTheory]
    [InlineData(7)]
    [InlineData(255)]
    public void UnsupportedBanksAreRejected(int bank)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var ram = new byte[0x800]; ram[0x5F3] = (byte)bank;
        Assert.Throws<NotSupportedException>(() => ClassicFieldNameTables.Run(ram, PortTestKit.Prg(), PortTestKit.RecordingBus([])));
    }

    [SkippableTheory]
    [InlineData(0x2000)]
    [InlineData(0x6000)]
    [InlineData(0x01C0)]
    public void UnsupportedTablePointersAreRejected(int pointer)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        // Synthetic PRG, with the bank-1 map-zero table pointing at an unsupported CPU region.
        var prg = new byte[0x20000];
        int offset = ClassicRomAddress.Source(1, 0x8014).PrgOffset;
        prg[offset] = (byte)pointer; prg[offset + 1] = (byte)(pointer >> 8);
        var ram = new byte[0x800]; ram[0x5F3] = 1;
        Assert.Throws<NotSupportedException>(() => ClassicFieldNameTables.Run(ram, new ClassicPrgRom(prg), PortTestKit.RecordingBus([])));
    }

    [Fact]
    public void InvalidArgumentsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => ClassicFieldNameTables.Run(new byte[1], null!, null!));
        Assert.Throws<ArgumentNullException>(() => ClassicFieldNameTables.Run(new byte[0x800], null!, null!));
        Assert.Throws<ArgumentNullException>(() => ClassicFieldNameTables.Run(new byte[0x800], new ClassicPrgRom(new byte[0x20000]), null!));
    }

    private static void Cover(byte[] ram, HashSet<string> paths)
    {
        var bus = new NesBus(LocalAssets.Rom!) { Ppu = new MiniPpu(LocalAssets.Rom!.Chr) };
        bus.LoadRam(ram); bus.Mapper.SetState(0, 12, 13);
        bus.PokeRam(0x1FD, 0xFF); bus.PokeRam(0x1FC, 0xFF);
        var cpu = new Cpu6502(bus) { PC = 0xE3D9, S = 0xFB };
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
