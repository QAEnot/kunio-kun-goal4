using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// Object-step leaves 06:9609, 06:ABB3, 06:ABDE, 07:EB8C and 07:D5EF/D0D5 against the ROM
/// on generated RAM (bank 06 mapped at $8000, as in the object step).
/// </summary>
public class ClassicObjectStepLeafTests(ITestOutputHelper output)
{
    private const int Cases = 12000;

    [SkippableTheory]
    [InlineData((ushort)0x9609)]
    [InlineData((ushort)0xABB3)]
    [InlineData((ushort)0xABDE)]
    [InlineData((ushort)0xEB8C)]
    [InlineData((ushort)0xD5EF)]
    [InlineData((ushort)0xD0D5)]
    public void LeafMatchesRomOnGeneratedState(ushort entry)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(entry);
        int changed = 0, rejected = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            byte x = (byte)(i % 3 == 0 ? random.Next(13) : 12);
            Shape(entry, ram, random, i, ref x);

            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(entry, expected, new CpuRegisters(0, x, 0), 0, 12, 13);
            if (result.UnknownRead)
            {
                Assert.Throws<NotSupportedException>(() => ClassicActionMotionTests.RunCore(entry, actual, x, 0, prg));
                rejected++;
                continue;
            }

            int coreX = x;
            try
            {
                if (entry == 0xD5EF) coreX = ClassicSpritePalette.SelectForBall(actual, x, prg);
                else if (entry == 0xD0D5) coreX = ClassicSpritePalette.BuildBuffer(actual, prg);
                else ClassicActionMotionTests.RunCore(entry, actual, x, 0, prg);
            }
            catch (NotSupportedException e) when (e.Message.Contains("stack page"))
            {
                rejected++;
                continue;
            }

            ClassicActionMotionTests.AssertRam(expected, actual, $"${entry:X4} case {i}");
            if (entry is 0xD5EF or 0xD0D5) Assert.Equal(result.Registers.X, coreX);
            if (!expected.AsSpan(0, 0x100).SequenceEqual(ram.AsSpan(0, 0x100)) ||
                !expected.AsSpan(0x200).SequenceEqual(ram.AsSpan(0x200))) changed++;
        }

        output.WriteLine($"${entry:X4}: {Cases - rejected} complete ROM calls match ({changed} changed RAM); {rejected} generated states rejected (unmodelled read or stack-page access).");
        Assert.True(changed > Cases / 20, $"Only {changed} cases changed RAM.");
        Assert.True(rejected < Cases / 50, $"{rejected} rejected states.");
    }

    [SkippableFact]
    public void BallSpriteBankMatchesRomInBank03()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xBED4);
        int changed = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            if (i % 4 != 0) ram[0x58] = 0;
            if (i % 3 == 0) ram[0x5C] &= 0xBF;
            if (i % 5 == 0) ram[0x466] = 0x81;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xBED4, expected, new CpuRegisters(0, 0, 0), 0, 6, 7);
            Assert.False(result.UnknownRead);
            ClassicSpriteBanks.SelectBallBank(actual, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"03:BED4 case {i}");
            if (actual[0x5BB] != ram[0x5BB]) changed++;
        }
        output.WriteLine($"03:BED4 (far $16): {Cases} ROM calls with bank 03 mapped match; {changed} changed $05BB.");
        Assert.True(changed > Cases / 4);
    }

    private static void Shape(ushort entry, byte[] ram, Random random, int i, ref byte x)
    {
        switch (entry)
        {
            case 0x9609:
                if (i % 2 == 0) ram[0x525] = 0;
                if (i % 3 == 0) ram[0x5C] &= 0xBF;
                if (i % 4 < 2) ram[0x74 + x] = (byte)(i % 8 < 4 ? 0x07 : 0x87);
                break;
            case 0xABB3:
            case 0xABDE:
                for (int p = 0; p < 12; p++)
                {
                    if (random.Next(4) == 0) ram[0x459 + p] = (byte)(random.Next(2) == 0 ? 0x14 : 0x94);
                    if (random.Next(4) != 0) ram[0x4CA + p] = (byte)random.Next(13);
                }
                break;
            case 0xEB8C:
                ram[0xF4] = (byte)random.Next(0x40);
                ram[0x58] = (byte)(i % 6 == 5 ? random.Next(256) : i % 5);
                if (i % 4 == 0) ram[0x74 + x] = 0x7F;
                ram[0x50E] = (byte)((i % 7) switch { 0 => 0, 1 => 0x80, 2 => 0x01, 3 => 0x02, 4 => 0x06, _ => random.Next(256) });
                if (i % 2 == 0) ram[0x360 + 12] = (byte)random.Next(3);
                if (i % 2 == 0) ram[0x327 + 12] = (byte)random.Next(3);
                break;
            case 0xD5EF:
            case 0xD0D5:
                if (i % 4 == 0) ram[0x466] = (byte)(random.Next(2) == 0 ? 0x01 : 0x81);
                ram[0x5AC] = (byte)random.Next(8);
                ram[0x5AD] = (byte)random.Next(8);
                for (int k = 0; k < 4; k++) ram[0x5AE + k] = (byte)random.Next(0x10);
                if (i % 3 == 0) ram[0x5B4] = 0;
                else if (i % 3 == 1) ram[0x5B4] = (byte)(random.Next(4) << 4);
                if (i % 2 == 0) ram[0x5B2] &= 0xFE;
                break;
        }
    }
}
