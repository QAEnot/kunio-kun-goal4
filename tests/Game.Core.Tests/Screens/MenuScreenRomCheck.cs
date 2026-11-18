using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// ROM differential check of one far $12 menu sub-screen (half time, $58 = 2): random RAM, the
/// sub-screen fresh ($59 = n) or running ($59 = n | $80), random state $05C9, no Start. Calls whose
/// original left through 05:D062 (fade paced by full NMIs; detected by $59 = 4 afterwards) are
/// skipped, as are PPU fade reads (07:D073). ECA9's short NMI ($4F = 0) is modelled and compared.
/// </summary>
internal static class MenuScreenRomCheck
{
    public static void Run(ITestOutputHelper output, int screen, int states, int seed, Action<Random, byte[]>? customize = null, int cases = 3000, params string[] nmiWaitPcs)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiOnWaitLoop = true, InstructionLimit = 400000 };
        var random = new Random(seed);
        int entries = 0, compared = 0, fadeReads = 0, waits = 0, hangs = 0;
        var perState = new int[states];
        for (int i = 0; i < cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            bool entry = random.Next(4) == 0;
            ram[0x58] = 2;
            ram[0x59] = (byte)(screen | (entry ? 0 : 0x80));
            ram[0x5C9] = (byte)random.Next(states);
            ram[0x5CC] = (byte)random.Next(2);
            ram[0x5CA] = (byte)(random.Next(5) == 0 ? 0xFF : random.Next(10));
            ram[0x5CB] = (byte)(random.Next(5) == 0 ? 0xFF : random.Next(7));
            ram[0x530 + ram[0x5CC]] = (byte)random.Next(4);
            ram[0x52C + ram[0x5CC]] = (byte)random.Next(0x10);
            ram[0x5D] = (byte)random.Next(8);
            ram[0xF4] = (byte)random.Next(0x10);                                // sprite list length (reset every frame)
            ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;                        // VRAM buffers already flushed by the NMI
            ram[0x4C] &= 0xFB;                                                  // PPU increment +1 (as in the game's menus)
            ram[0x08] &= 0xEF;                                                  // no Start
            ram[0xF2] = (byte)(random.Next(3) == 0 ? 0 : random.Next(0x40) * 4);
            ram[0xF3] = (byte)random.Next(2);
            customize?.Invoke(random, ram);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            actual[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x12 * 2));
            actual[0x4E] = 6;
            string context = $"menu {screen:X} case {i} ($59={ram[0x59]:X2} $05C9={ram[0x5C9]} $05CA={ram[0x5CA]:X2} $05CB={ram[0x5CB]:X2} pad={ram[0x08 + ram[0x5CC]]:X2} sys={ram[0x08]:X2})";
            SubroutineResult result;
            try { result = runner.Call(0xC344, expected, new CpuRegisters(0x12, 0, 0), 0, 12, 13); }
            catch (InvalidOperationException e) when (e.Message.Contains("exceeded") && (e.Message.Contains("PC $D068") || e.Message.Contains("PC $D06B") || nmiWaitPcs.Any(pc => e.Message.Contains("PC $" + pc))))
            {
                waits++;                                                        // D062 waits for an NMI the PPU model does not raise
                continue;
            }
            catch (Exception e) when (e is UnsupportedOpcodeException || (e is InvalidOperationException && e.Message.Contains("exceeded")))
            {
                hangs++;                                                        // the original loops forever (81FF, EFAD)
                bool threw = false;
                try { ClassicHalfTimeMenu.Step(actual, prg); } catch (NotSupportedException) { threw = true; }
                Assert.True(threw, $"{context}: ROM {e.Message}, Core did not stop");
                continue;
            }
            if (expected[0x59] == 4) { waits++; continue; }                     // left through D062
            if (result.UnknownRead)
            {
                fadeReads++;                                                    // D073 fade or unwritten VRAM: Core must reject or not depend on it
                continue;
            }
            Assert.True(ClassicHalfTimeMenu.Handles(actual), context);
            try { ClassicHalfTimeMenu.Step(actual, prg); }
            catch (NotSupportedException e) { Assert.Fail($"{context}: {e.Message}; ROM $05CA={expected[0x5CA]:X2} $05C9={expected[0x5C9]}"); }
            actual[0x4E] = 6;
            ClassicActionMotionTests.AssertRam(expected, actual, context + $" NMIs={runner.LastNmiCount} $0605={ram[0x605]:X2}->{expected[0x605]:X2}/{actual[0x605]:X2} $05C9->{expected[0x5C9]}/{actual[0x5C9]} $05CA->{expected[0x5CA]:X2}/{actual[0x5CA]:X2}");
            compared++;
            if (entry) entries++;
            perState[ram[0x5C9]]++;
        }
        output.WriteLine($"far $12 menu {screen:X}: {compared} ROM calls match ({entries} entries; states {string.Join(",", perState)}); skipped {fadeReads} unknown PPU reads, {waits} NMI-paced exits, {hangs} original hangs.");
        Assert.True(entries > cases / 10 && perState.All(s => s > cases / (states * 4)) && fadeReads + waits + hangs < cases / 4,
            "too few compared calls");
    }
}
