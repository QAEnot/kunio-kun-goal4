using Kunio.Game.Core;
using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

/// <summary>E4.3.q: 01:B0B9 (far call $04, menu columns / tile blocks) against the ROM.</summary>
public sealed class FootprintsTests(ITestOutputHelper output)
{
    /// <summary>
    /// Random RAM with these constraints (every other byte random):
    /// <list type="bullet">
    /// <item><c>$5C</c>: negative in 1/16 of the cases (early return), otherwise random positive.</item>
    /// <item><c>$05E8</c>: 0 in 1/16, 1 in half, any other value otherwise.</item>
    /// <item>Columns (<c>$05E8</c> = 1): <c>$05E9</c> & $7F ≤ $11 (the 18 entries of the column tables B184/B2EC;
    /// entry $12 points to $7060/$7262, PRG RAM); not $11 with <c>$05EA</c> even (the second pass would use entry $12).
    /// <c>$05EA</c> is 0..$1F in 3/4 of the cases, <c>$05EB</c> is $20 or $24 in 3/4.</item>
    /// <item>Blocks (other <c>$05E8</c>): <c>$05E9</c> & $7F ≤ $0C (13 entries of B4D2; entry $0D is $2524, I/O).</item>
    /// </list>
    /// </summary>
    [SkippableFact]
    public void MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = PortTestKit.Prg();
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var random = new Random(0xB0B9);
        var paths = new HashSet<string>();
        int calls = 0;
        for (int i = 0; i < 4000; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            ram[0x5C] = (byte)(i % 16 == 0 ? 0x80 | random.Next(0x80) : random.Next(0x80));
            int mode = i % 16 == 1 ? 0 : i % 2 == 0 ? 1 : 2 + random.Next(0xFE);
            ram[0x5E8] = (byte)mode;
            int high = random.Next(2) << 7;
            if (mode == 1)
            {
                ram[0x5EA] = (byte)(random.Next(4) == 0 ? random.Next(0x100) : random.Next(0x20));
                ram[0x5EB] = (byte)(random.Next(4) == 0 ? random.Next(0x100) : random.Next(2) == 0 ? 0x20 : 0x24);
                int index = random.Next(3) == 0 ? 0x10 + random.Next(2) : random.Next(0x12);
                if (index == 0x11 && (ram[0x5EA] & 1) == 0) index = 0x10;
                ram[0x5E9] = (byte)(high | index);
            }
            else
            {
                ram[0x5E9] = (byte)(high | (random.Next(3) == 0 ? 0x0C : random.Next(0x0D)));
            }
            string path = Path(ram, prg);
            byte[] rom = (byte[])ram.Clone(), port = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xB0B9, rom, new CpuRegisters(0, 0, 0), 0, 2, 3);
            Assert.False(result.UnknownRead, $"#{i}: the ROM read something the oracle does not model");
            var log = new List<string>();
            ClassicFootprints.Run(port, prg, PortTestKit.RecordingBus(log));
            PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, $"B0B9 #{i} {path}");
            PortTestKit.AssertRam(rom, port, $"B0B9 #{i} {path}");
            foreach (string p in path.Split(' ')) paths.Add(p);
            calls++;
        }
        string[] expected =
        {
            "blocks", "blocks-plus0", "blocks-plus4", "blocks-reset", "blocks-x0", "blocks-x8",
            "columns", "columns-hi20", "columns-hi24", "columns-left-hi20", "columns-left-hi24", "columns-long", "columns-next",
            "columns-one-pass", "columns-right", "columns-short", "columns-two-passes", "columns-wrap",
            "mode0", "script",
        };
        Assert.Equal(expected, paths.Order(StringComparer.Ordinal));
        output.WriteLine($"01:B0B9: {calls} ROM calls match (PPU writes and RAM); paths: {string.Join(", ", paths.Order(StringComparer.Ordinal))}.");
    }

    /// <summary>Indices past the ends of the pointer tables reach PRG RAM or I/O: the port throws.</summary>
    [SkippableFact]
    public void TableOverrunsThrow()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = PortTestKit.Prg();
        byte[] ram = new byte[0x800];
        ram[0x5E8] = 1;
        ram[0x5E9] = 0x12;                          // column entry $12 -> $7060
        Assert.Throws<NotSupportedException>(() => ClassicFootprints.Run(ram, prg, PortTestKit.RecordingBus(new List<string>())));
        ram = new byte[0x800];
        ram[0x5E8] = 1;
        ram[0x5E9] = 0x11;                          // second pass of an even $05EA uses entry $12
        Assert.Throws<NotSupportedException>(() => ClassicFootprints.Run(ram, prg, PortTestKit.RecordingBus(new List<string>())));
        ram = new byte[0x800];
        ram[0x5E8] = 2;
        ram[0x5E9] = 0x0D;                          // block entry $0D -> $2524
        Assert.Throws<NotSupportedException>(() => ClassicFootprints.Run(ram, prg, PortTestKit.RecordingBus(new List<string>())));
    }

    // Branch names of one call, predicted from the inputs (the routine is short enough to trace by hand).
    private static string Path(byte[] ram, ClassicPrgRom prg)
    {
        if (ram[0x5C] >= 0x80) return "script";
        if (ram[0x5E8] == 0) return "mode0";
        var p = new List<string>();
        int index = ram[0x5E9];
        if (ram[0x5E8] != 1)
        {
            p.Add("blocks");
            p.Add(index >= 0x80 ? "blocks-x8" : "blocks-x0");
            if (((index & 0x7F) + 1) >= 0x0D) p.Add("blocks-reset");
            int entry = (index & 0x7F) << 1;
            int pointer = prg.ReadByte(ClassicRomAddress.Source(1, (ushort)(0xB4D2 + entry)))
                | prg.ReadByte(ClassicRomAddress.Source(1, (ushort)(0xB4D3 + entry))) << 8;
            for (int y = 0; y < 8; y++)
            {
                int value = prg.ReadByte(ClassicRomAddress.Source(1, (ushort)(pointer + y)));
                p.Add((((value >> 5) ^ value) & 2) != 0 ? "blocks-plus4" : "blocks-plus0");
            }
            return string.Join(' ', p);
        }
        p.Add("columns");
        int lo = ram[0x5EA], hi = ram[0x5EB];
        p.Add(hi == 0x24 && lo >= 0x04 && lo < 0x1C ? "columns-short" : "columns-long");
        int passes = (lo & 1) == 0 ? 2 : 1;
        p.Add(passes == 2 ? "columns-two-passes" : "columns-one-pass");
        index += passes;
        lo = (lo + passes) & 0xFF;
        if (lo >= 0x20) { p.Add("columns-wrap"); p.Add(hi == 0x20 ? "columns-hi20" : "columns-hi24"); lo = 0; hi = hi == 0x20 ? 0x24 : 0x20; }
        if ((index & 0xFF) < 0x12) return string.Join(' ', p);
        p.Add("columns-next");
        if ((lo & 0xFF) >= 0x14) p.Add("columns-right");
        else p.Add(hi == 0x20 ? "columns-left-hi20" : "columns-left-hi24");
        return string.Join(' ', p);
    }
}
