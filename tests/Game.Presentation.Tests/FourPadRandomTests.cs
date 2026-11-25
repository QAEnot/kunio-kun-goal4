using Kunio.Game.Core;
using Kunio.Game.Core.Tests;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>
/// E4.10: random bytes on all four pads (pad 3 Select included) from power-on never hang a step. Until E4.10 the pad 3
/// freeze (07:CEA0) looped forever inside one step (found at step 14 of this input). Every step must finish within
/// the watchdog and Core must not stop (E4.12: Start in the attract demo); the freeze must be entered and left.
/// </summary>
public sealed class FourPadRandomTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void RandomFourPadInputNeverHangs()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr);
        byte[] ram = new byte[ClassicMatch.StateSize];
        p.PowerOn(ram, rom, null);
        var random = new Random(12345);
        byte[] pads = new byte[4];
        int frozenSteps = 0, freezes = 0, steps = 0;
        string? stopped = null;
        var run = Task.Run(() =>
        {
            bool wasFrozen = false;
            for (; steps < 2000; steps++)
            {
                for (int k = 0; k < 4; k++) pads[k] = (byte)(random.Next(8) == 0 ? random.Next(256) : 0);         // every bit, Start too (E4.12)
                try { p.Step(ram, rom, pads, null); }
                catch (NotSupportedException e) { stopped = $"step {steps}: {e.Message}"; return; }
                if (p.StepState.Pad3Freeze) { frozenSteps++; if (!wasFrozen) freezes++; }
                wasFrozen = p.StepState.Pad3Freeze;
            }
        });
        Assert.True(run.Wait(TimeSpan.FromSeconds(120)), $"a step hung (after step {steps})");
        output.WriteLine($"{steps} steps, {freezes} pad 3 freezes over {frozenSteps} steps, screen {ram[0x58]:X2}/{ram[0x59]:X2}{(stopped != null ? ", Core stopped " + stopped : "")}");
        Assert.Null(stopped);
        Assert.True(freezes >= 1 && freezes * 1 <= frozenSteps, "the input must enter the freeze");
        Assert.False(p.StepState.Pad3Freeze && frozenSteps == steps, "the freeze must be left again");
    }
}
