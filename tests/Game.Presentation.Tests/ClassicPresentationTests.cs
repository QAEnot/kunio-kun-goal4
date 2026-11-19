using Kunio.Game.Core;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E4.3.n: a match run through <see cref="ClassicPresentation"/> renders frames and keeps Core's simulation.</summary>
public sealed class ClassicPresentationTests(ITestOutputHelper output)
{
    /// <summary>
    /// The first three start captures, seed 12345 on pads 1 and 2 (as HeadlessMatchRunTests), 3000 steps each: after
    /// every step the RAM equals the plain headless run in every byte outside
    /// <see cref="ClassicPresentation.PresentationOwned"/>, and three frames come out per step.
    /// </summary>
    [SkippableFact]
    public void KeepsTheSimulationAndRendersEveryNmi()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string[] captures = StartCaptures().OrderBy(p => p, StringComparer.Ordinal).Take(1).ToArray();
        Skip.If(captures.Length == 0, "No private A5 captures with start snapshots.");
        // The first start captures share one start state, so the runs differ by seed instead.
        var runs = new[] { 12345u, 1u, 42u }.Select(seed => (Path: captures[0], Seed: seed)).ToArray();
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var differing = new SortedSet<int>();
        var gap = new SortedSet<string>(StringComparer.Ordinal);
        var foreign = new SortedDictionary<int, string>();     // simulation bytes that differed (first occurrence)
        foreach ((string path, uint seed) in runs)
        {
            byte[] start = FirstLogicStepState(path);
            var headless = new ClassicMatch(rom, start);
            byte[] ram = (byte[])start.Clone();
            var presentation = new ClassicPresentation(LocalAssets.Rom.Chr);
            presentation.InterruptsFromState(ram);
            var input = new SeededPads(seed, new[] { 0, 1 });
            var screens = new SortedSet<string>(StringComparer.Ordinal);
            long frames = 0, lit = 0;
            for (int step = 0; step < 3000; step++)
            {
                ReadOnlySpan<byte> pads = input.AtStep(step);
                headless.Step(pads);
                presentation.Step(ram, rom, pads, f => { frames++; if (f.Pixels.Any(p => p != f.Pixels[0])) lit++; });
                ReadOnlySpan<byte> expected = headless.Ram;
                for (int a = 0; a < 0x800; a++)
                {
                    if (a >= 0x1C0 && a < 0x200) continue;                    // stack page: not state
                    if (expected[a] == ram[a]) continue;
                    differing.Add(a);
                    if (ClassicPresentation.KnownCoreGap(a))
                    {
                        // The NMI's weather initialisation clears bit 7 of the selector; Core keeps it.
                        Assert.True(ram[a] == (expected[a] & 0x7F), $"step {step}: ${a:X4} headless {expected[a]:X2} presentation {ram[a]:X2}");
                        gap.Add($"${a:X4} {expected[a]:X2}->{ram[a]:X2}");
                        continue;
                    }
                    if (!ClassicPresentation.PresentationOwned(a) && !foreign.ContainsKey(a)) foreign[a] = ($"{Path.GetFileName(path)} step {step} ($58={ram[0x58]:X2} $59={ram[0x59]:X2}): ${a:X4} headless {expected[a]:X2} presentation {ram[a]:X2}");
                }
                screens.Add($"{ram[0x58]}/{ram[0x59]:X}");
            }
            output.WriteLine($"{Path.GetFileName(path)} seed {seed}: 3000 steps, {frames} frames ({lit} not blank), {presentation.SplitIrqs} split IRQs, " +
                $"{presentation.UnexpectedWaitNmis} unexpected wait NMIs, {presentation.ScreenLoads} screen loads; screens {string.Join(" ", screens)}");
            Assert.Equal(0, presentation.UnexpectedWaitNmis);
            Assert.True(frames >= 3 * 3000, "at least three frames per step");
            Assert.True(lit > frames / 2, "most frames show a picture");
            Assert.True(presentation.SplitIrqs > 0, "the HUD split ran");
            Assert.True(presentation.SpriteBankUpdates > 0, "sprite CHR banks were set by the field setup (07:CFB2 -> EE9A)");
            Assert.Equal(new[] { ram[0x5B8], ram[0x5B9], ram[0x5BA], ram[0x5BB] }, presentation.State.ChrBanks.Skip(2).ToArray());
            Assert.True(presentation.ScreenLoads > 0, "the goal cut-scene screens were drawn (07:E828 through the sink)");
        }
        Assert.True(foreign.Count == 0, "Simulation bytes differ:" + Environment.NewLine + string.Join(Environment.NewLine, foreign.Values));
        output.WriteLine("Known Core gap (NMI weather init): " + string.Join(", ", gap));
        output.WriteLine("Presentation-owned bytes that differed: " + string.Join(" ", differing.Select(a => $"${a:X4}")));
    }

    /// <summary>A leaf that is neither ported nor presentation still throws, as with the headless host.</summary>
    [Fact]
    public void UnportedLeavesThrow()
    {
        var presentation = new ClassicPresentation(new byte[0x20000]);
        Assert.Throws<NotSupportedException>(() => presentation.Execute(0xC25D, new byte[0x800], 0, 0));
    }

    internal static string[] StartCaptures() => LocalAssets.TraceFiles()
        .Where(p => Path.GetFileName(p).StartsWith("a5-", StringComparison.Ordinal) && File.Exists(CaptureStart.PathFor(p)))
        .ToArray();

    /// <summary>The first 07:C478 entry of a capture (copy of HeadlessMatchRunTests.FirstLogicStepState).</summary>
    internal static byte[] FirstLogicStepState(string path)
    {
        CaptureStart start = CaptureStart.Load(CaptureStart.PathFor(path));
        byte[] ram = (byte[])start.Ram.Clone();
        bool first = true;
        foreach (TraceExec row in TraceReader.Read(path))
        {
            if (first) { start.CheckMatches(row); first = false; }
            if (row.Pc == 0xC478 && row.PrgOffset == 0x1C478) return ram;
            foreach (BusWrite write in row.Writes)
                if (write.Address < 0x2000) ram[write.Address & 0x7FF] = write.Value;
        }
        throw new InvalidDataException($"{Path.GetFileName(path)} has no 07:C478 logic boundary.");
    }

    /// <summary>Copy of HeadlessMatchRunTests.SeededPads.</summary>
    internal sealed class SeededPads(uint seed, int[] ports)
    {
        private static readonly byte[] Directions = { 0x00, 0x08, 0x04, 0x02, 0x01, 0x0A, 0x09, 0x06, 0x05 };
        private static readonly byte[] Buttons = { 0x00, 0x80, 0x40, 0xC0 };
        private readonly byte[] _pads = new byte[4];
        public byte[] AtStep(int step)
        {
            if (step % 6 == 0)
                foreach (int port in ports)
                {
                    seed = unchecked(seed * 1103515245 + 12345);
                    int r = (int)(seed >> 16);
                    _pads[port] = (byte)(Directions[r % 9] | Buttons[(r / 9) % 4]);
                }
            return _pads;
        }
    }
}
