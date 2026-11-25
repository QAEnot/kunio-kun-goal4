using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// E3.3.e.1.l: helpers of menu sub-screen 6 against the ROM, each as its own complete call with bank 05 at $8000
/// (r6 = 10, r7 = 11). Random RAM; $05C9 within the tables (0..9; rows 2..9 for 96AA, which 9396 and 945E call only
/// there); the cursor within the row's values (0..15) — the values 955D/81DD give it. RAM compared except the stack.
/// </summary>
public class Menu6HelpersTests(ITestOutputHelper output)
{
    private const int Cases = 2000;

    private static ClassicPrgRom Prg() => new(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);

    private SortedSet<string> Compare(string name, ushort entry, Func<Random, byte[]> image, Func<byte[], string> core,
        ushort? stopAt = null, bool ppu = false)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { StopAt = stopAt, Ppu = ppu, NmiAt = ppu ? new HashSet<ushort> { 0xECBF } : null };
        var random = new Random(entry);
        var paths = new SortedSet<string>();
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = image(random);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            if (ppu) runner.InitialPpuControl = ram[0x4C];
            SubroutineResult result = runner.Call(entry, expected, new CpuRegisters(0, 0, 0), 0, 10, 11);
            if (stopAt is not null) Assert.True(runner.LastStopped, $"{name} case {i}: did not reach {stopAt:X4}");
            Assert.False(result.UnknownRead, $"{name} case {i}: unknown read {runner.LastUnknownSources}");
            paths.Add(core(actual));
            ClassicActionMotionTests.AssertRam(expected, actual, $"{name} case {i}");
        }
        output.WriteLine($"05:{entry:X4} {name}: {Cases} ROM calls match; paths {string.Join(", ", paths)}.");
        return paths;
    }

    private static byte[] Image(Random random, int low, int high)
    {
        byte[] ram = new byte[0x800];
        random.NextBytes(ram);
        ram[0x5C9] = (byte)random.Next(low, high + 1);
        ram[0x5CA] = (byte)random.Next(16);
        return ram;
    }

    private static string[] States(int low, int high) => Enumerable.Range(low, high - low + 1).Select(s => $"state {s}").ToArray();

    [SkippableFact]
    public void TablesMatchRom()
    {
        var prg = Prg();
        var paths = Compare("94C2", 0x9361, r => Image(r, 0, 9),
            m => { int s = m[0x5C9]; ClassicMenu6Helpers.Tables(m, prg); return $"state {s}"; }, stopAt: 0x9364);
        Assert.Equal(States(0, 9).OrderBy(s => s, StringComparer.Ordinal), paths);
    }

    [SkippableFact]
    public void CursorFromRowMatchesRom()
    {
        var prg = Prg();
        var paths = Compare("955D", 0x955D, r => Image(r, 0, 9),
            m => { int s = m[0x5C9]; ClassicMenu6Helpers.CursorFromRow(m, prg); return $"state {s}"; });
        Assert.Equal(States(0, 9).OrderBy(s => s, StringComparer.Ordinal), paths);
    }

    [SkippableFact]
    public void RowFromCursorMatchesRom()
    {
        var prg = Prg();
        var paths = Compare("95E6", 0x95E6, r => Image(r, 0, 9),
            m => { int s = m[0x5C9]; ClassicMenu6Helpers.RowFromCursor(m, prg); return $"state {s}"; });
        Assert.Equal(States(0, 9).OrderBy(s => s, StringComparer.Ordinal), paths);
    }

    [SkippableFact]
    public void RowTextMatchesRom()
    {
        var prg = Prg();
        var paths = Compare("96AA", 0x96AA, r => Image(r, 2, 9),
            m => { int s = m[0x5C9]; ClassicMenu6Helpers.RowText(m, prg); return $"state {s}"; });
        Assert.Equal(States(2, 9).OrderBy(s => s, StringComparer.Ordinal), paths);
    }

    /// <summary>9396 with the PPU model (ECBF NMI). Constraints: $58 = 2, $59 = $86 (80DF ran; EFAD depends on the
    /// sub-screen), sound driver idle, queues flushed, $05C9 = 0 (80DF clears it; also 2..9 to cover the restore).</summary>
    [SkippableFact]
    public void SetupMatchesRom()
    {
        var prg = Prg();
        var paths = Compare("9396", 0x9396, r =>
        {
            var m = Image(r, 0, 9);
            if (r.Next(2) == 0) m[0x5C9] = 0;
            ClassicSoundDriver.Request(m, prg, 0);
            m[0x58] = 2; m[0x59] = 0x86;
            m[0x693] = m[0x6B6] = m[0x6D9] = 0xFF;
            return m;
        }, m =>
        {
            int s = m[0x5C9];
            using (ClassicNmi.Enter(prg, null, true)) ClassicMenu6Helpers.Setup(m, prg);
            return s < 2 ? "state 0/1" : "row state";
        }, ppu: true);
        Assert.Equal(new[] { "row state", "state 0/1" }, paths.ToArray());
    }
}
