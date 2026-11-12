using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicPassSetupTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void BallHandlerSelectionMatchesOriginalForAllMovementBytes()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        for (byte x = 0; x <= 12; x++)
        for (int movement = 0; movement < 256; movement++)
        {
            byte[] actual = new byte[0x800]; actual[0x459 + x] = (byte)movement;
            var bus = new NesBus(LocalAssets.Rom!); bus.LoadRam(actual); bus.Mapper.SetState(0, 12, 13);
            var cpu = new Cpu6502(bus) { PC = 0x8C9D, X = x };
            for (int step = 0; step < 8; step++) cpu.Step();
            Assert.Equal(cpu.PC, ClassicBallPass.ResolveHandler(actual, x, prg));
            Assert.False(bus.UnknownRead);
            ClassicActionMotionTests.AssertRam(bus.Ram.ToArray(), actual, $"ball selector X={x}, movement={movement}");
        }
        output.WriteLine("06:8C9D: 3328 ball handler selections match ROM.");
    }

    [SkippableTheory]
    [InlineData((ushort)0x8E8F)]
    [InlineData((ushort)0x977B)]
    [InlineData((ushort)0x97B1)]
    [InlineData((ushort)0x983F)]
    public void CompletePassHandlerAndLandingHelpersMatchRom(ushort entry)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(entry);
        for (int i = 0; i < 12000; i++)
        {
            byte[] ram = BoundedState(random, i);
            ram[0x333] = (byte)(1 + i % 2); ram[0x359] = (byte)(64 + i % 128); ram[0x36C] = 0;
            ram[0x402] = (byte)(i % 2 == 0 ? 1 : 0xFF); ram[0x41E] = 0;
            ram[0x43A] = (byte)(i % 3 == 0 ? 0xFF : 1); // Z velocity high
            ram[0x448] = 0x80; ram[0x456] = 0;
            if (i % 3 == 0) { ram[0x392] = 0xFC; ram[0x3A5] = 0xFF; }
            ram[0x58] = (byte)(i % 4 == 0 ? 1 : 0);
            if (i % 5 == 0) ram[0xE5] = 0;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            var result = runner.Call(entry, expected, new CpuRegisters(0, 12, 0), 0, 12, 13);
            Assert.False(result.UnknownRead);
            ClassicActionMotionTests.RunCore(entry, actual, 12, 0, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"pass/landing ${entry:X4} case {i}");
        }
        output.WriteLine($"${entry:X4}: 12000 complete ROM calls match on bounded ball states and synthetic terrain.");
    }

    [SkippableFact]
    public void CompletePassSetupMatchesRomAcrossBoundedMatchStates()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xA2FA);
        for (int i = 0; i < 12000; i++)
        {
            byte[] ram = BoundedState(random, i);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            var result = runner.Call(0xA2FA, expected, new CpuRegisters(0, 12, (byte)(i % 12)), 0, 12, 13);
            Assert.False(result.UnknownRead);
            ClassicPassSetup.Initialize(actual, 12, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"pass setup case {i}");
        }
        output.WriteLine("06:A2FA: 12000 complete ROM pass setup calls match on bounded match states.");
    }

    internal static byte[] BoundedState(Random random, int i)
    {
        byte[] ram = new byte[0x800]; random.NextBytes(ram);
        ram[0x57] = (byte)(i % 4 == 0 ? 0xA1 : 0x81); ram[0x58] = ram[0x5C] = ram[0x5FC] = 0;
        ram[0x4D6] = (byte)(i % 12);
        for (int x = 0; x <= 12; x++)
        {
            ram[0x327 + x] &= 3; ram[0x360 + x] = 0;
            ram[0x386 + x] = (byte)(i % 16); ram[0x399 + x] = 0;
            ram[0x4A3 + x] &= 0x80;
            ram[0x4B0 + x] = (byte)(i % 4 == 0 ? 0xFF : ram[0x4B0 + x] & 0xE0);
            ram[0x130 + x] = (byte)(i % 4);
        }
        ram[0x465] = (byte)(i % 2 == 0 ? 4 : 0x84);
        // Safe synthetic terrain pointers for complete handler tests.
        ram[0x40] = 0; ram[0x41] = 6; ram[0x5F3] = 6; ram[0x5FB] &= 0xF3; ram[0x5F4] = (byte)(i % 5);
        ram[0x5F0] = (byte)(i % 6);
        for (int a = 0x600; a < 0x640; a += 2) { ram[a] = 0x80; ram[a + 1] = 6; }
        for (int a = 0x680; a < 0x700; a += 2) { ram[a] = 0; ram[a + 1] = 7; }
        return ram;
    }
}
