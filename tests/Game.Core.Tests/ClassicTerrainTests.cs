using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicTerrainTests
{
    private readonly ITestOutputHelper _output;
    public ClassicTerrainTests(ITestOutputHelper output) => _output = output;

    [SkippableTheory]
    [InlineData(0x693)]
    [InlineData(0x6B6)]
    [InlineData(0x6D9)]
    public void FieldUploadHonoursQueuePriorityAndTransition(int pending)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var oracle = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, InitialPpuControl = 0 };
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x4F] = 0xC0;
        ram[0x59] = 2;
        ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
        ram[pending] = pending == 0x6D9 ? (byte)0x3F : (byte)0x20;
        ram[pending + 2] = 1;
        ram[0x5F0] = 1;
        ram[0x5E8] = 0x20;
        ram[0x5EC] = 0x61;
        var reference = (byte[])ram.Clone();
        foreach (byte sub in new byte[] { 2, 1, 2 })
        {
            ram[0x5A] = reference[0x5A] = sub;
            var result = oracle.Call(0xF340, reference, new CpuRegisters(), 0, 6, 7);
            Assert.False(result.UnknownRead);
            ClassicHeadlessHost.FieldUpload(ram, 2, false);
            Assert.Equal(reference[pending], ram[pending]);
            Assert.Equal(reference[0x5E8..0x5F1], ram[0x5E8..0x5F1]);
        }
    }

    [SkippableTheory]
    [InlineData((ushort)0xE6F0)]
    [InlineData((ushort)0xA021)]
    [InlineData((ushort)0xD7F3)]
    [InlineData((ushort)0xCD2F)]
    public void TerrainAndLandingMatchRomWithSyntheticTileMaps(ushort entry)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var random = new Random(entry);
        for (int i = 0; i < 12000; i++)
        {
            byte[] initial = new byte[0x800];
            random.NextBytes(initial);
            byte x = (byte)(i % 13);
            initial[0x40] = 0; initial[0x41] = 6;
            initial[0x5F3] = 6;
            initial[0x5F4] = (byte)(i % 5);
            initial[0x5FB] &= 0xF3;
            initial[0x327 + x] &= 3;
            initial[0x360 + x] &= 1;
            initial[0x130 + x] = (byte)(i % 4);
            initial[0x5F0] = (byte)(i % 6);
            initial[0x58] = (byte)(i % 4 == 0 ? 1 : 0);
            // Three synthetic RAM-resident lookup levels; no private tile data.
            for (int a = 0x600; a < 0x640; a += 2) { initial[a] = 0x80; initial[a + 1] = 6; }
            for (int a = 0x680; a < 0x700; a += 2) { initial[a] = 0; initial[a + 1] = 7; }
            byte[] expected = (byte[])initial.Clone(), actual = (byte[])initial.Clone();
            SubroutineResult result = runner.Call(entry, expected, new CpuRegisters((byte)i, x, (byte)(i >> 8)), 0, 12, 13);
            Assert.False(result.UnknownRead);
            ClassicActionMotionTests.RunCore(entry, actual, x, (byte)i, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"terrain ${entry:X4}, case {i}");
        }
        _output.WriteLine($"${entry:X4}: 12000 original-ROM calls with synthetic RAM tile maps match Core.");
    }
}
