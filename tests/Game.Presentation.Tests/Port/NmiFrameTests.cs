using Kunio.Game.Core;
using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

/// <summary>E4.3.b: 07:FBBB (NMI, variants FBDF and FC3D) against the ROM, up to its RTI at FCD8.</summary>
public sealed class NmiFrameTests(ITestOutputHelper output)
{
    private static readonly (int Head, int Bit)[] QueueBytes = { (0x693, 0x690), (0x6B6, 0x691), (0x6D9, 0x692) };

    /// <summary>
    /// Random RAM, with:
    /// <list type="bullet">
    /// <item><c>$4F</c> = $80, $40 or $C0 (cycled), the interrupted bank 06 or 03 (alternating pairs).</item>
    /// <item>The dispatcher's inputs as in VramDispatchTests: <c>$58</c> ≠ 0 in 1/8, <c>$59</c> 0..$0F, <c>$51</c>,
    /// queues (heads $FF or $20..$3F, lengths ≤ $20, increments 0/4), <c>$05F0</c> ≤ 4, <c>$05F8</c> &amp; $7F ≤ 6,
    /// footprint indices inside their tables.</item>
    /// <item>The sound driver RAM <c>$0700..$07FF</c> is a real driver state: from silence (as ClassicSoundDriverTests)
    /// Core's verified driver runs 0..120 frames with random requests $01..$50 first.</item>
    /// <item>The weather routines take random RAM (as their own tests).</item>
    /// </list>
    /// Compared: RAM (stack excluded), PPU and mapper writes in order, APU writes in order.
    /// </summary>
    [SkippableFact]
    public void MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = PortTestKit.Prg();
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, StopAt = 0xFCD8 };
        var random = new Random(0xFBBB);
        var paths = new HashSet<string>();
        byte[] flags = { 0x80, 0x40, 0xC0 };
        int calls = 0, apuWrites = 0;
        for (int i = 0; i < 6600; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            int flag = flags[i % 3];
            int bank = (i / 3) % 2 == 0 ? 6 : 3;
            ram[0x4F] = (byte)flag;
            RandomDispatchInputs(random, ram);
            RandomSoundState(random, ram, prg);
            string path = $"{(flag == 0xC0 ? "FC3D" : "FBDF")} bank{bank}";
            paths.Add(path);
            if (ram[0x58] == 0 && ram[0x59] is 5 or 8 or 10 && ram[0x5E8] != 0) paths.Add($"far04 bank{bank}");

            byte[] rom = (byte[])ram.Clone(), port = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xFBBB, rom, new CpuRegisters(0, 0, 0), 0, 2 * bank, 2 * bank + 1);
            Assert.False(result.UnknownRead, $"#{i}: the ROM read something the oracle does not model");
            var log = new List<string>();
            var apuLog = new List<string>();
            var apu = new ClassicApu { Write = (a, v) => apuLog.Add($"{a:X4}={v:X2}") };
            ClassicNmiFrame.Run(port, prg, PortTestKit.RecordingBus(log), apu, bank);
            string context = $"FBBB #{i} {path} $59={ram[0x59]:X2} $51={ram[0x51]:X2}";
            PortTestKit.AssertWrites(WithoutDmaBytes(PortTestKit.RomPpuWrites(result), ram, context), log, context);
            PortTestKit.AssertRam(rom, port, context);
            string[] expectedApu = result.Writes.Where(w => w.Address >= 0x4000 && w.Address <= 0x4017 && w.Address != 0x4014)
                .Select(w => $"{w.Address:X4}={w.Value:X2}").ToArray();
            Assert.True(expectedApu.SequenceEqual(apuLog), $"{context}: APU writes ROM [{string.Join(" ", expectedApu)}] port [{string.Join(" ", apuLog)}]");
            if (expectedApu.Length > 0) paths.Add("apu writes");
            apuWrites += expectedApu.Length;
            calls++;
        }
        Assert.Equal(new[] { "FBDF bank3", "FBDF bank6", "FC3D bank3", "FC3D bank6", "apu writes", "far04 bank3", "far04 bank6" }, paths.Order(StringComparer.Ordinal));
        output.WriteLine($"07:FBBB: {calls} ROM calls match (RAM, PPU/mapper writes and {apuWrites} APU writes); paths: {string.Join(", ", paths.Order(StringComparer.Ordinal))}.");
    }

    [SkippableFact]
    public void WaitNmiThrows()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = PortTestKit.Prg();
        byte[] ram = new byte[0x800];
        ram[0x4F] = 0x3F;
        Assert.Throws<NotSupportedException>(() => ClassicNmiFrame.Run(ram, prg, PortTestKit.RecordingBus(new List<string>()), null, 6));
    }

    /// <summary>
    /// The oracle records OAM DMA as the $4014 write followed by the 256 bytes it moves, as writes to $2004; the port's
    /// bus logs only $4014 (PpuBus.OamDma). The 256 entries are checked to be page 2 of the RAM before the call
    /// (EE5A runs first, before anything writes $0200-$02FF) and then removed.
    /// </summary>
    private static List<string> WithoutDmaBytes(List<string> writes, byte[] before, string context)
    {
        int dma = writes.IndexOf("4014=02");
        Assert.True(dma >= 0, $"{context}: no OAM DMA");
        for (int k = 0; k < 0x100; k++)
            Assert.Equal(PortTestKit.Format(0x2004, before[0x200 + k]), writes[dma + 1 + k]);
        writes.RemoveRange(dma + 1, 0x100);
        return writes;
    }

    private static void RandomDispatchInputs(Random random, byte[] ram)
    {
        ram[0x58] = (byte)(random.Next(8) == 0 ? 1 + random.Next(0xFF) : 0);
        ram[0x59] = (byte)random.Next(16);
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
    }

    private static void RandomSoundState(Random random, byte[] ram, ClassicPrgRom prg)
    {
        for (int a = 0x700; a <= 0x7E6; a++) ram[a] = 0;
        ram[0x7E1] = 0x8D; ram[0x7E3] = 0x40; ram[0x7E4] = 0x60; ram[0x7E5] = 0x80;
        int frames = random.Next(121);
        for (int f = 0; f < frames; f++)
        {
            if (f == 0 || random.Next(40) == 0) ClassicSoundDriver.Request(ram, prg, (byte)random.Next(1, 0x51), null);
            else ClassicSoundDriver.Update(ram, prg, null);
        }
    }
}
