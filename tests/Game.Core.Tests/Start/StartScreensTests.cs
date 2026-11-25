using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.o: the title and the start menus inside the main loop. Every main-loop step (07:C478 up to C4D8, after
/// the NMI wait) from power-on to the first match step ($58 = 0, $59 = 0) runs in the ROM (oracle with the PPU model,
/// pads on $4016/$4017, NMIs at the waits C4C5, ECBF, D068, AE41, D191, D1A2) and in Core
/// (<see cref="ClassicMatchStep.Run"/> with <see cref="ClassicHeadlessHost"/>), on the same RAM. RAM is compared after
/// every step except the interrupt domain of the Mesen step tests (NMI/IRQ-written bytes: $0690..$06DF queues, $07xx
/// sound, stack, OAM page, $4C/$51/$52, …), which Core then takes from the ROM; so are the bytes that far $01
/// (the presentation leaf the headless host skips; run alone in the ROM on each step's input) writes and Core's step
/// does not. Inputs: the probe's default pattern
/// (A+Start for the first 8 of every 120 frames) and seeded random patterns (a new choice every 10 frames: nothing,
/// one button or A+Start, held 6), frames counted by the ROM's NMIs.
/// </summary>
public class StartScreensTests(ITestOutputHelper output)
{
    private static readonly HashSet<ushort> Waits = new() { 0xC4C5, 0xECBF, 0xD068, 0xAE41, 0xD191, 0xD1A2 };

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

    /// <summary>Bytes written only by the presentation leaves the headless host skips: $05E3 sprite count of far $01
    /// (04:8038, 8172, 8261; read by the NMI's weather drawing).</summary>
    private static readonly HashSet<int> Presentation = new() { 0x5E3 };

    private static bool IsInterruptDomain(int a) =>
        a is <= 0x03 or 0x0C or 0x0D or 0xF6 or 0x4C or 0x4E or 0x51 or 0x52 or 0x55 or 0x466 or 0x5AB or 0x5F0 or 0x5F5 or 0x5F7 or 0x5F8 or 0x5F9 or 0x5FA ||
        a is >= 0x5E8 and <= 0x5EB || a == 0x5E4 ||
        a is >= 0x100 and < 0x200 and not (>= 0x130 and <= 0x13C) ||
        a is >= 0x200 and < 0x300 || a is >= 0x690 and < 0x6E0 || a >= 0x700;

    private void Run(int firstSeed, int seeds, int stepLimit)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var screens = new SortedSet<string>();
        int totalSteps = 0, reached = 0;
        for (int seed = firstSeed; seed < firstSeed + seeds; seed++)
        {
            var random = new Random(0xC478 + seed);
            byte[] rom = new byte[0x800];
            random.NextBytes(rom);
            ClassicPowerOn.Run(rom, prg);
            byte[] core = (byte[])rom.Clone();
            var input = new Input(seed, random);
            var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiAt = Waits, StopAt = 0xC4D8, InstructionLimit = 5_000_000 };
            long frame = 0;
            int step = 0;
            for (; step < stepLimit; step++)
            {
                if (rom[0x58] == 0 && rom[0x59] == 0) break;
                screens.Add($"{rom[0x58]:X2}/{rom[0x59] & 0x7F:X2}");
                byte pad = input.Buttons(frame);
                int reads = 0;
                runner.InputPort = port =>
                {
                    int bit = 7 - (reads++ / 2 % 8);                            // EE12..EE25: $4016 then $4017, 8 times
                    return port == 0x4016 ? (byte)((pad >> bit) & 1) : (byte)0;
                };
                runner.InitialPpuControl = rom[0x4C];
                string context = $"seed {seed} step {step} frame {frame} screen {rom[0x58]:X2}/{rom[0x59]:X2} state {rom[0x5C9]} pad {pad:X2}";
                SubroutineResult result;
                try { result = runner.Call(0xC478, rom, new CpuRegisters(0, 0, 0), 0, 12, 13); }
                catch (InvalidOperationException e) { throw new InvalidOperationException($"{context}: {e.Message}", e); }
                Assert.True(runner.LastStopped, $"{context}: did not reach C4D8");
                Assert.False(result.UnknownRead, $"{context}: unknown read {runner.LastUnknownSources}");
                frame += runner.LastNmiCount;
                byte[] coreBefore = (byte[])core.Clone();
                var presentation = new HashSet<int>(Presentation);              // far $01 (C28A) alone on this step's input
                try
                {
                    var far01 = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, InstructionLimit = 200_000 };
                    foreach (var w in far01.Call(0xC28A, (byte[])coreBefore.Clone(), new CpuRegisters(0, 0, 0), 0, 12, 13).Writes)
                        if (w.Address < 0x800) presentation.Add(w.Address);
                }
                catch (InvalidOperationException) { }
                var host = new ClassicHeadlessHost();
                host.Pads[0] = pad;
                try { ClassicMatchStep.Run(core, prg, host); }
                catch (NotSupportedException e) { Assert.Fail($"{context}: Core: {e.Message}"); }
                for (int a = 0; a < 0x800; a++)
                {
                    if (IsInterruptDomain(a)) { core[a] = rom[a]; continue; }
                    if (presentation.Contains(a) && core[a] == coreBefore[a]) { core[a] = rom[a]; continue; }   // left by far $01 only
                    if (core[a] != rom[a])
                        Assert.Fail($"{context}: RAM ${a:X4} ROM={rom[a]:X2} Core={core[a]:X2}");
                }
            }
            totalSteps += step;
            if (rom[0x58] == 0 && rom[0x59] == 0) reached++;
            output.WriteLine($"seed {seed}: {step} steps, {frame} frames, end screen {rom[0x58]:X2}/{rom[0x59]:X2}.");
        }
        output.WriteLine($"{seeds} runs, {totalSteps} main-loop steps match the ROM; {reached} reached the match; screens {string.Join(" ", screens)}.");
        Assert.Equal(seeds, reached);
    }

    // The probe's input patterns (probe_coverage.lua), by frame.
    private sealed class Input(int seed, Random random)
    {
        private byte held;
        private long until = -1;

        public byte Buttons(long frame)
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
