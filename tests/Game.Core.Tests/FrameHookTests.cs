using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E4.3.m: the frame sink of <see cref="ClassicMatchStep"/> / <see cref="ClassicNmi"/> reports every NMI and every
/// direct 07:EFAD call without changing the simulation.
/// </summary>
public class FrameHookTests(ITestOutputHelper output)
{
    private sealed class Recorder : IClassicFrameSink
    {
        public int Nmis, Uploads, WaitNmis;
        public bool SawPendingQueue;
        public void Nmi(Span<byte> ram) { Nmis++; Check(ram); }
        public void VramUpload(Span<byte> ram) { Uploads++; Check(ram); }
        public void WaitNmi(Span<byte> ram) => WaitNmis++;
        private void Check(Span<byte> ram) { if (ram[0x693] < 0x80 || ram[0x6B6] < 0x80 || ram[0x6D9] < 0x80) SawPendingQueue = true; }
    }

    /// <summary>
    /// A whole headless match (first start capture, seed 12345, pads 1 and 2, up to the results screen's idle
    /// sub-screen) run twice in lockstep: through <see cref="ClassicMatch.Step"/> and through
    /// <see cref="ClassicMatchStep.Run(Span{byte}, ClassicPrgRom, IClassicStepHost, ClassicApu?, IClassicFrameSink?)"/>
    /// with a recording sink. The RAM must be identical after every step; during play every step reports
    /// exactly max($05E6, 1) NMIs and no direct uploads.
    /// </summary>
    [SkippableFact]
    public void SinkObservesWithoutChangingTheMatch()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] paths = HeadlessMatchRunTests.StartCaptures().OrderBy(p => p, StringComparer.Ordinal).Take(1).ToArray();
        Skip.If(paths.Length == 0, "No private A5 captures with start snapshots.");
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        byte[] start = HeadlessMatchRunTests.FirstLogicStepState(paths[0]);
        var match = new ClassicMatch(rom, start);
        byte[] ram = (byte[])start.Clone();
        var host = new ClassicHeadlessHost();
        var input = new HeadlessMatchRunTests.SeededPads(12345, new[] { 0, 1 });
        var recorder = new Recorder();
        int playSteps = 0, waitSteps = 0, totalNmis = 0;
        while (match.Steps < 24000 && !(match.Ram[0x58] == 3 && match.Ram[0x59] == 0x0A))
        {
            byte[] pads = input.AtStep((int)match.Steps).ToArray();
            bool play = ram[0x58] == 0 && ram[0x59] == 2;
            match.Step(pads);
            pads.CopyTo(host.Pads, 0);
            int nmisBefore = recorder.Nmis, uploadsBefore = recorder.Uploads;
            ClassicMatchStep.Run(ram, rom, host, null, recorder);
            int nmis = recorder.Nmis - nmisBefore, uploads = recorder.Uploads - uploadsBefore;
            totalNmis += nmis;
            Assert.True(match.Ram.SequenceEqual(ram), $"step {match.Steps}: RAM differs with the sink");
            int frames = ram[0x5E6] == 0 ? 1 : ram[0x5E6];
            if (play && ram[0x58] == 0 && ram[0x59] == 2)
            {
                Assert.True(nmis == frames && uploads == 0, $"step {match.Steps} (play): {nmis} NMIs, {uploads} uploads, expected {frames} and 0");
                playSteps++;
            }
            if (nmis > frames) waitSteps++;
        }
        output.WriteLine($"{match.Steps} steps, {totalNmis} NMIs reported, {recorder.Uploads} direct uploads; {playSteps} play steps checked, {waitSteps} steps with NMI waits inside.");
        Assert.Equal(3, match.Ram[0x58]);
        Assert.True(playSteps > 1000, "too few play steps");
        Assert.True(waitSteps > 0, "no step with an NMI wait inside (the results screen has fades)");
    }

    /// <summary>The sink sees the RAM before the flush's RAM effects, for direct uploads and for NMI waits.</summary>
    [Fact]
    public void SinkSeesTheQueuesBeforeTheFlush()
    {
        var recorder = new Recorder();
        var rom = new ClassicPrgRom(new byte[ClassicPrgRom.Size]);
        byte[] ram = new byte[ClassicRam.Size];
        ram[0x58] = 1;                                   // a screen without special EFAD paths
        using (ClassicNmi.Enter(rom, null, false, recorder))
        {
            ram[0x693] = 0x23; ram[0x695] = 4;
            ClassicVramFlush.Run(ram);
            Assert.Equal(1, recorder.Uploads);
            Assert.True(recorder.SawPendingQueue);
            Assert.Equal(0xFF, ram[0x693]);

            recorder.SawPendingQueue = false;
            ram[0x6D9] = 0x3F; ram[0x6DB] = 0x20;
            ClassicNmi.FlushWait(ram);
            Assert.Equal(1, recorder.Nmis);
            Assert.True(recorder.SawPendingQueue);
            Assert.Equal(0xFF, ram[0x6D9]);
        }

        ram[0x693] = 0x23;
        ClassicVramFlush.Run(ram);                      // outside a scope: no sink
        Assert.Equal(1, recorder.Uploads);
    }

    /// <summary>
    /// The number of NMIs the sink reports for one call of the results screen (far $2F) equals the number of
    /// NMIs the original takes in its wait loops (oracle with NmiOnWaitLoop), on the cases the ROM test of the
    /// results screen compares (same generator as <c>ClassicResultsScreenTests</c>).
    /// </summary>
    [SkippableFact]
    public void ResultsScreenNmiCountMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiOnWaitLoop = true, InstructionLimit = 400000 };
        var random = new Random(0xBB5D);
        int compared = 0, withNmis = 0;
        var mismatches = new List<string>();
        for (int i = 0; i < 6000; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            int sub = random.Next(11);
            ram[0x58] = 3; ram[0x59] = (byte)sub;
            ram[0x61F] = (byte)random.Next(8);
            ram[0x58C] = (byte)(random.Next(4) == 0 ? 0xFF : random.Next(7));
            ram[0x589] = (byte)(random.Next(3) == 0 ? 1 : random.Next(256));
            ram[0x58A] = (byte)(random.Next(3) == 0 ? 1 : random.Next(4));
            ram[0x96] = (byte)random.Next(10); ram[0x95] = (byte)random.Next(0x20);
            ram[0xA0] = (byte)random.Next(10); ram[0x93] = (byte)(random.Next(3) == 0 ? 1 : random.Next(256));
            ram[0x459] = (byte)(random.Next(0x0F) | (random.Next(2) << 7));   // score-screen movements 02:B09D
            ram[0x94] = 0; ram[0x87] = (byte)random.Next(4); ram[0x46C] = 0;
            ram[0x479] = (byte)(random.Next(2) == 0 ? 0xFF : random.Next(0x0F));   // pending movement of object 0
            foreach (int x in new[] { 1, 0x0C }) ram[0x459 + x] = (byte)(random.Next(0x2B) | (random.Next(2) << 7));   // victory movements 02:B6EF
            ram[0xF4] = (byte)random.Next(0x10);
            ram[0x693] = ram[0x6B6] = ram[0x6D9] = 0xFF;
            ram[0x4C] &= 0xFB;
            ram[0x7E1] = 0x8D; ram[0x7E3] = 0x40; ram[0x7E4] = 0x60;
            ram[0x606] = (byte)random.Next(0x40); ram[0x60A] = (byte)(random.Next(2) == 0 ? 0xFF : 0);
            ram[0x609] = (byte)random.Next(0x40); ram[0x60B] = (byte)random.Next(0x20);
            if (random.Next(3) == 0) ram[0x605] = (byte)(0x80 | (ram[0x605] & 0x0C));
            if (random.Next(3) != 0) ram[0x08] &= 0xCF;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result;
            try { result = runner.Call(0xC344, expected, new CpuRegisters(0x2F, 0, 0), 0, 12, 13); }
            catch (Exception e) when (e is UnsupportedOpcodeException || e is InvalidOperationException) { continue; }
            if (result.UnknownRead) continue;
            var recorder = new Recorder();
            try
            {
                using (ClassicNmi.Enter(prg, null, false, recorder))
                {
                    ClassicCpuSpace.FarCallEffects(actual, prg, 0x2F);
                    ClassicResultsScreen.Step(actual, prg);
                }
            }
            catch (NotSupportedException) { continue; }
            compared++;
            if (runner.LastNmiCount > 0) withNmis++;
            if (recorder.Nmis + recorder.WaitNmis != runner.LastNmiCount && mismatches.Count < 10)
                mismatches.Add($"case {i} $59={sub}: ROM {runner.LastNmiCount} NMIs, sink {recorder.Nmis} + {recorder.WaitNmis} wait");
        }
        output.WriteLine($"far $2F: {compared} calls compared, {withNmis} with NMIs; mismatches: {mismatches.Count}");
        foreach (string m in mismatches) output.WriteLine("  " + m);
        Assert.Empty(mismatches);
        Assert.True(withNmis > 50, "too few calls with NMI waits");
    }
}
