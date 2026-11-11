using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class RomMechanicsTests
{
    private readonly ITestOutputHelper _output;
    public RomMechanicsTests(ITestOutputHelper output) => _output = output;

    private static NesRomImage RequireRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return LocalAssets.Rom!;
    }

    [SkippableFact]
    public void RandomTransitionMatchesRomForEveryState()
    {
        var runner = new SubroutineRunner(RequireRom());
        byte[] ram = new byte[0x800];
        for (int state = 0; state <= ushort.MaxValue; state++)
        {
            ram[0x45] = (byte)state;
            ram[0x46] = (byte)(state >> 8);
            var registers = new CpuRegisters(0xA7, (byte)state, (byte)(state >> 8), (byte)state);
            SubroutineResult result = runner.Call(0xEE35, ram, registers, 0, 12, 13);
            ushort expected = NesRandom.Advance((ushort)state);
            Assert.False(result.UnknownRead);
            Assert.Equal((byte)expected, ram[0x45]);
            Assert.Equal((byte)(expected >> 8), ram[0x46]);
            Assert.Equal((byte)expected, result.Registers.A);
            Assert.Equal(registers.X, result.Registers.X);
            Assert.Equal(registers.Y, result.Registers.Y);
            Assert.Equal(registers.S, result.Registers.S);
        }
        _output.WriteLine("All 65536 RNG states matched ROM with no unknown reads.");
    }

    [SkippableFact]
    public void ButtonEdgesMatchRomForEveryBytePair()
    {
        var runner = new SubroutineRunner(RequireRom());
        byte[] ram = new byte[0x800];
        // Enter after hardware sampling at LDX #3; execute the original four-pad loop.
        for (int pair = 0; pair <= ushort.MaxValue; pair++)
        {
            byte previous = (byte)pair;
            byte current = (byte)(pair >> 8);
            for (int pad = 0; pad < 4; pad++)
            {
                ram[4 + pad] = previous;
                ram[8 + pad] = current;
            }
            SubroutineResult result = runner.Call(0xEDF5, ram, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead);
            for (int pad = 0; pad < 4; pad++)
            {
                Assert.Equal(current, ram[4 + pad]);
                Assert.Equal(InputEdges.Pressed(previous, current), ram[8 + pad]);
            }
        }
        _output.WriteLine("All 65536 hold-byte pairs matched the ROM four-pad edge loop.");
    }

    [SkippableFact]
    public void IntegratorMatchesRomOnBoundaryAndSeededInputs()
    {
        var runner = new SubroutineRunner(RequireRom());
        var random = new Random(0x9B95);
        byte[] initial = new byte[0x800];
        int cases = 0;
        // Force every screen gate, object role, timer branch and wind eligibility.
        foreach (byte screen in new byte[] { 0, 1, 2, 3, 255 })
        for (byte slot = 0; slot < 14; slot++)
        foreach (byte timer in new byte[] { 0, 1, 2, 255 })
        foreach (byte state in new byte[] { 0, 0x20, 0x80, 0xA0 })
        foreach (byte wet in new byte[] { 0, 0x80 })
        foreach (byte subtype in new byte[] { 0, 1 })
        foreach (byte wind in new byte[] { 0, 1 })
        {
            random.NextBytes(initial);
            initial[0x58] = screen;
            initial[0x4BD + slot] = timer;
            initial[0x486 + slot] = state;
            initial[0x50D] = wet;
            initial[0x510] = subtype;
            initial[0x5FC] = wind;
            Compare(initial, slot, runner, cases++);
        }

        // Explicit fraction/integer carries, sign changes and 24-bit wraparound.
        foreach (int position in new[] { 0, 0xFF, 0x100, 0xFFFF, 0x10000, 0xFFFFFF })
        foreach (short velocity in new short[] { short.MinValue, -257, -256, -1, 0, 1, 255, 256, short.MaxValue })
        {
            Array.Clear(initial);
            SetPosition(initial, 0x301, 0x314, 0x327, position);
            SetPosition(initial, 0x33A, 0x34D, 0x360, position);
            SetPosition(initial, 0x373, 0x386, 0x399, position);
            foreach ((int low, int high) in new[] { (0x3E8, 0x3F6), (0x404, 0x412), (0x420, 0x42E) })
            {
                initial[low] = (byte)velocity;
                initial[high] = (byte)(velocity >> 8);
            }
            Compare(initial, 0, runner, cases++);
            int expected = FixedPointMath.AddVelocity(position, velocity);
            byte[] actual = (byte[])initial.Clone();
            ClassicMotionIntegrator.Integrate(actual, 0);
            Assert.Equal(expected, Position(actual, 0x301, 0x314, 0x327));
            Assert.Equal(expected, Position(actual, 0x33A, 0x34D, 0x360));
            Assert.Equal(expected, Position(actual, 0x373, 0x386, 0x399));
        }

        for (int i = 0; i < 10000; i++)
        {
            random.NextBytes(initial);
            Compare(initial, (byte)(i % 14), runner, cases++);
        }
        _output.WriteLine($"{cases} integrator calls matched all non-stack RAM bytes, no unknown reads.");
    }

    private static void Compare(byte[] initial, byte slot, SubroutineRunner runner, int caseNumber)
    {
        byte[] expected = (byte[])initial.Clone();
        byte[] actual = (byte[])initial.Clone();
        SubroutineResult result = runner.Call(0x9B95, expected, new CpuRegisters(0, slot, 0), 0, 12, 13);
        Assert.False(result.UnknownRead);
        Assert.Equal(slot, result.Registers.X);
        Assert.Equal(0xFD, result.Registers.S);
        ClassicMotionIntegrator.Integrate(actual, slot);
        // JSR/RTS sentinel uses stack; Core intentionally has no emulated CPU stack.
        for (int address = 0; address < 0x800; address++)
        {
            if (address is >= 0x100 and < 0x200) continue;
            if (expected[address] != actual[address])
                Assert.Fail(
                    $"case {caseNumber}, slot {slot}, RAM ${address:X4}: ROM={expected[address]:X2}, Core={actual[address]:X2}");
        }
    }

    private static int Position(byte[] ram, int fraction, int low, int high) =>
        ram[fraction] | (ram[low] << 8) | (ram[high] << 16);

    private static void SetPosition(byte[] ram, int fraction, int low, int high, int value)
    {
        ram[fraction] = (byte)value;
        ram[low] = (byte)(value >> 8);
        ram[high] = (byte)(value >> 16);
    }
}
