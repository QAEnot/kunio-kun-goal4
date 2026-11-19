using Kunio.Game.Core;
using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

public sealed class ScreenLoaderPpuTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void MatchesRomForEveryScreen()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = PortTestKit.Prg();
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiOnWaitLoop = true };
        var random = new Random(0xE828);
        var paths = new HashSet<string>();
        var branches = new HashSet<string>();
        int table = Read(0xEA18) | Read(0xEA19) << 8;
        int screens = (0xEB42 - table) / 8;
        Assert.Equal(37, screens);
        for (int screen = 0; screen < screens; screen++)
        for (int i = 0; i < 20; i++)
        {
            var original = PortTestKit.RandomRam(random);
            var port = (byte[])original.Clone();
            var core = (byte[])original.Clone();
            var result = runner.Call(0xE828, original, new CpuRegisters((byte)screen, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"screen {screen}, #{i}");
            Assert.Equal(1, runner.LastNmiCount);
            var log = new List<string>();
            ClassicScreenLoaderPpu.Run(port, rom, PortTestKit.RecordingBus(log), (byte)screen);
            ClassicScreenLoad.Load(core, rom, (byte)screen);
            PortTestKit.AssertRam(original, port, $"ROM screen {screen}, #{i}");
            PortTestKit.AssertRam(core, port, $"Core screen {screen}, #{i}");
            PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, $"screen {screen}, #{i}");
            if (i == 0) Execute(LocalAssets.Rom!.Prg, (byte[])core.Clone(), (byte)screen, branches);
            paths.Add((Read(table + screen * 8) & 0x40) != 0 ? "CHR" : "PRG");
            paths.Add(Read(table + screen * 8 + 7) < 0x80 ? "mirror-write" : "mirror-skip");
        }
        Assert.Equal(new[] { "CHR", "mirror-skip", "mirror-write" }, paths.Order());
        Assert.Contains("E88D:T", branches);
        Assert.Contains("E89A:T", branches); Assert.Contains("E89A:F", branches);
        output.WriteLine($"07:E828: {screens * 20} complete ROM calls match RAM, ordered PPU/mapper writes and Core RAM (all {screens} screens).");
        byte Read(int address) => rom.ReadByte(ClassicRomAddress.Source(7, (ushort)address));
    }

    [SkippableFact]
    public void PrgBranchMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        byte[] prg = (byte[])LocalAssets.Rom!.Prg.Clone();
        // Synthetic record and compressed PRG stream in a private in-memory copy only.
        int record = ClassicRomAddress.Source(7, 0xEA1A).PrgOffset;
        prg[record] = 1; prg[record + 1] = 0;
        prg[ClassicRomAddress.Source(1, 0x800F).PrgOffset] = 0x00;
        prg[ClassicRomAddress.Source(1, 0x8010).PrgOffset] = 0x81;
        prg[ClassicRomAddress.Source(1, 0x8100).PrgOffset] = 0x00;
        prg[ClassicRomAddress.Source(1, 0x8101).PrgOffset] = 0x82;
        byte[] stream = [1, 0x55, 0];
        stream.CopyTo(prg, ClassicRomAddress.Source(1, 0x8200).PrgOffset);
        var rom = new ClassicPrgRom(prg, LocalAssets.Rom.Chr);
        var random = new Random(0xE8BA);
        var branches = new HashSet<string>();
        for (int i = 0; i < 20; i++)
        {
            var ram = PortTestKit.RandomRam(random);
            byte[] port = (byte[])ram.Clone(), core = (byte[])ram.Clone();
            var result = Execute(prg, ram, 0, branches);
            var log = new List<string>();
            ClassicScreenLoaderPpu.Run(port, rom, PortTestKit.RecordingBus(log), 0);
            ClassicScreenLoad.Load(core, rom, 0);
            PortTestKit.AssertRam(ram, port, "synthetic PRG ROM");
            PortTestKit.AssertRam(core, port, "synthetic PRG Core");
            PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, "synthetic PRG");
        }
        Assert.Contains("E88D:F", branches);
        output.WriteLine("07:E828: 20 synthetic PRG ROM calls match RAM, ordered writes and Core; E88D false branch asserted.");
    }

    private static SubroutineResult Execute(byte[] prg, byte[] ram, byte screen, HashSet<string> branches)
    {
        var bus = new NesBus(prg) { Ppu = new MiniPpu(LocalAssets.Rom!.Chr), RecordWrites = true };
        bus.LoadRam(ram); bus.Mapper.SetState(0, 12, 13);
        bus.PokeRam(0x1FD, 0xFF); bus.PokeRam(0x1FC, 0xFF);
        var cpu = new Cpu6502(bus) { PC = 0xE828, A = screen, S = 0xFB };
        for (int steps = 0; cpu.PC != 0 || cpu.S != 0xFD; steps++)
        {
            Assert.True(steps < 2_000_000, "Coverage oracle did not return.");
            if (cpu.PC == 0xECBF && bus.Ppu.NmiEnabled) { cpu.Nmi(); continue; }
            ushort pc = cpu.PC;
            Assert.True(bus.Mapper.TryRead(pc, out byte op));
            cpu.Step();
            if ((op & 0x1F) == 0x10) branches.Add($"{pc:X4}:{(cpu.PC != pc + 2 ? "T" : "F")}");
        }
        Assert.False(bus.UnknownRead);
        bus.Ram.CopyTo(ram);
        return new SubroutineResult(new CpuRegisters(cpu.A, cpu.X, cpu.Y, cpu.P, cpu.S), cpu.InstructionCount, bus.UnknownRead, bus.Writes.ToArray());
    }

    [SkippableFact]
    public void InvalidPrgBankIsRejected()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        byte[] prg = (byte[])LocalAssets.Rom!.Prg.Clone();
        prg[ClassicRomAddress.Source(7, 0xEA1A).PrgOffset] = 7;
        var rom = new ClassicPrgRom(prg, LocalAssets.Rom.Chr);
        Assert.Throws<NotSupportedException>(() => ClassicScreenLoaderPpu.Run(new byte[0x800], rom, PortTestKit.RecordingBus([]), 0));
    }

    [SkippableTheory]
    [InlineData(37)]
    [InlineData(255)]
    public void UnsupportedScreenIsRejected(byte screen)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        Assert.Throws<NotSupportedException>(() => ClassicScreenLoaderPpu.Run(new byte[0x800], PortTestKit.Prg(), PortTestKit.RecordingBus([]), screen));
    }
}
