using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

/// <summary>E4.3.p: 07:EFAD (VRAM dispatcher of the NMI) against the ROM.</summary>
public sealed class VramDispatchTests(ITestOutputHelper output)
{
    private static readonly (int Head, int Bit)[] QueueBytes = { (0x693, 0x690), (0x6B6, 0x691), (0x6D9, 0x692) };

    /// <summary>
    /// Random RAM. Branch bytes: <c>$58</c> ≠ 0 in 1/8; <c>$59</c> cycles 0..$0F; <c>$51</c> 0, 1 or 2..$FF;
    /// <c>$05E8</c> 0 in 1/4. The callees' inputs use the constraints of their own tests: queue heads $FF or
    /// $20..$3F with lengths 0..$20 and increment bytes 0/4 (VramUploadTests), footprint count <c>$05F0</c> 0..4,
    /// status kind <c>$05F8</c> &amp; $7F ≤ 6 (StatusBarTests), and the table index constraints of FootprintsTests.
    /// </summary>
    [SkippableFact]
    public void MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = PortTestKit.Prg();
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var random = new Random(0xEFAD);
        var paths = new HashSet<string>();
        int calls = 0;
        for (int i = 0; i < 4800; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            ram[0x58] = (byte)(random.Next(8) == 0 ? 1 + random.Next(0xFF) : 0);
            ram[0x59] = (byte)(i % 16);
            ram[0x51] = (byte)(random.Next(3) switch { 0 => 0, 1 => 1, _ => 2 + random.Next(0xFE) });
            foreach ((int head, int bit) in QueueBytes)
            {
                ram[head] = random.Next(3) == 0 ? (byte)random.Next(0x20, 0x40) : (byte)0xFF;
                ram[head + 2] = (byte)random.Next(0x21);
                ram[bit] = (byte)(random.Next(2) * 4);
            }
            ram[0x5F0] = (byte)random.Next(5);
            ram[0x5F8] = (byte)(random.Next(7) | (ram[0x5F8] & 0x80));
            ram[0x5E8] = (byte)(random.Next(4) == 0 ? 0 : random.Next(2) == 0 ? 1 : 2 + random.Next(0xFE));
            int high = ram[0x5E9] & 0x80;
            if (ram[0x5E8] == 1)
            {
                ram[0x5EA] = (byte)random.Next(0x20);
                int index = random.Next(0x12);
                if (index == 0x11 && (ram[0x5EA] & 1) == 0) index = 0x10;
                ram[0x5E9] = (byte)(high | index);
            }
            else ram[0x5E9] = (byte)(high | random.Next(0x0D));

            string path = Path(ram);
            paths.Add(path);
            byte[] rom = (byte[])ram.Clone(), port = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xEFAD, rom, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"#{i}: the ROM read something the oracle does not model");
            var log = new List<string>();
            ClassicVramDispatch.Run(port, prg, PortTestKit.RecordingBus(log));
            string context = $"EFAD #{i} {path} $58={ram[0x58]:X2} $59={ram[0x59]:X2} $51={ram[0x51]:X2} $05E8={ram[0x5E8]:X2}";
            PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, context);
            PortTestKit.AssertRam(rom, port, context);
            calls++;
        }
        string[] expected =
        {
            "frame0 sub1", "frame0 sub2", "frame0 sub3", "frame0 sub4", "frame0 sub6",
            "frame1 sub1", "frame1 sub2", "frame1 sub3", "frame1 sub4", "frame1 sub6",
            "frame2 sub1", "frame2 sub2", "frame2 sub3", "frame2 sub4", "frame2 sub6",
            "far04 sub10", "far04 sub5", "far04 sub8",
            "queues other screen", "queues sub0", "queues sub10 no footprints", "queues sub11", "queues sub12", "queues sub13",
            "queues sub14", "queues sub15", "queues sub5 no footprints", "queues sub7", "queues sub8 no footprints", "queues sub9",
        };
        Assert.Equal(expected.Order(StringComparer.Ordinal), paths.Order(StringComparer.Ordinal));
        output.WriteLine($"07:EFAD: {calls} ROM calls match (PPU and mapper writes, RAM); {paths.Count} paths.");
    }

    /// <summary>Unsupported inputs of the callees surface through the dispatcher: a queue length ≥ $21 (endless loop in
    /// the ROM) and a footprint table overrun (PRG RAM).</summary>
    [SkippableFact]
    public void UnsupportedInputsThrow()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = PortTestKit.Prg();
        byte[] ram = new byte[0x800];
        foreach ((int h, _) in QueueBytes) ram[h] = 0xFF;
        ram[0x58] = 1;
        ram[0x693] = 0x23;
        ram[0x695] = 0x21;
        Assert.Throws<NotSupportedException>(() => ClassicVramDispatch.Run(ram, prg, PortTestKit.RecordingBus(new List<string>())));
        ram = new byte[0x800];
        ram[0x59] = 5;
        ram[0x5E8] = 1;
        ram[0x5E9] = 0x12;
        Assert.Throws<NotSupportedException>(() => ClassicVramDispatch.Run(ram, prg, PortTestKit.RecordingBus(new List<string>())));
    }

    private static string Path(byte[] ram)
    {
        int sub = ram[0x59];
        if (ram[0x58] != 0) return "queues other screen";
        if (sub == 0) return "queues sub0";
        if (sub < 5 || sub == 6) return $"frame{Math.Min((int)ram[0x51], 2)} sub{sub}";
        if (sub == 5 || sub == 8 || sub == 10) return ram[0x5E8] == 0 ? $"queues sub{sub} no footprints" : $"far04 sub{sub}";
        return $"queues sub{sub}";
    }
}
