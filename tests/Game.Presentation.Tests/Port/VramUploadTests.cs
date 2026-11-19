using Kunio.Game.Core;
using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

/// <summary>E4.3.c: 07:EFE5 (queues), 07:D61A (frame-1 HUD rows) and 07:F340 (frame 2) against the ROM.</summary>
public sealed class VramUploadTests(ITestOutputHelper output)
{
    private delegate void Upload(Span<byte> ram, PpuBus bus);

    private static readonly (int Head, int Bit)[] QueueBytes = { (0x693, 0x690), (0x6B6, 0x691), (0x6D9, 0x692) };

    /// <summary>
    /// Constraints: each head is $FF (1/3) or a PPU address high byte $20..$3F (the palette queue gets $3F half the
    /// time, to take the F09E reset); length 0..$20 (0 = 256 bytes, the DEY wrap); increment bytes 0 or 4 (the values
    /// the game stores). $4C random.
    /// </summary>
    private static void RandomQueues(Random random, byte[] ram, bool allEmpty = false)
    {
        foreach ((int head, int bit) in QueueBytes)
        {
            bool palette = head == 0x6D9;
            ram[head] = allEmpty || random.Next(3) == 0 ? (byte)0xFF
                : palette && random.Next(2) == 0 ? (byte)0x3F : (byte)random.Next(0x20, 0x40);
            ram[head + 2] = (byte)(random.Next(8) == 0 ? 0 : random.Next(1, 0x21));
            ram[bit] = (byte)(random.Next(2) * 4);
        }
    }

    private static List<string> Port(byte[] ram, Upload call)
    {
        var log = new List<string>();
        call(ram, PortTestKit.RecordingBus(log));
        return log;
    }

    private static void Compare(SubroutineRunner runner, ushort entry, byte[] ram, Upload call, string context)
    {
        byte[] rom = (byte[])ram.Clone(), port = (byte[])ram.Clone();
        SubroutineResult result = runner.Call(entry, rom, new CpuRegisters(0, 0, 0), 0, 12, 13);
        Assert.False(result.UnknownRead, $"{context}: the ROM read something the oracle does not model");
        List<string> log = Port(port, call);
        PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, context);
        PortTestKit.AssertRam(rom, port, context);
    }

    [SkippableFact]
    public void QueuesMatchRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var random = new Random(0xEFE5);
        var paths = new HashSet<string>();
        int calls = 0;
        for (int i = 0; i < 3000; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            RandomQueues(random, ram);
            foreach ((int head, _) in QueueBytes)
            {
                string q = $"{head:X3}";
                if (ram[head] >= 0x80) paths.Add(q + " empty");
                else
                {
                    paths.Add(q + (ram[head + 2] == 0 ? " length 0 (256 bytes)" : " sent"));
                    if (head == 0x6D9) paths.Add(ram[head] == 0x3F ? "palette $3Fxx reset" : "palette other address");
                }
            }
            Compare(runner, 0xEFE5, ram, ClassicVramUpload.Queues, $"EFE5 #{i}");

            // The RAM side must equal Core's flush (ClassicVramFlush, used by the logic step).
            byte[] port = (byte[])ram.Clone(), core = (byte[])ram.Clone();
            Port(port, ClassicVramUpload.Queues);
            core[0x58] = 1;
            ClassicVramFlush.Run(core);
            core[0x58] = ram[0x58];
            for (int a = 0x690; a < 0x700; a++) Assert.True(port[a] == core[a], $"EFE5 #{i}: ${a:X4} port {port[a]:X2} Core flush {core[a]:X2}");
            Assert.Equal(core[0x4C], port[0x4C]);
            calls++;
        }
        string[] expected = QueueBytes.SelectMany(q => new[] { $"{q.Head:X3} empty", $"{q.Head:X3} sent", $"{q.Head:X3} length 0 (256 bytes)" })
            .Concat(new[] { "palette $3Fxx reset", "palette other address" }).ToArray();
        Assert.Equal(expected.Order(), paths.Order());
        output.WriteLine($"07:EFE5: {calls} ROM calls match (PPU writes and RAM; RAM side equals ClassicVramFlush); {paths.Count} paths.");
    }

    [SkippableFact]
    public void Frame1HudMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var random = new Random(0xD61A);
        var paths = new HashSet<string>();
        int calls = 0;
        for (int i = 0; i < 2400; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            ram[0x59] = (byte)(i % 8);                                          // $59 in 0..7, cycled
            ram[0x5A] = random.Next(4) == 0 ? (byte)random.Next(8) : ram[0x59]; // copy equal 3/4 of the time
            bool play = ram[0x59] == ram[0x5A] && (ram[0x59] == 2 || ram[0x59] == 6);
            paths.Add(ram[0x59] != ram[0x5A] ? "copy differs" : play ? "play" : "other sub-screen");
            if (play)
            {
                paths.Add((ram[0x5AB] & 0x20) != 0 ? "attribute row" : "no attribute row");
                paths.Add((ram[0x5AB] & 0x10) != 0 ? "graphics row" : "no graphics row");
            }
            Compare(runner, 0xD61A, ram, ClassicVramUpload.Frame1Hud, $"D61A #{i} $59={ram[0x59]} $5A={ram[0x5A]} $05AB={ram[0x5AB]:X2}");
            calls++;
        }
        Assert.Equal(new[] { "attribute row", "copy differs", "graphics row", "no attribute row", "no graphics row", "other sub-screen", "play" }, paths.Order());
        output.WriteLine($"07:D61A: {calls} ROM calls match (PPU writes and RAM); {paths.Count} paths.");
    }

    [SkippableFact]
    public void Frame2MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var random = new Random(0xF340);
        var paths = new HashSet<string>();
        int calls = 0;
        for (int i = 0; i < 3200; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            RandomQueues(random, ram, allEmpty: random.Next(3) != 0);           // queues pending 1/3 of the time
            int[] subs = { 2, 6, 0, 1, 3, 4, 5, 7 };
            ram[0x59] = (byte)subs[random.Next(4) == 0 ? random.Next(subs.Length) : random.Next(2)];
            ram[0x5A] = random.Next(5) == 0 ? (byte)random.Next(8) : ram[0x59];
            ram[0x5F0] = (byte)(i % 5);                                         // footprint count 0..4
            bool pending = (ram[0x693] & ram[0x6B6] & ram[0x6D9]) != 0xFF;
            if (pending) paths.Add("queues pending");
            else if (ram[0x59] != ram[0x5A]) paths.Add("copy differs");
            else
            {
                paths.Add(ram[0x59] == 2 || ram[0x59] == 6 ? "HUD tiles" : "no HUD tiles");
                paths.Add(ram[0x5F0] == 0 ? "no footprints" : "footprints");
            }
            Compare(runner, 0xF340, ram, ClassicVramUpload.Frame2, $"F340 #{i} $59={ram[0x59]} $5A={ram[0x5A]} $05F0={ram[0x5F0]}");
            calls++;
        }
        Assert.Equal(new[] { "HUD tiles", "copy differs", "footprints", "no HUD tiles", "no footprints", "queues pending" }, paths.Order());
        output.WriteLine($"07:F340: {calls} ROM calls match (PPU writes and RAM); {paths.Count} paths.");
    }

    /// <summary>The footprint loop is DEX/BPL: it continues while X after the decrement is below $80. Count $81 (X starts
    /// at $80) writes 129 footprints; counts $82..$FF write one and stop. Checked against the ROM.</summary>
    [SkippableFact]
    public void LargeFootprintCountsMatchRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var random = new Random(0xF382);
        foreach (int count in new[] { 0x7F, 0x80, 0x81, 0x82, 0xC0, 0xFF })
        {
            byte[] ram = PortTestKit.RandomRam(random);
            RandomQueues(random, ram, allEmpty: true);
            ram[0x59] = ram[0x5A] = 2;
            ram[0x5F0] = (byte)count;
            Compare(runner, 0xF340, ram, ClassicVramUpload.Frame2, $"F340 count ${count:X2}");
        }
    }

    [Fact]
    public void LongQueueThrows()
    {
        foreach ((int head, _) in QueueBytes)
        {
            byte[] ram = new byte[0x800];
            foreach ((int h, _) in QueueBytes) ram[h] = 0xFF;
            ram[head] = 0x23;
            ram[head + 2] = 0x21;
            var bus = new PpuBus(new Kunio.Game.Presentation.Ppu.PpuState(new byte[0x2000]));
            var e = Assert.Throws<NotSupportedException>(() => ClassicVramUpload.Queues(ram, bus));
            Assert.Contains($"${head:X4}", e.Message);
            Assert.Throws<NotSupportedException>(() => ClassicVramUpload.Frame2(ram, bus));
        }
    }
}
