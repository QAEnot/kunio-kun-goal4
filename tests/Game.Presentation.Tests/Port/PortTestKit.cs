using Kunio.Game.Core;
using Kunio.Game.Presentation.Port;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests.Port;

/// <summary>
/// Shared helpers for the ROM differential tests of the presentation port (tasks E4.3.*).
/// Use these instead of writing new ones, so that all port tests compare the same way.
/// </summary>
internal static class PortTestKit
{
    /// <summary>The verified ROM as Core sees it (PRG + CHR). Call only after Skip.If(LocalAssets.Rom is null, ...).</summary>
    public static ClassicPrgRom Prg() => new(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);

    /// <summary>A PPU bus over a fresh state with the ROM's CHR, recording every write into <paramref name="log"/>.</summary>
    public static PpuBus RecordingBus(List<string> log)
    {
        var bus = new PpuBus(new PpuState(LocalAssets.Rom!.Chr));
        bus.Observer = (address, value) => log.Add(Format(address, value));
        return bus;
    }

    /// <summary>
    /// The ROM's writes to PPU registers ($2000-$3FFF), OAM DMA ($4014) and the mapper ($8000-$FFFF),
    /// in order, formatted like <see cref="RecordingBus"/>. RAM and APU writes are left out.
    /// </summary>
    public static List<string> RomPpuWrites(SubroutineResult result) =>
        result.Writes
            .Where(w => (w.Address >= 0x2000 && w.Address < 0x4000) || w.Address == 0x4014 || w.Address >= 0x8000)
            .Select(w => Format(w.Address, w.Value))
            .ToList();

    public static string Format(int address, byte value) => $"{address:X4}={value:X2}";

    /// <summary>Asserts the same write sequence; the message shows the first difference.</summary>
    public static void AssertWrites(IReadOnlyList<string> rom, IReadOnlyList<string> port, string context)
    {
        int n = Math.Min(rom.Count, port.Count);
        for (int i = 0; i < n; i++)
            if (rom[i] != port[i])
                Assert.Fail($"{context}: write #{i} ROM {rom[i]} port {port[i]} (ROM has {rom.Count}, port {port.Count} writes)");
        Assert.True(rom.Count == port.Count, $"{context}: ROM made {rom.Count} writes, port {port.Count}");
    }

    /// <summary>
    /// Asserts equal RAM except the CPU stack ($01C0-$01FF; the deepest push seen in any capture is
    /// $01CA, see ClassicCpuSpace). $0100-$01BF is data in this game (particles, surface) and IS compared.
    /// </summary>
    public static void AssertRam(byte[] rom, byte[] port, string context)
    {
        for (int i = 0; i < 0x800; i++)
            if ((i < 0x1C0 || i >= 0x200) && rom[i] != port[i])
                Assert.Fail($"{context}: RAM ${i:X4} ROM={rom[i]:X2} port={port[i]:X2}");
    }

    /// <summary>A 2 KiB RAM image filled from <paramref name="random"/>, with the stack area cleared.</summary>
    public static byte[] RandomRam(Random random)
    {
        var ram = new byte[0x800];
        random.NextBytes(ram);
        Array.Clear(ram, 0x1C0, 0x40);
        return ram;
    }
}
