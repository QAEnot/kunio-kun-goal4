using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicBallMotionTests(ITestOutputHelper output)
{
    [SkippableTheory]
    [InlineData((ushort)0x9CC9)]
    [InlineData((ushort)0x9475)]
    [InlineData((ushort)0x949C)]
    [InlineData((ushort)0x9867)]
    [InlineData((ushort)0xA47D)]
    [InlineData((ushort)0xA4D8)]
    [InlineData((ushort)0xF4C1)]
    [InlineData((ushort)0x9642)]
    [InlineData((ushort)0x98D3)]
    [InlineData((ushort)0xF5E4)]
    [InlineData((ushort)0xF691)]
    [InlineData((ushort)0xF67D)]
    [InlineData((ushort)0xF96A)]
    public void BallFlightAndLaunchHelpersMatchOriginalRom(ushort entry)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(entry);
        for (int i = 0; i < 12000; i++)
        {
            byte[] ram = new byte[0x800]; random.NextBytes(ram);
            byte x = (byte)(i % 13), a = (byte)i;
            byte y = (byte)(i % 13);
            if (entry == 0xF96A)
            {
                ram[0x28] = 11; ram[0x29] = 2; y = (byte)(i & 1);
                ram[0x4D6] = (byte)(i % 12);
            }
            if (entry == 0xF691 && i % 4 == 0)
            {
                int delta = (i % 2 == 0 ? 1 : -1) * (i >> 3);
                int px = (ram[0x314 + x] | ram[0x327 + x] << 8) + delta;
                int py = (ram[0x34D + x] | ram[0x360 + x] << 8) + (i % 8 == 0 ? delta : -delta);
                ram[0x2E] = unchecked((byte)px); ram[0x2F] = unchecked((byte)(px >> 8));
                ram[0x30] = unchecked((byte)py); ram[0x31] = unchecked((byte)(py >> 8));
            }
            if (i % 8 == 0) ram[0x2C] = ram[0x2D] = 0;
            if (i % 8 == 1) { ram[0x1C] = (byte)(i % 4); ram[0x1D] = ram[0x1E] = 0; ram[0x2C] = 1; ram[0x2D] = 0; }
            if (i % 5 == 0) ram[0x2B] = 0x10;
            if (i % 3 == 0) ram[0x386 + x] = (byte)(i % 2 == 0 ? 0 : 0x80);
            if (i % 3 == 0) ram[0x3E8 + x] = ram[0x3F6 + x] = ram[0x404 + x] = ram[0x412 + x] = ram[0x420 + x] = ram[0x42E + x] = 0;
            if (entry == 0x98D3)
            {
                ram[0x420 + x] = (byte)i; ram[0x42E + x] = (byte)(i % 9);
                ram[0x386 + x] = (byte)(i % 64);
                ram[0x43C + x] = 0x80; ram[0x44A + x] = 0;
            }
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            var result = runner.Call(entry, expected, new CpuRegisters(a, x, y), 0, 12, 13);
            Assert.False(result.UnknownRead);
            ClassicActionMotionTests.RunCore(entry, actual, x, a, prg, y);
            ClassicActionMotionTests.AssertRam(expected, actual, $"ball motion ${entry:X4}, case {i}");
        }
        output.WriteLine($"${entry:X4}: 12000 complete ROM calls match RAM; flight prediction uses bounded physical inputs.");
    }
}
