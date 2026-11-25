using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.c: title sub-screens 5/8 (02:AC43) and 6/9 (02:ACA9) through far $18 against the ROM (harness as in
/// <see cref="TitleSetupTests"/>: NMIs at ECBF, AE41, D191, D1A2, D068; $4F = $80; NMI on).
/// <para>Inputs: for 5/8 random RAM with the title constraints (queues idle, sound silenced or playing the title
/// music, $F4 &lt; $10). For 6/9 the state the game has there: Core's 5/8 setup on such RAM, then 0..60 Core
/// frames of 6/9 with random pads (the ROM comparison of the setup and of each frame checks that state).</para>
/// </summary>
public class TitleExitTests(ITestOutputHelper output)
{
    private const int Cases = 2000;
    private static readonly HashSet<ushort> Waits = new() { 0xAE41, 0xD191, 0xD1A2, 0xD068 };

    [SkippableFact]
    public void SetupMatchesRom() => Compare(new byte[] { 0x05, 0x08 }, 0xAC43);

    [SkippableFact]
    public void RunMatchesRom() => Compare(new byte[] { 0x06, 0x09 }, 0xACA9);

    private void Compare(byte[] subs, int entry)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiOnWaitLoop = true, NmiAt = Waits, InstructionLimit = 3_000_000 };
        var random = new Random(entry);
        var counts = new SortedDictionary<byte, int>();
        var paths = new SortedSet<string>();
        long nmis = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte sub = subs[i % subs.Length];
            byte[] ram = Image(random, sub, prg);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            string context = $"title sub {sub:X} case {i} ($08={ram[0x08]:X2} $0459={ram[0x459]:X2} $0465={ram[0x465]:X2} $05B2={ram[0x5B2]:X2} $05B6={ram[0x5B6]:X2})";
            runner.InitialPpuControl = ram[0x4C];
            SubroutineResult result = runner.Call(0xC344, expected, new CpuRegisters(0x18, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"{context}: unknown read {runner.LastUnknownSources}");
            nmis += runner.LastNmiCount;
            Step(actual, prg, ram);
            ClassicActionMotionTests.AssertRam(expected, actual, context + $" NMIs={runner.LastNmiCount}");
            counts[sub] = counts.GetValueOrDefault(sub) + 1;
            if (entry == 0xAC43) paths.Add($"movement {expected[0x459]:X2}");
            else paths.Add(expected[0x59] == sub ? "fading" : "done");
        }
        output.WriteLine($"02:{entry:X4}: {string.Join(", ", counts.Select(c => $"sub {c.Key:X}: {c.Value}"))} ROM calls match, {nmis} NMIs; {string.Join(", ", paths)}.");
        if (entry == 0xAC43) Assert.Equal(new[] { "movement 21", "movement 2A" }, paths.ToArray());   // 02:ADFD: 21 21 21 2A
        else Assert.Equal(new[] { "done", "fading" }, paths.ToArray());
    }

    /// <summary>Core's side of one far $18 call (with the wrapper effects of 07:C344).</summary>
    private static void Step(byte[] ram, ClassicPrgRom prg, byte[] before)
    {
        ram[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x18 * 2));
        ram[0x4E] = 6;
        using (ClassicNmi.Enter(prg, null, true)) ClassicTitleSetup.Step(ram, prg);
        ram[0x4E] = 6;
        ram[0xF7] = before[0xF7];
    }

    private static byte[] Image(Random random, byte sub, ClassicPrgRom prg)
    {
        byte[] ram = new byte[0x800];
        random.NextBytes(ram);
        ram[0x58] = 1;
        ram[0x4F] = 0x80;
        ram[0x4C] |= 0x80;
        ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
        ram[0x690] = ram[0x691] = ram[0x692] = 0;
        ram[0xF4] = (byte)random.Next(0x10);
        ClassicSoundDriver.Request(ram, prg, 0);
        if (random.Next(2) == 0)
        {
            ClassicSoundDriver.Request(ram, prg, 1);
            for (int f = random.Next(200); f > 0; f--) ClassicSoundDriver.Update(ram, prg);
        }
        if (sub is 0x05 or 0x08)
        {
            ram[0x59] = sub;
            return ram;
        }
        // 6/9: run the 5/8 setup, then some frames of 6/9, in Core.
        ram[0x59] = (byte)(sub - 1);
        Step(ram, prg, ram);
        for (int f = random.Next(0, 61); f > 0 && ram[0x59] == sub; f--)
        {
            ram[0x08] = (byte)random.Next(256);
            Step(ram, prg, ram);
        }
        ram[0x59] = sub;
        ram[0x08] = (byte)random.Next(256);
        ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;                            // the step's NMIs flushed the queues
        ram[0xF4] = 0;                                                          // reset every frame (07:C28A)
        return ram;
    }
}
