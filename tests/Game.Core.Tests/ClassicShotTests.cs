using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>Ball movement 05 (shot) and its bank-04/bank-06 routines against the ROM.</summary>
public class ClassicShotTests(ITestOutputHelper output)
{
    private const int Cases = 12000;

    [SkippableTheory]
    [InlineData((ushort)0x8EE9, 12, 13)]
    [InlineData((ushort)0x96DA, 12, 13)]
    [InlineData((ushort)0xA187, 12, 13)]
    [InlineData((ushort)0xBA1B, 8, 9)]
    [InlineData((ushort)0xBB1E, 8, 9)]
    [InlineData((ushort)0xBBEC, 8, 9)]
    [InlineData((ushort)0xBCE3, 8, 9)]
    [InlineData((ushort)0xBDE3, 8, 9)]
    public void ShotRoutinesMatchRom(ushort entry, int r6, int r7)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(entry);
        int rejected = 0, ordinary = 0, supers = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = ShotState(random, i, prg);
            if ((ram[0x50F] & 0x7F) == 0) ordinary++; else supers++;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            runner.InitialPpuOpenBus = expected[0x4C];                          // Core's open-bus model (E4.12)
            SubroutineResult result = runner.Call(entry, expected, new CpuRegisters(0, 12, 0), 0, r6, r7);
            if (result.UnknownRead)
            {
                Assert.Throws<NotSupportedException>(() => ClassicActionMotionTests.RunCore(entry, actual, 12, 0, prg));
                rejected++;
                continue;
            }
            try { ClassicActionMotionTests.RunCore(entry, actual, 12, 0, prg); }
            catch (NotSupportedException e) when (e.Message.Contains("stack page")) { rejected++; continue; }
            ClassicActionMotionTests.AssertRam(expected, actual, $"${entry:X4} case {i}");
        }
        Assert.True(rejected < Cases / 50, $"{rejected} states rejected.");
        output.WriteLine($"${entry:X4}: {Cases - rejected} complete ROM calls match ({ordinary} with super number 0, {supers} with others); {rejected} synthetic states rejected.");
    }

    /// <summary>Contact-capable match state with a shot in progress or starting (ball movement 05).</summary>
    internal static byte[] ShotState(Random random, int i, ClassicPrgRom prg)
    {
        byte[] ram = ClassicBallRollTests.ContactState(random, i, prg, out _);
        ram[0x465] = (byte)(i % 3 == 0 ? 5 : 0x85);
        ram[0x50F] = (byte)((i % 2 == 0 ? 0 : random.Next(0x2C)) | (i % 3 == 0 ? 0 : 0x80));
        ram[0x510] = (byte)(i % 4 == 0 ? 0 : random.Next(0x10));
        ram[0x512] = (byte)(i % 2 == 0 ? 0 : 0xFF);
        ram[0x50E] = (byte)(random.Next(2) == 0 ? 0 : 0x80);
        ram[0x4C9] = (byte)(i % 3 == 0 ? 0 : random.Next(64));
        ram[0x94 + 12] = (byte)random.Next(4); ram[0x87 + 12] = (byte)random.Next(4);
        ram[0x5C] &= 0x4C;
        if (i % 5 == 0) ram[0x399 + 12] = 0xFF;
        return ram;
    }
}
