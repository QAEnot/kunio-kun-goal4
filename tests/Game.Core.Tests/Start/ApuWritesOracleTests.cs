using System.Runtime.CompilerServices;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E4.11: every APU write of every step ($4000..$4017 except OAM DMA and the pad strobe) equals the ROM's, in order.
/// The path goes from power-on through a menu route into the match, then random pads with Start presses (pause and
/// resume: sound requests 0, $2D and the match tune). Until E4.11 the writes of the main code's sound requests (07:C2E4
/// -> 00:8006: $4015 := 0 then $0F for request 0) were dropped, and a stopped tune kept sounding.
/// </summary>
public sealed class ApuWritesOracleTests(ITestOutputHelper output)
{
    [SkippableTheory]
    [InlineData("default", 900)]
    [InlineData("two-humans", 400)]
    public void StepWritesMatchRom(string scenario, int matchSteps)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        StartRoutes route = StartRoutes.For(scenario);
        uint seed = 777;
        int inMatch = 0, pauses = 0;
        var writes = new StrongBox<long>();
        var result = MainLoopOracle.Run(prg, new byte[0x800], (ram, _) =>
        {
            if (!route.Done) return route.Next(ram);
            inMatch++;
            byte p1 = 0, p2 = 0;
            if (inMatch % 6 == 0)
            {
                seed = unchecked(seed * 1103515245 + 12345); p1 = (byte)(seed >> 16 & 0xCF);
                seed = unchecked(seed * 1103515245 + 12345); p2 = (byte)(seed >> 16 & 0xCF);
            }
            if (ram[0x58] == 0 && ram[0x59] == 2 && inMatch % 37 == 0) { p1 = 0x10; pauses++; }
            return (p1, p2);
        }, _ => inMatch >= matchSteps, 20000, scenario, writes);
        output.WriteLine($"{scenario}: {result.Steps} steps ({inMatch} after the route, {pauses} Start presses in play), {writes.Value} APU writes equal");
        Assert.True(pauses >= 5, "the run must press Start in play");
        Assert.True(writes.Value > 100, "too few APU writes compared");
    }
}
