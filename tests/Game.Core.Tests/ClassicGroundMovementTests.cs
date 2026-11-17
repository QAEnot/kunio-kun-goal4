using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicGroundMovementTests
{
    private readonly ITestOutputHelper _output;
    public ClassicGroundMovementTests(ITestOutputHelper output) => _output = output;

    [SkippableTheory]
    [InlineData((ushort)0x80FA, (byte)1)]
    [InlineData((ushort)0x83F3, (byte)0x20)]
    [InlineData((ushort)0x844D, (byte)0x21)]
    [InlineData((ushort)0x867F, (byte)0x0F)]
    [InlineData((ushort)0x837D, (byte)0x11)]
    [InlineData((ushort)0x84F5, (byte)0x22)]
    [InlineData((ushort)0x8721, (byte)0x30)]
    [InlineData((ushort)0x87C2, (byte)0x52)]
    [InlineData((ushort)0x8A05, (byte)0x3B)]
    [InlineData((ushort)0x8A05, (byte)0x42)]
    [InlineData((ushort)0x84E8, (byte)0x19)]
    [InlineData((ushort)0x8A58, (byte)0x58)]
    [InlineData((ushort)0x8A40, (byte)0x5B)]
    [InlineData((ushort)0xA5A7, (byte)1)]
    [InlineData((ushort)0x8296, (byte)9)]
    [InlineData((ushort)0x82B0, (byte)0x0A)]
    [InlineData((ushort)0x8200, (byte)0x04)]
    [InlineData((ushort)0x8200, (byte)0x05)]
    [InlineData((ushort)0x827C, (byte)0x08)]
    [InlineData((ushort)0x8AC9, (byte)0x54)]
    [InlineData((ushort)0x88E1, (byte)0x31)]
    [InlineData((ushort)0x87FC, (byte)0x3C)]
    [InlineData((ushort)0x8835, (byte)0x5A)]
    [InlineData((ushort)0x81A7, (byte)0x02)]
    [InlineData((ushort)0x838D, (byte)0x16)]
    [InlineData((ushort)0x8ADF, (byte)0x5C)]
    [InlineData((ushort)0x8AE6, (byte)0x41)]
    [InlineData((ushort)0x84A8, (byte)0x28)]
    [InlineData((ushort)0x84A8, (byte)0x29)]
    [InlineData((ushort)0x8709, (byte)0x45)]
    [InlineData((ushort)0x86EA, (byte)0x53)]
    [InlineData((ushort)0x8A96, (byte)0x3E)]
    [InlineData((ushort)0x8A96, (byte)0x3F)]
    [InlineData((ushort)0x8ABE, (byte)0x40)]
    [InlineData((ushort)0x81BA, (byte)0x2D)]
    [InlineData((ushort)0x81EA, (byte)0x2E)]
    [InlineData((ushort)0x8215, (byte)0x03)]
    [InlineData((ushort)0x825F, (byte)0x07)]
    [InlineData((ushort)0x82CA, (byte)0x0C)]
    [InlineData((ushort)0x8310, (byte)0x0B)]
    [InlineData((ushort)0x834C, (byte)0x0D)]
    [InlineData((ushort)0x84CB, (byte)0x12)]
    [InlineData((ushort)0x84D6, (byte)0x26)]
    [InlineData((ushort)0x8363, (byte)0x10)]
    [InlineData((ushort)0x83C1, (byte)0x1B)]
    [InlineData((ushort)0x83DB, (byte)0x1C)]
    [InlineData((ushort)0x853D, (byte)0x23)]
    [InlineData((ushort)0x899A, (byte)0x37)]
    [InlineData((ushort)0x899A, (byte)0x38)]
    [InlineData((ushort)0x89C3, (byte)0x39)]
    [InlineData((ushort)0x89C3, (byte)0x3A)]
    [InlineData((ushort)0x88A7, (byte)0x32)]
    [InlineData((ushort)0x88A7, (byte)0x46)]
    [InlineData((ushort)0x88C5, (byte)0x35)]
    [InlineData((ushort)0x88C5, (byte)0x36)]
    [InlineData((ushort)0x890F, (byte)0x33)]
    [InlineData((ushort)0x890F, (byte)0x34)]
    [InlineData((ushort)0x8930, (byte)0x4A)]
    [InlineData((ushort)0x8930, (byte)0x51)]
    [InlineData((ushort)0x8943, (byte)0x48)]
    [InlineData((ushort)0x8943, (byte)0x4C)]
    [InlineData((ushort)0x8959, (byte)0x4E)]
    [InlineData((ushort)0x8959, (byte)0x50)]
    [InlineData((ushort)0xA5A7, (byte)9)]
    [InlineData((ushort)0xA5A7, (byte)0x0A)]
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
            ram[0x94 + x] = 0; ram[0x87 + x] = (byte)(i % 8); ram[0x46C + x] = (byte)(i % 8);
            if (movement is 9 or 0x0A) ram[0x46C + x] = (byte)(i % 3);
            if (movement == 0x16) ram[0x46C + x] = (byte)(i % 2); // two subtypes (06:838D sets Y high & 1)
            if (movement is 0x0B or 0x0C or 0x0D or 0x26) ram[0x46C + x] = (byte)(i % 3);
            if (movement == 0x07) ram[0x46C + x] = (byte)(i % 3); // script 06:A848 lists subtypes 0..2 (9927 clears, A1F7 variant 2 adds at most 2)
            if (movement is 0x28 or 0x29 or 0x3E or 0x3F) ram[0x46C + x] = (byte)(i / 2 % 2); // two subtypes (06:A287: 0, 1 or keep)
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
