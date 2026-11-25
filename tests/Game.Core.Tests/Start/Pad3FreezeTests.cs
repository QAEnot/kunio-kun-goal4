using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E4.10: the pad 3 Select freeze (07:CEA0) spans steps in Core and equals the ROM. The ROM runs the whole freeze in
/// one call (the pads change per poll, pad 3 on bit 1 of $4016); Core runs one step per frozen frame with
/// <see cref="ClassicStepState"/>. After the resuming step RAM and the number of NMIs must be equal.
/// </summary>
public sealed class Pad3FreezeTests(ITestOutputHelper output)
{
    [SkippableTheory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(9)]
    public void FreezeAndResumeMatchRom(int frozenFrames)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        StartRoutes route = StartRoutes.For("default");
        int inMatch = 0;
        var start = MainLoopOracle.Run(prg, new byte[0x800], (ram, _) => { if (!route.Done) return route.Next(ram); inMatch++; return (0, 0); },
            _ => inMatch >= 120, 20000, "pad3 start");
        byte[] rom = (byte[])start.Ram.Clone();
        rom[0x0C] = rom[0x0A] = rom[0x06] = 0x20;                              // the last poll saw a new pad 3 Select press
        byte[] core = (byte[])rom.Clone();

        // Pad 3 per poll: released for the first frozen frames, pressed again on the last one (a new press resumes);
        // the step's own poll (07:C48F) still sees it held.
        var polls = new List<byte>();
        for (int i = 0; i < frozenFrames - 1; i++) polls.Add(0);
        polls.Add(0x20);
        polls.Add(0x20);

        var runner = new SubroutineRunner(LocalAssets.Rom!)
        {
            Ppu = true, NmiAt = new HashSet<ushort>(MainLoopOracle.Waits) { 0xCEA9 }, NmiAtCode = SubroutineRunner.BankedWaits(LocalAssets.Rom!),
            StopAt = 0xC4D8, InstructionLimit = 5_000_000, InitialPpuControl = rom[0x4C],
        };
        int reads = 0;
        runner.InputPort = port =>
        {
            int poll = reads / 32, bit = 7 - (reads / 2 % 8);
            reads++;
            byte p3 = poll < polls.Count ? polls[poll] : (byte)0;
            return (byte)(port == 0x4016 ? ((p3 >> bit) & 1) << 1 : 0);
        };
        runner.Call(0xC478, rom, new CpuRegisters(0, 0, 0), 0, 12, 13);
        Assert.True(runner.LastStopped, "the ROM did not reach C4D8");
        Assert.Equal(polls.Count * 32, reads);

        var state = new ClassicStepState();
        var sink = new CountingSink();
        var host = new MainLoopOracle.OracleHost(0, 0);
        int steps = 0;
        do
        {
            host.Pad3 = polls[steps];
            ClassicMatchStep.Run(core, prg, host, null, sink, state);
            steps++;
            Assert.True(steps <= frozenFrames, "Core did not resume");
        } while (state.Pad3Freeze);
        Assert.Equal(frozenFrames, steps);

        for (int a = 0; a < 0x800; a++)
            if (!MainLoopOracle.IsInterruptDomain(a)) Assert.True(rom[a] == core[a], $"RAM ${a:X4} ROM={rom[a]:X2} Core={core[a]:X2}");
        Assert.Equal(runner.LastNmiCount, sink.Nmis);
        output.WriteLine($"{frozenFrames} frozen frames: {steps} Core steps, {sink.Nmis} NMIs (ROM {runner.LastNmiCount}), RAM equal");
    }

    [SkippableFact]
    public void MatchSnapshotCarriesTheFreeze()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        StartRoutes route = StartRoutes.For("default");
        int inMatch = 0;
        var start = MainLoopOracle.Run(prg, new byte[0x800], (ram, _) => { if (!route.Done) return route.Next(ram); inMatch++; return (0, 0); },
            _ => inMatch >= 60, 20000, "pad3 snapshot");
        var match = new ClassicMatch(prg, start.Ram);
        ulong plain = match.Hash();
        Assert.Equal(ClassicMatch.Hash(start.Ram), plain);                       // outside the freeze the hash is the RAM hash
        match.Step(new byte[] { 0, 0, 0x20, 0 });                               // new press: the next step freezes
        Assert.False(match.Frozen);
        match.Step(new byte[] { 0, 0, 0x20, 0 });
        Assert.True(match.Frozen);
        byte[] saved = match.SaveState();
        Assert.Equal(ClassicMatch.SnapshotSize, saved.Length);
        var copy = new ClassicMatch(prg, saved);
        Assert.True(copy.Frozen);
        Assert.Equal(match.Hash(), copy.Hash());
        match.Step(new byte[] { 0, 0, 0, 0 });
        copy.Step(new byte[] { 0, 0, 0, 0 });
        match.Step(new byte[] { 0, 0, 0x20, 0 });
        copy.Step(new byte[] { 0, 0, 0x20, 0 });
        Assert.False(match.Frozen);
        Assert.Equal(match.Hash(), copy.Hash());
    }

    private sealed class CountingSink : IClassicFrameSink
    {
        public int Nmis { get; private set; }
        public void Nmi(Span<byte> ram) => Nmis++;
        public void WaitNmi(Span<byte> ram) => Nmis++;
        public void VramUpload(Span<byte> ram) { }
    }
}
