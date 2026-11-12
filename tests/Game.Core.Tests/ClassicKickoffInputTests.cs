using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicKickoffInputTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void BallRequestMatchesRomForEveryRequestAndBallStateByte()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var random = new Random(0xAB2A);
        for (int i = 0; i < 65536; i++)
        {
            byte[] ram = new byte[0x800]; random.NextBytes(ram);
            ram[0x485] = (byte)i; ram[0x492] = (byte)(i >> 8);
            byte x = (byte)(i % 13);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            var result = runner.Call(0xAB2A, expected, new CpuRegisters(0, x, 0), 0, 12, 13);
            Assert.False(result.UnknownRead);
            ClassicActionTransition.ApplyBallRequest(actual, x, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"ball request/state case {i}");
        }
        output.WriteLine("06:AB2A: all 65536 request/state byte pairs match ROM.");
    }

    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void FullInputDispatcherMatchesRomInNormalAndKickoffModes(bool kickoff)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var random = new Random(kickoff ? 0xB850 : 0xB4B2);
        for (int i = 0; i < 12000; i++)
        {
            byte[] ram = new byte[0x800]; random.NextBytes(ram);
            ram[0x5C] = (byte)((ram[0x5C] & 0xFE) | (kickoff ? 1 : 0));
            ram[0x4D6] = (byte)(i % 12);
            for (int p = 0; p < 4; p++) ram[0x568 + p] = (byte)((i + p) % 13 == 12 ? 0xFF : (i + p) % 12);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            var result = runner.Call(0xB4B2, expected, new CpuRegisters((byte)i, (byte)(i >> 8), 0), 0, 8, 9);
            Assert.False(result.UnknownRead);
            ClassicInputDispatcher.Route(actual, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"input dispatcher kickoff={kickoff}, case {i}");
        }
        output.WriteLine($"04:B4B2 kickoff={kickoff}: 12000 full calls match ROM.");
    }

    [SkippableFact]
    public void CompleteKickoffRouterMatchesRomAcrossInputsAssignmentsAndAiGates()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var random = new Random(0xB850);
        const int cases = 100000;
        for (int i = 0; i < cases; i++)
        {
            byte[] initial = new byte[0x800];
            random.NextBytes(initial);
            byte owner = (byte)(i % 5 == 0 ? i >> 8 : i % 12);
            initial[0x4D6] = owner;
            initial[0x300] = (byte)(i % 3 == 0 ? i & 0xE0 : i);
            if (i % 4 != 0)
            {
                initial[0x650] &= 0x7F;
                for (int p = 0; p < 4; p++) initial[0x568 + p] = unchecked((byte)(owner + 1));
                int pad = i % 4;
                initial[0x568 + pad] = owner;
                initial[0x08 + pad] = (byte)(i >> 2);
                initial[0x04 + pad] = (byte)(i >> 8);
            }
            byte[] expected = (byte[])initial.Clone(), actual = (byte[])initial.Clone();
            var result = runner.Call(0xB850, expected,
                new CpuRegisters((byte)i, (byte)(i >> 8), (byte)(i >> 16)), 0, 8, 9);
            Assert.False(result.UnknownRead);
            ClassicKickoffInput.Route(actual, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"kickoff case {i}");
        }
        output.WriteLine($"04:B850: {cases} complete original-ROM calls match all non-stack RAM and surface bytes.");
    }

    [Fact]
    public void HumanActionUsesPadIndexWhileDirectionUsesOwnerIndex()
    {
        byte[] bytes = new byte[ClassicPrgRom.Size];
        bytes[ClassicRomAddress.Source(4, 0xB8AB).PrgOffset] = 0x5A; // synthetic adjacent byte
        var prg = new ClassicPrgRom(bytes);
        byte[] ram = new byte[0x800];
        ram[0x4D6] = 10; ram[0x569] = 10; // P2 controls keeper 10
        ram[0x09] = 0xC0;
        ClassicKickoffInput.Route(ram, prg);
        Assert.Equal(0x0A, ram[0x47A]); // A has priority over B, writes object 1
        Assert.Equal(0, ram[0x483]); // not keeper 10
        ram[0x09] = 0; ram[0x05] = 0x0C; // simultaneous up/down: index 3
        ClassicKickoffInput.Route(ram, prg);
        Assert.Equal(0x5A, ram[0x4BA]); // angle uses owner 10
    }

    [Fact]
    public void P1StartSelectAndAiCadencePreserveOriginalAsymmetry()
    {
        var prg = new ClassicPrgRom(new byte[ClassicPrgRom.Size]);
        byte[] ram = new byte[0x800];
        ram[0x4D6] = 2; ram[0x56B] = 2; // P4 owns the ball
        ram[0x08] = 0x10;
        ClassicKickoffInput.Route(ram, prg);
        Assert.Equal(0x0A, ram[0x47C]);
        ram[0x650] = ram[0x651] = 0x80; // bypass all pad assignments
        ram[0x300] = 31;
        ClassicKickoffInput.Route(ram, prg);
        Assert.Equal(0, ram[0x47B]);
        ram[0x300] = 32;
        ClassicKickoffInput.Route(ram, prg);
        Assert.Equal(0x0A, ram[0x47B]);
        Assert.Equal(0x12, ram[0x680]);
    }
}
