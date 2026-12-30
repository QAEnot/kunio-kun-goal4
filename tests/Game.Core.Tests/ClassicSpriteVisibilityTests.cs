using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>far $14 = 04:B204 (visibility, culling, depth sort) and the markers 06:BECC/07:CBD6 against the ROM on generated RAM.</summary>
public class ClassicSpriteVisibilityTests(ITestOutputHelper output)
{
    private const int Cases = 24000;

    [Fact]
    public void ExtendedVisibilityEntryChangesProjectionForTheNextObject()
    {
        var image = new byte[ClassicMatch.StateSize];
        var cpu = new ClassicImage(image);
        cpu.SpriteCount = 2;
        cpu.SpriteList(0) = 23;
        cpu.SpriteList(1) = 0;
        cpu.Slot(23).XLow = 16;
        cpu.Slot(0).XLow = 8;

        ClassicSpriteVisibility.Update(image);

        Assert.Equal(1, cpu.Camera.ProjectionX);
        Assert.Equal(7, cpu.Slot(0).ScreenX);
        Assert.Equal(1, cpu.SpriteCount);
        Assert.Equal(23, cpu.SpriteList(0));
    }

    [SkippableFact]
    public void VisibilityMatchesRomInBank04()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xB204);
        int visible = 0, removed = 0, sorted = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            int count = i % 9 == 0 ? 0 : random.Next(1, 0x20);
            ram[0xF4] = (byte)count;
            if (i % 3 != 0) ram[0xF3] = 0;
            for (int k = 0; k < 0x20; k++)
            {
                int entry = random.Next(0x13);
                if (random.Next(3) == 0) entry |= 0x20;
                if (random.Next(4) == 0) entry |= 0x40;
                if (random.Next(8) == 0) entry = random.Next(0x100);
                ram[0xA1 + k] = (byte)entry;
            }
            for (int y = 0; y < 0x20; y++)
            {
                // Most objects near the camera copy so that all culling branches are reached.
                if (random.Next(4) != 0) ram[0x327 + y] = (byte)(ram[0xF1] + random.Next(2));
                if (random.Next(4) != 0) ram[0x360 + y] = (byte)(ram[0xF3] + random.Next(2) - 1);
                if (random.Next(3) != 0) ram[0x399 + y] = (byte)(random.Next(2) == 0 ? 0 : 0xFF);
            }

            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xB204, expected, new CpuRegisters(0, 0, 0), 0, 8, 9);
            Assert.False(result.UnknownRead);
            ClassicSpriteVisibility.Update(actual);
            ClassicActionMotionTests.AssertRam(expected, actual, $"04:B204 case {i}");
            for (int y = 0; y <= 0x12; y++) if (expected[0xD9 + y] != 0) { visible++; break; }
            if (expected[0xF4] < count) removed++;
            if (expected[0x1C] != 0 && count > 1) sorted++;
        }

        output.WriteLine($"04:B204 (far $14): {Cases} ROM calls match; {visible} with a visible object, {removed} with culled entries, {sorted} with swaps in the last sort pass.");
        Assert.True(visible > Cases / 5);
        Assert.True(removed > Cases / 2);
        Assert.True(sorted > Cases / 20);
    }

    [SkippableFact]
    public void MarkersMatchRomInBank06()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xBECC);
        int follow = 0, overview = 0, hidden = 0, rejected = 0, executed = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            ram[0xF4] = (byte)random.Next(0x10);
            if (i % 4 != 0) ram[0x5C] &= 0xFD;
            if (i % 3 == 0) ram[0x59] = 1;
            for (int x = 0x0E; x < 0x13; x++)
            {
                int movement = random.Next(6) | (random.Next(2) << 7);
                ram[0x459 + x] = (byte)(random.Next(40) == 0 ? random.Next(0x100) : movement);
            }
            for (int n = 0; n < 0x10; n++)
                ram[0x568 + n] = (byte)(random.Next(4) == 0 ? 0x80 | random.Next(0x80) : random.Next(0x0D));
            for (int y = 0; y < 0x0D; y++)
            {
                // Targets near the camera copy so that both the follow and the overview paths occur.
                if (random.Next(3) != 0) ram[0x327 + y] = ram[0xF1];
                if (random.Next(3) != 0) ram[0x360 + y] = ram[0xF3];
            }

            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            try { ClassicMarkers.Run(actual, prg); }
            catch (NotSupportedException) { rejected++; continue; }
            catch (ArgumentOutOfRangeException) { rejected++; continue; }
            SubroutineResult result = runner.Call(0xBECC, expected, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead);
            ClassicActionMotionTests.AssertRam(expected, actual, $"06:BECC case {i}");
            executed++;
            for (int x = 0x0E; x < 0x13; x++)
            {
                if (expected[0x74 + x] == 0x7F) hidden++;
                else if (expected[0x399 + x] == 0 && expected[0x386 + x] == 0) overview++;
                else follow++;
            }
        }

        output.WriteLine($"06:BECC: {executed} ROM calls match ({rejected} states rejected: unknown marker handler or stack-page list entry); markers: {follow} follow, {overview} overview, {hidden} hidden.");
        Assert.True(executed > Cases * 3 / 4);
        Assert.True(follow > 1000 && overview > 1000 && hidden > 1000);
    }
}
