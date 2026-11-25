using Kunio.Game.Core;
using Kunio.Game.Core.Tests;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>
/// The native start path drawn by <see cref="ClassicPresentation"/> against the ROM (<see cref="PpuOracle"/>): from
/// power-on with a route of research/mesen/start_scenarios.lua through the title and menus into the match. Each run
/// stops at play (<c>$59</c> = 2) or at the step limit.
/// </summary>
public class StartPpuOracleTests(ITestOutputHelper output)
{
    [SkippableTheory]
    [InlineData("default", 900)]
    [InlineData("two-humans", 900)]
    [InlineData("rain", 900)]
    public void StartScreensDrawLikeTheRom(string scenario, int stepLimit)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        byte[] power = new byte[0x800];
        ClassicPowerOn.Run(power, prg);
        var oracle = new PpuOracle(power);
        var route = StartRoutes.For(scenario);
        var screens = new SortedSet<string>();
        for (int step = 0; step < stepLimit; step++)
        {
            byte[] ram = oracle.RomRam;
            screens.Add($"{ram[0x58]:X2}/{ram[0x59] & 0x7F:X2}");
            (byte p1, byte p2) = route.Next(ram);
            oracle.Step(p1, p2, $"{scenario} step {step} screen {ram[0x58]:X2}/{ram[0x59]:X2}");
            if (ram[0x58] == 0 && route.Done && (ram[0x59] & 0x7F) == 2) break;
        }
        output.WriteLine($"{scenario}: {oracle.Steps} steps ({oracle.SplitSteps} with the HUD split), screens {string.Join(' ', screens)}");
    }
}
