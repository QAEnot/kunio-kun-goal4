using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicGroundMovementTests
{
    private readonly ITestOutputHelper _output;
    public ClassicGroundMovementTests(ITestOutputHelper output) => _output = output;

    [SkippableTheory]
    [MemberData(nameof(PlayerMovementCases.All), MemberType = typeof(PlayerMovementCases))]
    public void IdleAndMoveMatchCompleteRomCallsOnBoundedMatchStates(ushort entry, byte movement)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { InstructionLimit = 20000 };
        var random = new Random(entry);
        int rejected = 0, hpChanged = 0, movementChanged = 0, hardware = 0;
        string lastHardware = "";
        for (int i = 0; i < 12000; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            byte x = (byte)(i % 12);
            ram[0x459 + x] = (byte)(movement | (i % 2 == 0 ? 0x80 : 0));
            ram[0x57] = 0x81; ram[0x58] = ram[0x5C] = ram[0x5FC] = 0;
            ram[0x327 + x] = (byte)(1 + i % 2);
            ram[0x314 + x] = (byte)(40 + i % 150);
            ram[0x34D + x] = (byte)(40 + i % 150); ram[0x360 + x] = 0;
            ram[0x386 + x] = (byte)(i % 2 == 0 ? 0 : 0xFC); ram[0x399 + x] = (byte)(i % 2 == 0 ? 0 : 0xFF);
            ram[0x94 + x] = 0; ram[0x87 + x] = (byte)(i % 8); ram[0x46C + x] = PlayerMovementCases.Subtype(entry, movement, i);
            ram[0x130 + x] = (byte)(i % 4); ram[0x5F0] = (byte)(i % 6);
            ram[0xD9 + x] = 1;
            ram[0x3E8 + x] = (byte)i; ram[0x3F6 + x] = (byte)(i % 2 == 0 ? 1 : 0xFE);
            ram[0x404 + x] = (byte)i; ram[0x412 + x] = 0;
            ram[0x40] = 0; ram[0x41] = 6; ram[0x5F3] = 6; ram[0x5FB] &= 0xF3; ram[0x5F4] = (byte)(i % 5);
            for (int a = 0x600; a < 0x640; a += 2) { ram[a] = 0x80; ram[a + 1] = 6; }
            for (int a = 0x680; a < 0x700; a += 2) { ram[a] = 0; ram[a + 1] = 7; }
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(entry, expected,
                new CpuRegisters(0, x, unchecked((byte)(ram[0x459 + x] << 1))), 0, 12, 13);
            if (result.UnknownRead)
            {
                hardware++; // the ROM read PPU/IO: the outcome depends on hardware that is not modelled
                lastHardware = $"case {i}: {runner.LastUnknownSources}";
                continue;
            }
            try { ClassicActionMotionTests.RunCore(entry, actual, x, 0, prg); }
            catch (NotSupportedException e) when (e.Message.Contains("stack page"))
            {
                rejected++; // random hitbox/animation pointers reached stack bytes (return addresses)
                continue;
            }
            ClassicActionMotionTests.AssertRam(expected, actual, $"handler ${entry:X4}, case {i}");
            if (!expected.AsSpan(0x4E4, 12).SequenceEqual(ram.AsSpan(0x4E4, 12))) hpChanged++;
            if ((expected[0x459 + x] & 0x7F) != movement) movementChanged++;
        }
        _output.WriteLine($"${entry:X4}: {12000 - rejected - hardware} complete ROM calls match on bounded states ({rejected} rejected: stack-page pointers; {hpChanged} changed HP, {movementChanged} left the movement); dry/wet synthetic terrain, valid animation starts, no wind.");
        if (hardware > 0) _output.WriteLine($"{hardware} ROM calls read hardware registers and were skipped (last {lastHardware}).");
        Assert.True(rejected + hardware < 12000 / 20, $"{rejected} rejected states, {hardware} hardware reads.");
    }
}
