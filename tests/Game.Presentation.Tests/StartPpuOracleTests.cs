using Kunio.Game.Core;
using Kunio.Game.Core.Tests;
using Kunio.Game.Presentation.Port;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>
/// The native start path drawn by <see cref="ClassicPresentation"/> against the ROM: the main loop runs from power-on
/// in the oracle (07:C478 up to C4D8, NMIs at the waits, as MainLoopOracle) and its PPU and mapper writes are replayed
/// into a second <see cref="PpuBus"/>; after every step the name tables, the palette and the CHR bank registers must
/// equal the presentation's. Pads come from a route of research/mesen/start_scenarios.lua.
/// <para>The oracle runs no IRQs: after a step whose frames took the HUD split IRQ (07:FCD9, R0 := X and R1 := $10 at
/// FD3A..FD46, restored by the next full NMI) R0/R1 are not compared. Each run stops at play
/// (<c>$59</c> = 2) or at the step limit.</para>
/// </summary>
public class StartPpuOracleTests(ITestOutputHelper output)
{
    private static readonly HashSet<ushort> Waits = new() { 0xC4C5, 0xECBF, 0xD068, 0xAE41, 0xD191, 0xD1A2, 0x930D, 0xACFC };

    [SkippableTheory]
    [InlineData("default", 900)]
    [InlineData("two-humans", 900)]
    [InlineData("rain", 900)]
    public void StartScreensDrawLikeTheRom(string scenario, int stepLimit)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        byte[] romRam = new byte[0x800];
        ClassicPowerOn.Run(romRam, prg);
        byte[] ram = new byte[ClassicMatch.StateSize];
        romRam.CopyTo(ram, 0);

        var presentation = new ClassicPresentation(LocalAssets.Rom!.Chr);
        var reference = new PpuBus(new PpuState(LocalAssets.Rom!.Chr));
        var known = new bool[6];
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiAt = Waits, StopAt = 0xC4D8, InstructionLimit = 5_000_000 };
        var route = StartRoutes.For(scenario);
        var screens = new SortedSet<string>();
        int step = 0, splitSteps = 0;
        for (; step < stepLimit; step++)
        {
            string context = $"{scenario} step {step} screen {romRam[0x58]:X2}/{romRam[0x59]:X2}";
            screens.Add($"{romRam[0x58]:X2}/{romRam[0x59] & 0x7F:X2}");
            (byte p1, byte p2) = route.Next(romRam);
            int reads = 0;
            runner.InputPort = port =>
            {
                int bit = 7 - (reads++ / 2 % 8);
                return (byte)(((port == 0x4016 ? p1 : p2) >> bit) & 1);
            };
            runner.InitialPpuControl = romRam[0x4C];
            SubroutineResult result = runner.Call(0xC478, romRam, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.True(runner.LastStopped, $"{context}: did not reach C4D8");
            int select = -1;
            foreach (BusWrite w in result.Writes)
            {
                if (w.Address is >= 0x2000 and < 0x4000) reference.Write(0x2000 | (w.Address & 7), w.Value);
                else if (w.Address is >= 0x8000)
                {
                    reference.Write(w.Address & 0xE001, w.Value);
                    if ((w.Address & 0xE001) == 0x8000) select = w.Value & 7;
                    else if ((w.Address & 0xE001) == 0x8001 && select is >= 0 and < 6) known[select] = true;
                }
            }

            int irqs = presentation.SplitIrqs;
            presentation.Step(ram, prg, new byte[] { p1, p2, 0, 0 }, null);
            bool split = presentation.SplitIrqs != irqs;
            if (split) splitSteps++;

            PpuState a = reference.State, b = presentation.State;
            for (int r = split ? 2 : 0; r < 6; r++)
                if (known[r] && a.ChrBanks[r] != b.ChrBanks[r])
                    Assert.Fail($"{context}: CHR R{r} ROM={a.ChrBanks[r]:X2} presentation={b.ChrBanks[r]:X2}");
            for (int i = 0; i < PpuState.VramSize; i++)
                if (a.Vram[i] != b.Vram[i])
                    Assert.Fail($"{context}: VRAM ${i:X3} ROM={a.Vram[i]:X2} presentation={b.Vram[i]:X2}");
            for (int i = 0; i < 0x20; i++)
                if (a.Palette[i] != b.Palette[i])
                    Assert.Fail($"{context}: palette {i:X2} ROM={a.Palette[i]:X2} presentation={b.Palette[i]:X2}");
            if (romRam[0x58] == 0 && route.Done && (romRam[0x59] & 0x7F) == 2) break;
        }
        output.WriteLine($"{scenario}: {step} steps ({splitSteps} with the HUD split), screens {string.Join(' ', screens)}");
    }
}
