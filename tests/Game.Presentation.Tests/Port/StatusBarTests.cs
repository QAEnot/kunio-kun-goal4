using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

/// <summary>E4.3.w: 07:E170 (status bar) and 07:F0B4 (frame-0 dispatcher) against the ROM.</summary>
public sealed class StatusBarTests(ITestOutputHelper output)
{
    private delegate void Port(Span<byte> ram, Kunio.Game.Core.ClassicPrgRom rom, PpuBus bus);

    private static void Compare(SubroutineRunner runner, ushort entry, byte[] ram, Port port, string context)
    {
        byte[] rom = (byte[])ram.Clone(), copy = (byte[])ram.Clone();
        SubroutineResult result = runner.Call(entry, rom, new CpuRegisters(0, 0, 0), 0, 12, 13);
        Assert.False(result.UnknownRead, $"{context}: the ROM read something the oracle does not model");
        var log = new List<string>();
        port(copy, PortTestKit.Prg(), PortTestKit.RecordingBus(log));
        PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, context);
        PortTestKit.AssertRam(rom, copy, context);
    }

    /// <summary>
    /// Constraints: <c>$05F8</c> = kind 0..6 (the seven entries of 07:E219, the values Core writes) with bit 7 random;
    /// <c>$05F9</c> zero 1/3 of the time (first call: attribute row).
    /// </summary>
    [SkippableFact]
    public void StatusBarMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var random = new Random(0xE170);
        var paths = new HashSet<string>();
        int calls = 0;
        for (int i = 0; i < 2800; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            ram[0x5F8] = (byte)((i % 7) | (random.Next(4) == 0 ? 0 : 0x80));
            if (random.Next(3) == 0) ram[0x5F9] = 0;
            if (ram[0x5F8] < 0x80) paths.Add("not requested");
            else if (ram[0x5F9] == 0) paths.Add("attribute row");
            else paths.Add($"message {ram[0x5F8] & 0x7F}");
            Compare(runner, 0xE170, ram, ClassicStatusBar.StatusBar, $"E170 #{i} $05F8={ram[0x5F8]:X2} $05F9={ram[0x5F9]:X2}");
            calls++;
        }
        var expected = new[] { "attribute row", "not requested" }.Concat(Enumerable.Range(0, 7).Select(k => $"message {k}"));
        Assert.Equal(expected.Order(), paths.Order());
        output.WriteLine($"07:E170: {calls} ROM calls match (PPU writes and RAM); {paths.Count} paths.");
    }

    /// <summary>
    /// Kinds 7..$7F (never written by the game) index past 07:E219: the port must match the ROM, or throw
    /// <see cref="NotSupportedException"/> where the pointer reaches memory the port does not model.
    /// </summary>
    [SkippableFact]
    public void KindsPastTheTableMatchRomOrThrow()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var random = new Random(0xE219);
        int matched = 0, thrown = 0;
        for (int kind = 7; kind < 0x80; kind++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            ram[0x5F8] = (byte)(kind | 0x80);
            ram[0x5F9] = 1;
            byte[] rom = (byte[])ram.Clone(), copy = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xE170, rom, new CpuRegisters(0, 0, 0), 0, 12, 13);
            var log = new List<string>();
            if (result.UnknownRead)
            {
                Assert.Throws<NotSupportedException>(() => ClassicStatusBar.StatusBar(copy, PortTestKit.Prg(), PortTestKit.RecordingBus(log)));
                thrown++;
                continue;
            }
            ClassicStatusBar.StatusBar(copy, PortTestKit.Prg(), PortTestKit.RecordingBus(log));
            PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, $"kind {kind:X2}");
            PortTestKit.AssertRam(rom, copy, $"kind {kind:X2}");
            matched++;
        }
        output.WriteLine($"kinds $07..$7F: {matched} match the ROM, {thrown} throw where the ROM reads unmodelled memory.");
    }

    /// <summary>All four outcomes of F0B4: columns ($05AB bit 7), goal ($05F5 ≠ $FF), status bar ($05F8 negative), none.
    /// Branch-selecting bytes are drawn so each outcome is frequent; the callees' own inputs use the constraints of
    /// their tests (status kind 0..6).</summary>
    [SkippableFact]
    public void Frame0MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };
        var random = new Random(0xF0B4);
        var paths = new HashSet<string>();
        int calls = 0;
        for (int i = 0; i < 2400; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            int outcome = i % 4;
            ram[0x5AB] = (byte)(outcome == 0 ? ram[0x5AB] | 0x80 : ram[0x5AB] & 0x7F);
            ram[0x5F5] = outcome == 1 ? (byte)random.Next(0xFF) : outcome == 0 && random.Next(2) == 0 ? (byte)random.Next(0xFF) : (byte)0xFF;
            ram[0x5F8] = (byte)(random.Next(7) | (outcome == 2 || random.Next(2) == 0 && outcome < 2 ? 0x80 : 0));
            paths.Add((ram[0x5AB] & 0x80) != 0 ? "columns" : ram[0x5F5] != 0xFF ? "goal" : ram[0x5F8] >= 0x80 ? "status bar" : "none");
            Compare(runner, 0xF0B4, ram, ClassicStatusBar.Frame0, $"F0B4 #{i}");
            calls++;
        }
        Assert.Equal(new[] { "columns", "goal", "none", "status bar" }, paths.Order());
        output.WriteLine($"07:F0B4: {calls} ROM calls match (PPU writes and RAM); outcomes: {string.Join(", ", paths.Order())}.");
    }
}
