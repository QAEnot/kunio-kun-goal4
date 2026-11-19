using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

/// <summary>E4.3.y: 01:B55C (scoreboard names and scores) and 01:B955 (field border) against the ROM.</summary>
public sealed class ScoreBoardTests(ITestOutputHelper output)
{
    /// <summary>Random RAM; team ids $052C/$052D any (low nibble: 16 name pointers at B650), scores $052E/$052F with
    /// decimal nibbles 0..9 (10 digit pointers at B754; one digit below $10, two above), $59 = 7 in 1/8.</summary>
    [SkippableFact]
    public void ScoresMatchRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = PortTestKit.Prg();
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var random = new Random(0xB55C);
        var paths = new HashSet<string>();
        int calls = 0;
        for (int i = 0; i < 3000; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            for (int x = 0; x < 2; x++)
                ram[0x52E + x] = (byte)(random.Next(3) == 0 ? random.Next(10) : random.Next(10) << 4 | random.Next(10));
            if (random.Next(8) == 0) ram[0x59] = 7;
            else if (ram[0x59] == 7) ram[0x59] = 2;
            paths.Add(ram[0x59] == 7 ? "sub7 name" : "name");
            for (int x = 0; x < 2; x++) paths.Add(ram[0x52E + x] < 0x10 ? "one digit" : "two digits");
            Compare(runner, prg, ram, 0xB55C, ClassicScoreBoard.Scores, $"B55C #{i}");
            calls++;
        }
        Assert.Equal(new[] { "name", "one digit", "sub7 name", "two digits" }, paths.Order(StringComparer.Ordinal));
        output.WriteLine($"01:B55C: {calls} ROM calls match (PPU writes and RAM); paths {string.Join(", ", paths.Order(StringComparer.Ordinal))}.");
    }

    /// <summary>Random RAM; $05FB low nibble 0..2 (the three grounds of the B9A8 table), high nibble any.</summary>
    [SkippableFact]
    public void BorderMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = PortTestKit.Prg();
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var random = new Random(0xB955);
        for (int i = 0; i < 2100; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            ram[0x5FB] = (byte)(random.Next(16) << 4 | i % 3);
            Compare(runner, prg, ram, 0xB955, ClassicScoreBoard.Border, $"B955 #{i}");
        }
        output.WriteLine("01:B955: 2100 ROM calls match (PPU writes and RAM), grounds 0..2.");
    }

    private delegate void Routine(Span<byte> ram, Kunio.Game.Core.ClassicPrgRom rom, PpuBus bus);

    private static void Compare(SubroutineRunner runner, Kunio.Game.Core.ClassicPrgRom prg, byte[] ram, ushort entry, Routine port, string context)
    {
        byte[] rom = (byte[])ram.Clone(), mine = (byte[])ram.Clone();
        SubroutineResult result = runner.Call(entry, rom, new CpuRegisters(0, 0, 0), 0, 2, 3);
        Assert.False(result.UnknownRead, $"{context}: the ROM read something the oracle does not model");
        var log = new List<string>();
        port(mine, prg, PortTestKit.RecordingBus(log));
        PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, context);
        PortTestKit.AssertRam(rom, mine, context);
    }
}
