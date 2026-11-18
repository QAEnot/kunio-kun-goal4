using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicResultsScreenTests(ITestOutputHelper output)
{
    // PCs of the original's NMI waits (D062 fade loop, AE3D eight frames, D187 palette/brightness wait).
    private static readonly string[] Waits = { "D068", "D06B", "AE41", "AE43", "D191", "D194", "D1A2", "D1A4" };

    [SkippableFact]
    public void ResultsScreenMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiOnWaitLoop = true, InstructionLimit = 400000 };
        var random = new Random(0xBB5D);
        var perSub = new int[11];
        int compared = 0, waits = 0, hangs = 0, unknown = 0;
        for (int i = 0; i < 6000; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            int sub = random.Next(11);
            ram[0x58] = 3; ram[0x59] = (byte)sub;
            ram[0x61F] = (byte)random.Next(8);
            ram[0x58C] = (byte)(random.Next(4) == 0 ? 0xFF : random.Next(7));
            ram[0x589] = (byte)(random.Next(3) == 0 ? 1 : random.Next(256));
            ram[0x58A] = (byte)(random.Next(3) == 0 ? 1 : random.Next(4));
            ram[0x96] = (byte)random.Next(10); ram[0x95] = (byte)random.Next(0x20);
            ram[0xA0] = (byte)random.Next(10); ram[0x93] = (byte)(random.Next(3) == 0 ? 1 : random.Next(256));
            ram[0x459] = (byte)(random.Next(0x0F) | (random.Next(2) << 7));   // score-screen movements 02:B09D
            ram[0x94] = 0; ram[0x87] = (byte)random.Next(4); ram[0x46C] = 0;
            ram[0x479] = (byte)(random.Next(2) == 0 ? 0xFF : random.Next(0x0F));   // pending movement of object 0
            foreach (int x in new[] { 1, 0x0C }) ram[0x459 + x] = (byte)(random.Next(0x2B) | (random.Next(2) << 7));   // victory movements 02:B6EF
            ram[0xF4] = (byte)random.Next(0x10);
            ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
            ram[0x4C] &= 0xFB;
            ram[0x7E1] = 0x8D; ram[0x7E3] = 0x40; ram[0x7E4] = 0x60;
            ram[0x606] = (byte)random.Next(0x40); ram[0x60A] = (byte)(random.Next(2) == 0 ? 0xFF : 0);
            ram[0x609] = (byte)random.Next(0x40); ram[0x60B] = (byte)random.Next(0x20);
            if (random.Next(3) == 0) ram[0x605] = (byte)(0x80 | (ram[0x605] & 0x0C));
            if (random.Next(3) != 0) ram[0x08] &= 0xCF;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            string context = $"results case {i} ($59={sub} $058C={ram[0x58C]:X2} $0589={ram[0x589]:X2} $058A={ram[0x58A]:X2} $A0={ram[0xA0]} $93={ram[0x93]:X2})";
            SubroutineResult result;
            try { result = runner.Call(0xC344, expected, new CpuRegisters(0x2F, 0, 0), 0, 12, 13); }
            catch (InvalidOperationException e) when (e.Message.Contains("exceeded") && Waits.Any(pc => e.Message.Contains("PC $" + pc))) { waits++; continue; }
            catch (Exception e) when (e is UnsupportedOpcodeException || (e is InvalidOperationException && e.Message.Contains("exceeded")))
            {
                hangs++;
                bool threw = false;
                try { Run(actual, prg); } catch (NotSupportedException) { threw = true; }
                Assert.True(threw, $"{context}: ROM {e.Message}, Core did not stop");
                continue;
            }
            if (result.UnknownRead) { unknown++; continue; }
            try { Run(actual, prg); }
            catch (NotSupportedException e) { Assert.Fail($"{context}: {e.Message}"); }
            ClassicActionMotionTests.AssertRam(expected, actual, context + $" NMIs={runner.LastNmiCount}");
            compared++; perSub[sub]++;
        }
        output.WriteLine($"far $2F (02:BB5D): {compared} ROM calls match (sub-screens {string.Join(",", perSub)}); skipped {waits} NMI waits, {unknown} unknown reads, {hangs} original hangs.");
        Assert.True(perSub.All(n => n > 50), "a sub-screen was not exercised");
    }

    private static void Run(byte[] ram, ClassicPrgRom prg)
    {
        ClassicCpuSpace.FarCallEffects(ram, prg, 0x2F);
        ClassicResultsScreen.Step(ram, prg);
        ram[0x4E] = 6;                                                          // wrapper bank restore after the call
    }
}
