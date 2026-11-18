using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

public class ClassicSoundDriverTests(ITestOutputHelper output)
{
    /// <summary>
    /// Realistic driver states: from silence, a random sound $01..$50 is requested (00:8006), then up to
    /// 600 frame updates (00:8183) run on both the ROM and Core, with further random requests on the way.
    /// RAM and the APU write sequence must match after every call.
    /// </summary>
    [SkippableFact]
    public void DriverMatchesRomFrameByFrame()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0x8183);
        int calls = 0, writes = 0, sequences = 0;
        var seen = new HashSet<int>();
        for (int run = 0; run < 160; run++)
        {
            byte[] rom = new byte[0x800];
            random.NextBytes(rom);
            for (int a = 0x700; a <= 0x7E6; a++) rom[a] = 0;
            rom[0x7E1] = 0x8D; rom[0x7E3] = 0x40; rom[0x7E4] = 0x60; rom[0x7E5] = 0x80;
            byte[] core = (byte[])rom.Clone();
            int frames = random.Next(60, 600);
            for (int f = 0; f <= frames; f++)
            {
                bool request = f == 0 || random.Next(90) == 0;
                byte sound = (byte)(random.Next(12) == 0 ? new[] { 0xFF, 0xFE, 0xFD, 0xFC, 0xFB, 0x00 }[random.Next(6)] : random.Next(1, 0x51));
                if (request) seen.Add(sound);
                var apu = new ClassicApu();
                var log = new List<string>();
                apu.Write = (a, v) => log.Add($"{a:X4}={v:X2}");
                SubroutineResult result = request
                    ? runner.Call(0x8006, rom, new CpuRegisters(sound, 0, 0), 0, 0, 1)
                    : runner.Call(0x8183, rom, new CpuRegisters(0, 0, 0), 0, 0, 1);
                Assert.False(result.UnknownRead, $"run {run} frame {f}: unknown read");
                if (request) ClassicSoundDriver.Request(core, prg, sound, apu);
                else ClassicSoundDriver.Update(core, prg, apu);
                string context = $"run {run} frame {f} ({(request ? $"request ${sound:X2}" : "update")})";
                ClassicActionMotionTests.AssertRam(rom, core, context);
                string[] expected = result.Writes.Where(w => w.Address >= 0x4000 && w.Address <= 0x4017).Select(w => $"{w.Address:X4}={w.Value:X2}").ToArray();
                Assert.True(expected.SequenceEqual(log), $"{context}: APU writes ROM [{string.Join(" ", expected)}] Core [{string.Join(" ", log)}]");
                calls++; writes += expected.Length;
            }
            sequences++;
        }
        output.WriteLine($"00:8006/8183: {calls} ROM calls in {sequences} sequences match (RAM and {writes} APU writes); {seen.Count} distinct requests.");
    }
}
