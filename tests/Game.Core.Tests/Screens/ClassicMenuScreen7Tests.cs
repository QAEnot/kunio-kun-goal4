using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicMenuScreen7Tests
{
    private readonly ITestOutputHelper output;
    public ClassicMenuScreen7Tests(ITestOutputHelper output) => this.output = output;

    [SkippableFact]
    public void MenuScreen7MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiOnWaitLoop = true, InstructionLimit = 400000 };
        var random = new Random(0x97F5);
        const int cases = 3000;
        int entries = 0, compared = 0, fadeReads = 0, waits = 0, hangs = 0;
        var states = new int[6];
        for (int i = 0; i < cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            bool entry = random.Next(4) == 0;
            ram[0x58] = 2;
            ram[0x59] = entry ? (byte)0x07 : (byte)0x87;
            ram[0x5C9] = (byte)random.Next(6);
            ram[0x5CC] = (byte)random.Next(2);
            ram[0x5CA] = (byte)(random.Next(5) == 0 ? 0xFF : random.Next(10));
            ram[0x5CB] = (byte)(random.Next(5) == 0 ? 0xFF : random.Next(7));
            ram[0x530 + ram[0x5CC]] = (byte)random.Next(4);
            ram[0x52C + ram[0x5CC]] = (byte)random.Next(0x10);
            ram[0x5D] = (byte)random.Next(8);
            ram[0xF4] = (byte)random.Next(0x10);                                // sprite list length (reset every frame)
            ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;                        // VRAM buffers already flushed by the NMI
            ram[0x08] &= 0xEF;                                                  // no Start (9D90 waits for the NMI)
            ram[0xF2] = (byte)(random.Next(3) == 0 ? 0 : random.Next(0x40) * 4);
            ram[0xF3] = (byte)random.Next(2);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result;
            try { result = runner.Call(0xC344, expected, new CpuRegisters(0x12, 0, 0), 0, 12, 13); }
            catch (InvalidOperationException e) when (e.Message.Contains("exceeded") && (e.Message.Contains("PC $D068") || e.Message.Contains("PC $D06B")))
            {
                waits++;                                                        // 9D90's D062 waits for an NMI the PPU model does not raise
                continue;
            }
            catch (InvalidOperationException e) when (e.Message.Contains("exceeded"))
            {
                hangs++;                                                        // the original loops forever (81FF, EFAD)
                if (hangs <= 3) output.WriteLine($"hang case {i} entry={entry}: {e.Message}");
                actual[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x12 * 2)); actual[0x4E] = 6;
                bool threw = false;
                try { ClassicHalfTimeMenu.Step(actual, prg); } catch (NotSupportedException) { threw = true; }
                Assert.True(threw, $"case {i}: ROM {e.Message}, Core did not stop ($59={ram[0x59]:X2} $05C9={ram[0x5C9]} $05CA={ram[0x5CA]:X2} $05CB={ram[0x5CB]:X2} pad={ram[0x08 + ram[0x5CC]]:X2} sys={ram[0x08]:X2})");
                continue;
            }
            if (expected[0x59] == 4) { waits++; continue; }                     // left through 9D90 (D062 fade paced by full NMIs)
            if (result.UnknownRead) { fadeReads++; continue; }                 // D073 reads the PPU for some fade states
            actual[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x12 * 2));
            actual[0x4E] = 6;
            Assert.True(ClassicHalfTimeMenu.Handles(actual));
            try { ClassicHalfTimeMenu.Step(actual, prg); }
            catch (NotSupportedException e) { Assert.Fail($"case {i}: {e.Message} ($59={ram[0x59]:X2} $05C9={ram[0x5C9]} $05CA={ram[0x5CA]:X2} $05CB={ram[0x5CB]:X2} pad={ram[0x08 + ram[0x5CC]]:X2} sys={ram[0x08]:X2}); ROM $05CA={expected[0x5CA]:X2} $05C9={expected[0x5C9]}"); }
            actual[0x4E] = 6;
            ClassicActionMotionTests.AssertRam(expected, actual, $"menu 7 case {i} ($59={ram[0x59]:X2} $05C9={ram[0x5C9]} $05CA={ram[0x5CA]:X2} $05CB={ram[0x5CB]:X2} pad={ram[0x08 + ram[0x5CC]]:X2})");
            compared++;
            if (entry) entries++;
            states[ram[0x5C9]]++;
        }
        output.WriteLine($"far $12 menu 7 (05:97F5): {compared} ROM calls match ({entries} entries; states {string.Join(",", states)}); skipped {fadeReads} PPU fade reads, {waits} NMI waits, {hangs} original hangs.");
        Assert.True(entries > cases / 10 && states.All(s => s > cases / 50) && fadeReads + waits + hangs < cases / 5);
    }
}
