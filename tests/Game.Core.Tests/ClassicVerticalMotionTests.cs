using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>Synthetic tests: no ROM required.</summary>
public class ClassicVerticalMotionTests
{
    /// <summary>PRG where every byte equals the low byte of its PRG offset.</summary>
    private static ClassicPrgRom SyntheticRom()
    {
        byte[] prg = new byte[ClassicPrgRom.Size];
        for (int i = 0; i < prg.Length; i++) prg[i] = (byte)i;
        return new ClassicPrgRom(prg);
    }

    [Fact]
    public void StopClearsGravityZAndYButKeepsXVelocity()
    {
        byte[] ram = new byte[0x800];
        Array.Fill(ram, (byte)0x5A);
        ClassicVerticalMotion.Stop(ram, 3);
        foreach (int baseAddr in new[] { 0x404, 0x412, 0x420, 0x42E, 0x43C, 0x44A })
            Assert.Equal(0, ram[baseAddr + 3]);
        Assert.Equal(0x5A, ram[0x3E8 + 3]); // X velocity low
        Assert.Equal(0x5A, ram[0x3F6 + 3]); // X velocity high
        Assert.Equal(0x5A, ram[0x404 + 2]); // neighbouring object untouched
        Assert.Equal(0x5A, ram[0x404 + 4]);
    }

    [Theory]
    [InlineData(0, 0x9B7B)]
    [InlineData(11, 0x9B91)]
    [InlineData(128, 0x9B7B)] // ASL drops bit 7: aliases profile 0
    [InlineData(255, 0x9C79)] // reads past the table, like the original
    public void LaunchReadsProfileWordAndSharedGravity(int profile, int expectedCpu)
    {
        ClassicPrgRom rom = SyntheticRom();
        byte[] ram = new byte[0x800];
        ClassicVerticalMotion.Launch(ram, 12, (byte)profile, rom);

        int low = ClassicRomAddress.Source(6, (ushort)expectedCpu).PrgOffset;
        int gravity = ClassicRomAddress.Source(6, 0x9B93).PrgOffset;
        Assert.Equal((byte)low, ram[0x420 + 12]);
        Assert.Equal((byte)(low + 1), ram[0x42E + 12]);
        Assert.Equal((byte)gravity, ram[0x43C + 12]);
        Assert.Equal((byte)(gravity + 1), ram[0x44A + 12]);
    }

    [Fact]
    public void SharedProfileEntryUsesRam0493()
    {
        ClassicPrgRom rom = SyntheticRom();
        byte[] viaShared = new byte[0x800];
        byte[] direct = new byte[0x800];
        viaShared[0x493] = direct[0x493] = 7;
        ClassicVerticalMotion.LaunchWithSharedProfile(viaShared, 5, rom);
        ClassicVerticalMotion.Launch(direct, 5, 7, rom);
        Assert.Equal(direct, viaShared);
    }

    [Fact]
    public void RejectsWrongRamSizeAndObjectIndex()
    {
        ClassicPrgRom rom = SyntheticRom();
        Assert.Throws<ArgumentException>(() => ClassicVerticalMotion.Stop(new byte[0x7FF], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ClassicVerticalMotion.Stop(new byte[0x800], 0x13));
        Assert.Throws<ArgumentOutOfRangeException>(() => ClassicVerticalMotion.Launch(new byte[0x800], -1, 0, rom));
    }
}

/// <summary>Differential tests against the original routines; skipped without the local ROM.</summary>
public class ClassicVerticalMotionRomTests
{
    private readonly ITestOutputHelper _output;
    public ClassicVerticalMotionRomTests(ITestOutputHelper output) => _output = output;

    private static (SubroutineRunner Runner, ClassicPrgRom Prg) Setup()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return (new SubroutineRunner(LocalAssets.Rom!), new ClassicPrgRom(LocalAssets.Rom!.Prg));
    }

    [SkippableFact]
    public void StopMatchesRomForEveryObjectOnSeededRam()
    {
        var (runner, _) = Setup();
        var random = new Random(0x9B34);
        byte[] initial = new byte[0x800];
        int cases = 0;
        for (int round = 0; round < 64; round++)
        for (byte x = 0; x <= ClassicVerticalMotion.MaxObjectIndex; x++)
        {
            random.NextBytes(initial);
            byte[] expected = (byte[])initial.Clone();
            byte[] actual = (byte[])initial.Clone();
            SubroutineResult result = runner.Call(0x9B34, expected, new CpuRegisters(0xA5, x, 0x3C), 0, 12, 13);
            ClassicVerticalMotion.Stop(actual, x);

            Assert.False(result.UnknownRead);
            Assert.Equal(0, result.Registers.A);
            Assert.Equal(x, result.Registers.X);
            Assert.Equal(0x3C, result.Registers.Y);
            AssertRamEqual(expected, actual, $"9B34 x={x} round={round}");
            cases++;
        }

        _output.WriteLine($"sub_9B34: {cases} calls matched all non-stack RAM bytes.");
    }

    [SkippableFact]
    public void LaunchMatchesRomForEveryObjectAndEveryProfileByte()
    {
        var (runner, prg) = Setup();
        var random = new Random(0x9B60);
        byte[] initial = new byte[0x800];
        int cases = 0;
        for (byte x = 0; x <= ClassicVerticalMotion.MaxObjectIndex; x++)
        for (int profile = 0; profile < 256; profile++)
        {
            random.NextBytes(initial);
            byte[] expected = (byte[])initial.Clone();
            byte[] actual = (byte[])initial.Clone();
            SubroutineResult result = runner.Call(0x9B60, expected, new CpuRegisters((byte)profile, x, 0x77), 0, 12, 13);
            ClassicVerticalMotion.Launch(actual, x, (byte)profile, prg);

            Assert.False(result.UnknownRead);
            Assert.Equal(x, result.Registers.X);
            Assert.Equal((byte)(profile << 1), result.Registers.Y);
            Assert.Equal(prg.ReadByte(ClassicRomAddress.Source(6, 0x9B94)), result.Registers.A);
            Assert.Equal(profile >= 0x80, (result.Registers.P & Cpu6502.FlagC) != 0);
            AssertRamEqual(expected, actual, $"9B60 x={x} profile={profile}");
            cases++;
        }

        _output.WriteLine($"sub_9B60: {cases} calls (19 objects x 256 profile bytes) matched.");
    }

    [SkippableFact]
    public void SharedProfileEntryMatchesRomForEveryRam0493Value()
    {
        var (runner, prg) = Setup();
        var random = new Random(0x9B5D);
        byte[] initial = new byte[0x800];
        int cases = 0;
        for (byte x = 0; x <= ClassicVerticalMotion.MaxObjectIndex; x++)
        for (int shared = 0; shared < 256; shared++)
        {
            random.NextBytes(initial);
            initial[0x493] = (byte)shared;
            byte[] expected = (byte[])initial.Clone();
            byte[] actual = (byte[])initial.Clone();
            SubroutineResult result = runner.Call(0x9B5D, expected, new CpuRegisters(0, x, 0), 0, 12, 13);
            ClassicVerticalMotion.LaunchWithSharedProfile(actual, x, prg);

            Assert.False(result.UnknownRead);
            AssertRamEqual(expected, actual, $"9B5D x={x} $0493={shared}");
            cases++;
        }

        _output.WriteLine($"loc_9B5D: {cases} calls matched.");
    }

    private static void AssertRamEqual(byte[] expected, byte[] actual, string context)
    {
        // The oracle's JSR/RTS sentinel uses the stack page; Core has no CPU stack.
        for (int address = 0; address < 0x800; address++)
        {
            if (address is >= 0x100 and < 0x200) continue;
            if (expected[address] != actual[address])
                Assert.Fail($"{context}, RAM ${address:X4}: ROM={expected[address]:X2}, Core={actual[address]:X2}");
        }
    }
}
