using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.o: the title and the start menus inside the main loop, every step from power-on to the first match step
/// ($58 = 0, $59 = 0) compared with the ROM by <see cref="MainLoopOracle"/>. Inputs: the probe's default pattern
/// (A+Start for the first 8 of every 120 frames) and seeded random patterns (a new choice every 10 frames: nothing,
/// one button or A+Start, held 6), frames counted by the ROM's NMIs.
/// </summary>
public class StartScreensTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void DefaultRouteMatchesRom() => Run(0, 1, 6000);

    [SkippableFact]
    public void RandomRoutesMatchRom() => Run(1, 12, 6000);

    [SkippableFact]
    public void MenuCMatchesRom() => MenuScreenRomCheck.Run(output, 0x0C, 11, 0xA779, (random, ram) =>
    {
        ram[0x5D1] = (byte)random.Next(0x0C);
        ram[0x5CA] = (byte)(random.Next(4) == 0 ? 0xFF : ram[0x5C9] == 4 && random.Next(2) == 0 ? 0x40 | random.Next(6) : random.Next(0x0C));
        ram[0x5D0] = (byte)random.Next(4);
        ram[0x5E1] = (byte)random.Next(5);
        ram[0x606] = (byte)random.Next(0x31);
        ram[0x60A] = (byte)(random.Next(2) == 0 ? 0xFF : 0);
        ram[0x609] = (byte)random.Next(0x40);
        ram[0x60B] = (byte)random.Next(0x20);
        if (random.Next(3) == 0) ram[0x605] = (byte)(0x80 | (ram[0x605] & 0x0C));
        if (random.Next(4) != 0) ram[0x08] &= 0x0F;
    }, 3000, "ACFC", "ACFF");

    private void Run(int firstSeed, int seeds, int stepLimit)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var screens = new SortedSet<string>();
        int totalSteps = 0, reached = 0;
        for (int seed = firstSeed; seed < firstSeed + seeds; seed++)
        {
            var random = new Random(0xC478 + seed);
            var input = new Input(seed, random);
            var r = MainLoopOracle.Run(prg, random, input.Buttons, ram => ram[0x58] == 0 && ram[0x59] == 0, stepLimit, $"seed {seed}");
            screens.UnionWith(r.Screens);
            totalSteps += r.Steps;
            if (r.Ram[0x58] == 0 && r.Ram[0x59] == 0) reached++;
            output.WriteLine($"seed {seed}: {r.Steps} steps, {r.Frames} frames, end screen {r.Ram[0x58]:X2}/{r.Ram[0x59]:X2}.");
        }
        output.WriteLine($"{seeds} runs, {totalSteps} main-loop steps match the ROM; {reached} reached the match; screens {string.Join(" ", screens)}.");
        Assert.Equal(seeds, reached);
    }

    // The probe's input patterns (probe_coverage.lua), by frame.
    private sealed class Input(int seed, Random random)
    {
        private byte held;
        private long until = -1;

        internal byte Buttons(long frame)
        {
            if (seed == 0) return frame % 120 < 8 ? (byte)0x90 : (byte)0;      // A + Start
            if (frame >= until)
            {
                int r = random.Next(0, 11);
                held = r switch
                {
                    1 => 0x08, 2 => 0x04, 3 => 0x02, 4 => 0x01,                // up, down, left, right
                    5 => 0x80, 6 => 0x40, 7 => 0x10, 8 => 0x20,                 // A, B, Start, Select
                    9 => 0x90,
                    _ => 0,
                };
                until = frame + 10;
            }
            return until - frame <= 4 ? (byte)0 : held;
        }
    }
}
