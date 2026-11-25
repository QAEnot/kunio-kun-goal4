using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.d: title sub-screen A (02:ACBD) through far $18 against the ROM (harness as in
/// <see cref="TitleSetupTests"/>). Inputs: the state the game has there — Core's sub 8 setup and sub 9 frames until
/// the fade is done, then 0..300 Core frames of sub A with random pads without Start/Select (Start leaves the title);
/// the compared frame has random pads, Start included. Every one of those Core frames is the code compared here.
/// In a third of the cases the state $95 (1 or 2), player 0's X, the ball's screen/X and the carry flag $0492 bit 6
/// are randomised to reach the rare branches of AD28/AD3B.
/// </summary>
public class TitleMenuEntryTests(ITestOutputHelper output)
{
    private const int Cases = 2000;
    private static readonly HashSet<ushort> Waits = new() { 0xAE41, 0xD191, 0xD1A2, 0xD068 };

    [SkippableFact]
    public void SubScreenAMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiOnWaitLoop = true, NmiAt = Waits, InstructionLimit = 3_000_000 };
        var random = new Random(0xACBD);
        var paths = new SortedSet<string>();
        long nmis = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = Image(random, prg);
            foreach (string p in Paths(ram)) paths.Add(p);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            string context = $"title sub A case {i} ($95={ram[0x95]:X2} $08={ram[0x08]:X2} $0314={ram[0x314]:X2} $0459={ram[0x459]:X2} $0492={ram[0x492]:X2} $0333={ram[0x333]:X2} $0320={ram[0x320]:X2})";
            runner.InitialPpuControl = ram[0x4C];
            SubroutineResult result = runner.Call(0xC344, expected, new CpuRegisters(0x18, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"{context}: unknown read {runner.LastUnknownSources}");
            nmis += runner.LastNmiCount;
            Step(actual, prg, ram);
            ClassicActionMotionTests.AssertRam(expected, actual, context + $" NMIs={runner.LastNmiCount}");
            paths.Add(expected[0x58] == 2 ? "start → menus" : "wait");
        }
        output.WriteLine($"02:ACBD: {Cases} ROM calls match, {nmis} NMIs; paths {string.Join(", ", paths)}.");
        string[] required =
        {
            "state 0", "state 1", "state 2", "1:key", "1:x70", "1:running", "2:edge E0", "2:edge 20", "2:carried",
            "2:ball on screen", "2:ball left", "2:ball right of screen 0", "2:ball left of screen 0", "start → menus", "wait",
        };
        Assert.Empty(required.Except(paths));
    }

    [SkippableFact]
    public void SubScreen7IsNotPortedHere()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        byte[] ram = new byte[0x800];
        ram[0x58] = 1; ram[0x59] = 7;
        Assert.Throws<NotSupportedException>(() => ClassicTitleSetup.Step(ram, prg));
        ram[0x59] = 0x0A; ram[0x95] = 3;
        Assert.Throws<NotSupportedException>(() => ClassicTitleMenuEntry.KickScript(ram, prg));
    }

    private static IEnumerable<string> Paths(byte[] ram)
    {
        int state = ram[0x95];
        yield return $"state {state}";
        if (state == 1) yield return (ram[0x08] & 0x30) != 0 || ram[0x08] != 0 ? "1:key" : ram[0x314] >= 0x70 ? "1:x70" : "1:running";
        if (state != 2) yield break;
        if (ram[0x314] >= 0xE0) yield return "2:edge E0";
        else if (ram[0x314] < 0x20) yield return "2:edge 20";
        if ((ram[0x492] & 0x40) != 0) { yield return "2:carried"; yield break; }
        if (ram[0x333] == 0) yield return ram[0x320] >= 0x08 ? "2:ball on screen" : "2:ball left";
        else yield return ram[0x333] >= 0x80 ? "2:ball left of screen 0" : "2:ball right of screen 0";
    }

    private static void Step(byte[] ram, ClassicPrgRom prg, byte[] before)
    {
        ram[0xF6] = prg.ReadByte(ClassicRomAddress.Source(7, 0xC371 + 0x18 * 2));
        ram[0x4E] = 6;
        using (ClassicNmi.Enter(prg, null, true)) ClassicTitleSetup.Step(ram, prg);
        ram[0x4E] = 6;
        ram[0xF7] = before[0xF7];
    }

    private static byte[] Image(Random random, ClassicPrgRom prg)
    {
        byte[] ram = new byte[0x800];
        random.NextBytes(ram);
        ram[0x58] = 1;
        ram[0x4F] = 0x80;
        ram[0x4C] |= 0x80;
        ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
        ram[0x690] = ram[0x691] = ram[0x692] = 0;
        ram[0xF4] = 0;
        ClassicSoundDriver.Request(ram, prg, 0);
        ram[0x59] = 0x08;
        Step(ram, prg, ram);                                                    // AC43
        for (int f = 0; f < 200 && ram[0x59] == 0x09; f++) { ram[0x08] = 0; Frame(ram, prg); }
        Assert.Equal(0x0A, ram[0x59]);
        for (int f = random.Next(0, 301); f > 0; f--)
        {
            ram[0x08] = (byte)(random.Next(3) == 0 ? random.Next(256) & 0xCF : 0);
            Frame(ram, prg);
        }
        ram[0x08] = (byte)(random.Next(5) == 0 ? random.Next(256) : random.Next(3) == 0 ? random.Next(256) & 0xCF : 0);
        if (random.Next(2) == 0) ram[0x300] ^= 0x04;
        if (random.Next(3) == 0)
        {
            // Positions the scripted run reaches only rarely: player 0's X, the ball's screen and X, the carry flag
            // (the comparison with the ROM covers whatever these lead to).
            ram[0x95] = (byte)random.Next(1, 3);
            ram[0x314] = (byte)random.Next(256);
            ram[0x333] = (byte)(random.Next(3) switch { 0 => 0, 1 => 1, _ => 0xFF });
            ram[0x320] = (byte)(random.Next(2) == 0 ? random.Next(0x10) : random.Next(256));
            ram[0x492] = (byte)(ram[0x492] & 0xBF | (random.Next(2) == 0 ? 0x40 : 0));
            if (random.Next(2) == 0) ram[0x08] = 0;
        }
        return ram;
    }

    // One step of the main loop as far as these sub-screens see it: queues flushed and the sprite list reset
    // between steps (07:C28A), the frame counter $0300 advanced (C486).
    private static void Frame(byte[] ram, ClassicPrgRom prg)
    {
        Step(ram, prg, ram);
        ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
        ram[0xF4] = 0;
        ram[0x300]++;
    }
}
