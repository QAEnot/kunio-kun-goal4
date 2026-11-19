using Kunio.Game.Core;
using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

public sealed class SetupTextTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var rom = PortTestKit.Prg();
        var random = new Random(0xA995);
        var paths = new HashSet<string>();
        var teams = new HashSet<int>();
        var players = new HashSet<int>();
        long writes = 0;
        for (int i = 0; i < 4000; i++)
        {
            byte[] original = PortTestKit.RandomRam(random);
            // Sixteen team pointers at fixed C080 / bank-03 AD4F, and twelve player
            // offsets in AB4B..AB56. Mode bit 5 selects a slot 0..23 (slot>>1 is the player).
            for (int x = 0; x < 2; x++)
            {
                int team = random.Next(16), player = random.Next(12);
                original[0x52C + x] = (byte)(team | (random.Next(2) << 7));
                original[0x532 + x] = (byte)player;
                original[0x53C + x] = (byte)random.Next(12);
                teams.Add(team); players.Add(player);
            }
            original[0x5CC] = (byte)((i % 24) | (random.Next(2) << 7));
            byte[] before = (byte[])original.Clone(), port = (byte[])original.Clone();
            var result = runner.Call(0xA995, original, new CpuRegisters(0, 0, 0), 0, 6, 7);
            Assert.False(result.UnknownRead, $"#{i}");
            var log = new List<string>();
            ClassicSetupText.Run(port, rom, PortTestKit.RecordingBus(log));
            PortTestKit.AssertRam(original, port, $"A995 #{i}");
            var expected = PortTestKit.RomPpuWrites(result);
            PortTestKit.AssertWrites(expected, log, $"A995 #{i}");
            writes += expected.Count;
            if (i < 512) Cover(before, paths);
        }
        Assert.Equal(Enumerable.Range(0, 16), teams.Order());
        Assert.Equal(Enumerable.Range(0, 12), players.Order());
        int[] branches = [0xA9A6, 0xA9B1, 0xA9B9, 0xAA0C, 0xAA25, 0xAA3A, 0xAA3F,
            0xAA5B, 0xAA84, 0xAA8C, 0xAABC, 0xAB09, 0xAB11, 0xAB15, 0xAB38];
        var expectedPaths = branches.SelectMany(pc => new[] { $"{pc:X4}:F", $"{pc:X4}:T" });
        Assert.Equal(expectedPaths.Order(), paths.Order());
        output.WriteLine($"03:A995: 4000 complete ROM calls match all non-stack RAM and {writes} ordered PPU/mapper writes; both outcomes of all 15 branches, all 16 teams and 12 player offsets asserted.");
    }

    [SkippableTheory]
    [InlineData(0x2000)]
    [InlineData(0x6000)]
    [InlineData(0x01C0)]
    public void UnsupportedNamePointersAreRejected(int pointer)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        // Fully synthetic PRG; the fixed C000 team-directory pointer targets unsupported CPU space.
        var prg = new byte[0x20000];
        int offset = ClassicRomAddress.Source(7, 0xC000).PrgOffset;
        prg[offset] = (byte)pointer; prg[offset + 1] = (byte)(pointer >> 8);
        Assert.Throws<NotSupportedException>(() => ClassicSetupText.Run(new byte[0x800], new ClassicPrgRom(prg), PortTestKit.RecordingBus([])));
    }

    [Fact]
    public void InvalidArgumentsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => ClassicSetupText.Run(new byte[1], null!, null!));
        Assert.Throws<ArgumentNullException>(() => ClassicSetupText.Run(new byte[0x800], null!, null!));
        Assert.Throws<ArgumentNullException>(() => ClassicSetupText.Run(new byte[0x800], new ClassicPrgRom(new byte[0x20000]), null!));
    }

    private static void Cover(byte[] ram, HashSet<string> paths)
    {
        var bus = new NesBus(LocalAssets.Rom!) { Ppu = new MiniPpu(LocalAssets.Rom!.Chr) };
        bus.LoadRam(ram); bus.Mapper.SetState(0, 6, 7);
        bus.PokeRam(0x1FD, 0xFF); bus.PokeRam(0x1FC, 0xFF);
        var cpu = new Cpu6502(bus) { PC = 0xA995, S = 0xFB };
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
