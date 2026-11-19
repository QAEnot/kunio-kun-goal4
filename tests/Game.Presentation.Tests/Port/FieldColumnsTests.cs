using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

/// <summary>E4.3.d: 07:F0CE (field tile columns and attribute bytes of frame 0) against the ROM.</summary>
public sealed class FieldColumnsTests(ITestOutputHelper output)
{
    /// <summary>
    /// Random RAM (all bytes unrestricted: the routine has no data-dependent loop counts or table indices); $05AB
    /// alternates bit 6 set / clear and keeps bit 7 set as when F0B4 dispatches here.
    /// </summary>
    [SkippableFact]
    public void MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var random = new Random(0xF0CE);
        var paths = new HashSet<string>();
        int calls = 0;
        for (int i = 0; i < 3000; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            ram[0x5AB] = (byte)((ram[0x5AB] & 0xBF) | 0x80 | ((i & 1) << 6));
            if (i % 10 == 9) ram[0x5AB] &= 0x7F;                                // also without bit 7 (the routine does not check it)
            paths.Add((ram[0x5AB] & 0x40) != 0 ? "attributes" : "columns only");
            byte[] rom = (byte[])ram.Clone(), port = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xF0CE, rom, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"#{i}: the ROM read something the oracle does not model");
            var log = new List<string>();
            ClassicFieldColumns.Run(port, PortTestKit.RecordingBus(log));
            PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, $"F0CE #{i}");
            PortTestKit.AssertRam(rom, port, $"F0CE #{i}");
            calls++;
        }
        Assert.Equal(new[] { "attributes", "columns only" }, paths.Order());
        output.WriteLine($"07:F0CE: {calls} ROM calls match (PPU writes and RAM); paths: {string.Join(", ", paths.Order())}.");
    }
}
