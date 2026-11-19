using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

/// <summary>E4.3.t: 07:F166 (goal display of frame 0) against the ROM.</summary>
public sealed class GoalDisplayTests(ITestOutputHelper output)
{
    /// <summary>
    /// Random RAM; the goal flag <c>$05F5</c> takes every value except $FF (F0B4 does not call F166 then), cycled so
    /// that each of the four branches is hit often: 0/1 (F1E6), $80/$81 (F182), 2..$7F (F2AC), $82..$FE (F2EA).
    /// </summary>
    [SkippableFact]
    public void MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = PortTestKit.Prg();
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var random = new Random(0xF166);
        var paths = new HashSet<string>();
        int calls = 0;
        byte[] special = { 0x00, 0x01, 0x80, 0x81 };
        for (int i = 0; i < 3060; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            int flag = i % 3 == 0 ? special[(i / 3) % 4] : i % 255;            // 0..$FE, plus extra 0/1/$80/$81
            ram[0x5F5] = (byte)flag;
            paths.Add((flag & 0x7F) >= 2 ? (flag < 0x80 ? "F2AC" : "F2EA") : flag >= 0x80 ? $"F182 #{flag & 1}" : $"F1E6 #{flag}");
            byte[] rom = (byte[])ram.Clone(), port = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xF166, rom, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"#{i}: the ROM read something the oracle does not model");
            var log = new List<string>();
            ClassicGoalDisplay.Run(port, prg, PortTestKit.RecordingBus(log));
            PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, $"F166 #{i} $05F5={flag:X2}");
            PortTestKit.AssertRam(rom, port, $"F166 #{i} $05F5={flag:X2}");
            calls++;
        }
        Assert.Equal(new[] { "F182 #0", "F182 #1", "F1E6 #0", "F1E6 #1", "F2AC", "F2EA" }, paths.Order());
        output.WriteLine($"07:F166: {calls} ROM calls match (PPU writes and RAM); paths: {string.Join(", ", paths.Order())}.");
    }
}
