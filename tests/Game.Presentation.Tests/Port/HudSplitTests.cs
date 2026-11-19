using Kunio.Game.Presentation.Port;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

/// <summary>E4.3.o: the HUD split IRQ handler 07:FCD9 against the ROM (RAM, write order) and Mesen (dots).</summary>
public sealed class HudSplitTests(ITestOutputHelper output)
{
    /// <summary>
    /// Constraints: <c>$59</c> = 1, 3 (with the FCFB mask zero half the time) or another value; <c>$052D</c> bit 6
    /// alternating; the interrupted bank is source bank 6 (r6/r7 = 12/13, id 6 at 06:BFFF); Y = 0 on entry (the value
    /// the handler writes to $E000/$E001). Compared: all RAM and the ordered (address, value) writes; $2002 reads are
    /// not in the oracle's write log and are left out of the port's list for the comparison.
    /// </summary>
    [SkippableFact]
    public void RamAndWritesMatchRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, StopAt = 0xFCD8 };
        var random = new Random(0xFCD9);
        var paths = new HashSet<string>();
        int calls = 0;
        for (int i = 0; i < 2400; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            int kind = i % 4;
            ram[0x59] = kind switch { 0 => 1, 1 or 2 => 3, _ => (byte)new[] { 0, 2, 4, 5, 6, 7, 0x0A, 0x80 }[random.Next(8)] };
            if (kind == 2) { ram[0x5C] &= 0xFC; ram[0x559] = 0; ram[0x55B] = 0; }
            if (random.Next(2) == 0) ram[0x52D] ^= 0x40;
            bool upper = ram[0x59] == 1 || (ram[0x59] == 3 && ((ram[0x5C] & 3) | ram[0x559] | ram[0x55B]) != 0);
            paths.Add(upper ? (ram[0x59] == 1 ? "FD0F via $59=1" : "FD0F via $59=3") : (ram[0x59] == 3 ? "FD4C via $59=3" : "FD4C")
                + (upper ? "" : (ram[0x52D] & 0x40) != 0 ? " R0=6" : " R0=4"));
            byte[] rom = (byte[])ram.Clone(), port = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xFCD9, rom, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"#{i}: the ROM read something the oracle does not model");
            IReadOnlyList<RasterWrite> schedule = ClassicHudSplit.Run(port, 6);
            List<string> portWrites = schedule.Where(w => w.Address != 0x2002).Select(w => PortTestKit.Format(w.Address, w.Value)).ToList();
            PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), portWrites, $"FCD9 #{i} $59={ram[0x59]:X2}");
            PortTestKit.AssertRam(rom, port, $"FCD9 #{i} $59={ram[0x59]:X2}");
            Assert.Equal(2, schedule.Count(w => w.Address == 0x2002));
            calls++;
        }
        Assert.Equal(new[] { "FD0F via $59=1", "FD0F via $59=3", "FD4C R0=4", "FD4C R0=6", "FD4C via $59=3 R0=4", "FD4C via $59=3 R0=6" }, paths.Order());
        output.WriteLine($"07:FCD9: {calls} ROM calls match (RAM and write order); paths: {string.Join(", ", paths.Order())}.");
    }

    /// <summary>The median schedule equals the dumps' medians (the table in ClassicHudSplit's remarks) for FD4C.</summary>
    [Fact]
    public void MedianScheduleOfFd4c()
    {
        byte[] ram = new byte[0x800];
        ram[0x59] = 2; ram[0x4C] = 0x88; ram[0x4E] = 6;
        string[] expected =
        {
            "184:7 E000", "184:19 E001", "184:145 E000", "184:175 2002", "184:193 2005", "184:205 2005", "184:241 2000",
            "184:253 2002", "184:271 2006", "184:289 2006", "184:328 8000", "184:340 8001", "185:17 8000", "185:35 8001",
            "185:203 8000", "185:245 8001", "185:275 8000", "185:305 8001", "186:75 8000",
        };
        Assert.Equal(expected, ClassicHudSplit.Run(ram, 6).Select(w => $"{w.Line}:{w.Dot} {w.Address:X4}"));
    }

    /// <summary>
    /// For every dumped frame with the split: replace the handler's accesses (lines 184/185 and the bank restore on line
    /// 186) by the port's schedule, with RAM and latency taken from the frame (path from the second $2006 value, R0 from
    /// its value, $4C from the $2000 value, $4E from the restore, latency from the first $E000), and require the same
    /// colour indices as the original accesses (which MesenFrameTests proves equal to Mesen's screens); the median
    /// schedule (latency 0, what the game uses) may differ only by the console's IRQ jitter: at most 8 pixels, all on
    /// line 184 (measured: 3 of 18 frames, 3..5 px).
    /// </summary>
    [SkippableFact]
    public void ScheduleReproducesMesenFrames()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        string folder = Path.Combine(LocalAssets.TracesDirectory, "ppu");
        string[] files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*-f*.txt").OrderBy(p => p, StringComparer.Ordinal).ToArray() : Array.Empty<string>();
        var frames = new List<string>();
        var stolen = new List<string>();
        var medianDiffs = new List<string>();
        int exact = 0, total = 0;
        foreach (string file in files)
        {
            MesenFrameTests.Dump dump = MesenFrameTests.Dump.Load(file);
            List<MesenFrameTests.Access> a = dump.Accesses;
            int first = a.FindIndex(x => x.Line == 184 && !x.Read && x.Address == 0xE000);
            if (first < 0) continue;
            int last = a.FindIndex(first, x => x.Line == 186 && !x.Read && x.Address == 0x8000);
            List<MesenFrameTests.Access> handler = a.GetRange(first, last - first + 1);
            bool upper = handler.Where(x => x.Address == 0x2006).Last().Value == 0xE0;
            byte[] ram = new byte[0x800];
            ram[0x59] = upper ? (byte)3 : (byte)2;
            ram[0x5C] = upper ? (byte)1 : (byte)0;
            ram[0x4C] = handler.First(x => x.Address == 0x2000).Value;
            ram[0x4E] = handler[^1].Value;
            if (!upper && handler.Where(x => x.Address == 0x8001).First().Value == 6) ram[0x52D] = 0x40;
            int bank = handler.Where(x => x.Address == 0x8001).Last().Value >> 1;
            int latency = (handler[0].Line - 184) * 341 + handler[0].Dot - ClassicHudSplit.EntryDot;
            IReadOnlyList<RasterWrite> schedule = ClassicHudSplit.Run(ram, bank, latency);

            var replaced = new MesenFrameTests.Dump
            {
                Vram = dump.Vram, Palette = dump.Palette, Oam = dump.Oam, Control = dump.Control, Mask = dump.Mask,
                BankSelect = dump.BankSelect, V = dump.V, T = dump.T, FineX = dump.FineX, W = dump.W, Chr = dump.Chr,
                Mirroring = dump.Mirroring, Screen = dump.Screen,
            };
            replaced.Accesses = a.Take(first)
                .Concat(schedule.Select(w => new MesenFrameTests.Access(w.Line, w.Dot, w.Address == 0x2002, w.Address, w.Value, Array.Empty<byte>())))
                .Concat(a.Skip(last + 1)).ToList();
            Assert.Equal(handler.Count, schedule.Count);
            PpuFrame original = MesenFrameTests.Render(dump, LocalAssets.Rom!.Chr);
            PpuFrame port = MesenFrameTests.Render(replaced, LocalAssets.Rom!.Chr);
            int differ = Enumerable.Range(0, original.Pixels.Length).Count(i => original.Pixels[i] != port.Pixels[i]);
            Assert.True(differ == 0, $"{Path.GetFileName(file)} ({(upper ? "FD0F" : "FD4C")}, latency {latency}): {differ} pixels differ");
            // Within the frame the cycle model is exact, except that the console may be later by whole CPU cycles
            // (cycles stolen by DMC sample DMA, 4 cycles each; the port cannot know them). Never earlier.
            int late = 0;
            for (int k = 0; k < handler.Count; k++)
            {
                int delta = (handler[k].Line - schedule[k].Line) * 341 + handler[k].Dot - schedule[k].Dot;
                Assert.True(delta >= 0 && delta % 3 == 0 && delta <= 24,
                    $"{Path.GetFileName(file)} access {k} {handler[k].Address:X4}: dump {handler[k].Line}:{handler[k].Dot}, schedule {schedule[k]}");
                if (delta != 0) { late++; stolen.Add($"{Path.GetFileName(file)} #{k} +{delta / 3} cycles"); }
            }
            // The game cannot know the latency: the median schedule (latency 0) must give the same picture as well.
            var median = new MesenFrameTests.Dump
            {
                Vram = dump.Vram, Palette = dump.Palette, Oam = dump.Oam, Control = dump.Control, Mask = dump.Mask,
                BankSelect = dump.BankSelect, V = dump.V, T = dump.T, FineX = dump.FineX, W = dump.W, Chr = dump.Chr,
                Mirroring = dump.Mirroring, Screen = dump.Screen,
            };
            median.Accesses = a.Take(first)
                .Concat(ClassicHudSplit.Run((byte[])ram.Clone(), bank).Select(w => new MesenFrameTests.Access(w.Line, w.Dot, w.Address == 0x2002, w.Address, w.Value, Array.Empty<byte>())))
                .Concat(a.Skip(last + 1)).ToList();
            PpuFrame medianFrame = MesenFrameTests.Render(median, LocalAssets.Rom!.Chr);
            int medianDiffer = Enumerable.Range(0, original.Pixels.Length).Count(i => original.Pixels[i] != medianFrame.Pixels[i]);
            // Bound (measured 3..5 px in 3 of 18 frames): only line 184, where the $2005 writes move with the latency.
            int[] off = Enumerable.Range(0, original.Pixels.Length).Where(i => original.Pixels[i] != medianFrame.Pixels[i]).ToArray();
            Assert.True(off.Length <= 8 && off.All(i => i / 256 == 184), $"{Path.GetFileName(file)}: the median schedule changes {off.Length} pixels outside the jitter bound (line 184, at most 8)");
            if (medianDiffer != 0)
            {
                int firstPixel = Enumerable.Range(0, original.Pixels.Length).First(i => original.Pixels[i] != medianFrame.Pixels[i]);
                int lastPixel = Enumerable.Range(0, original.Pixels.Length).Last(i => original.Pixels[i] != medianFrame.Pixels[i]);
                medianDiffs.Add($"{Path.GetFileName(file)} (latency {latency}): {medianDiffer} px, ({firstPixel % 256},{firstPixel / 256})..({lastPixel % 256},{lastPixel / 256})");
            }
            exact += handler.Count - late;
            total += handler.Count;
            frames.Add($"{Path.GetFileName(file)} {(upper ? "FD0F" : "FD4C")} {latency:+0;-0;0}");
        }
        Skip.If(frames.Count == 0, $"No PPU dumps with the split in {folder} (scripts/Invoke-PpuDump.ps1).");
        output.WriteLine($"{frames.Count} frames pixel-identical with the port's schedule: {string.Join(", ", frames)}");
        output.WriteLine($"median schedule (latency 0): {frames.Count - medianDiffs.Count}/{frames.Count} frames identical; {string.Join("; ", medianDiffs)}");
        output.WriteLine($"{exact}/{total} accesses on the exact dot; later by stolen cycles: {(stolen.Count == 0 ? "none" : string.Join(", ", stolen))}.");
    }
}
