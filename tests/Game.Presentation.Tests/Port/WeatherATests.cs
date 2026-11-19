using Kunio.Game.Core;
using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

public sealed class WeatherATests(ITestOutputHelper output)
{
    [SkippableFact]
    public void D993MatchesRom() => Compare(0xD993, 1, ClassicWeatherA.D993);

    [SkippableFact]
    public void D891MatchesRom() => Compare(0xD891, 2, ClassicWeatherA.D891);

    private delegate void WeatherCall(Span<byte> ram, ClassicPrgRom rom);

    private void Compare(ushort entry, byte effect, WeatherCall call)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = PortTestKit.Prg();
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(entry);
        var paths = new HashSet<string>();
        int calls = 0;
        for (int i = 0; i < 3000; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            // All RAM bytes are unrestricted. Cycle selectors to guarantee both entry branches
            // and every other selector; enumerate OAM limits and wind across their full byte domain.
            ram[0x466] = i % 3 == 0 ? (byte)(effect | 0x80) : i % 3 == 1 ? effect : (byte)(i / 3);
            ram[0x140] = (byte)i;
            ram[0x5E3] = (byte)i;
            ram[0x3AC] = (byte)(i >> 1);
            Check(ram, (byte[])ram.Clone());
        }
        for (int i = 0; i < 160; i++)
        {
            byte[] original = PortTestKit.RandomRam(random);
            original[0x466] = (byte)(effect | 0x80);
            byte[] port = (byte[])original.Clone();
            for (int frame = 0; frame <= 20; frame++) Check(original, port);
        }
        string[] expected = effect == 1
            ? ["inactive", "init", "animate", "phase-reset", "phase-keep", "height-wrap", "height-keep", "hidden", "visible"]
            : ["inactive", "init", "animate", "wind-calm", "wind-positive", "wind-negative", "fall", "respawn", "linger", "seed-clamp", "seed-keep", "no-oam", "oam", "hidden", "visible", "tile-falling", "tile-landing", "sprite-limit", "twelve-limit"];
        Assert.Equal(expected.Order(), paths.Order());
        output.WriteLine($"07:{entry:X4}: {calls} ROM calls match (all non-stack RAM, no PPU/mapper writes); all {expected.Length} paths covered.");

        void Check(byte[] original, byte[] port)
        {
            byte[] before = (byte[])original.Clone();
            var result = runner.Call(entry, original, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"07:{entry:X4} call {calls}");
            call(port, prg);
            PortTestKit.AssertRam(original, port, $"07:{entry:X4} call {calls}");
            Assert.Empty(PortTestKit.RomPpuWrites(result));
            Cover(before, original);
            calls++;
        }

        void Cover(byte[] before, byte[] after)
        {
            int selector = before[0x466];
            if (selector != effect && selector != (effect | 0x80)) { paths.Add("inactive"); return; }
            bool init = selector >= 0x80;
            paths.Add(init ? "init" : "animate");
            if (effect == 1)
            {
                if (init) return;
                int phase = before[0x3AE];
                for (int y = 0; y < 12; y++)
                {
                    phase = (phase + 1) & 0xFF;
                    paths.Add(phase >= 11 ? "phase-reset" : "phase-keep");
                    if (phase >= 11) phase = 0;
                    paths.Add(((before[0x10C + y] + 0x40) & 0xFF) >= 0xBD ? "height-wrap" : "height-keep");
                    paths.Add(after[0x10C + y] >= before[0x13E] ? "hidden" : "visible");
                }
                return;
            }
            int wind = before[0x140];
            paths.Add(wind >= 3 && wind < 0x80 ? "wind-positive" : wind >= 0x80 && wind < 0xFE ? "wind-negative" : "wind-calm");
            int seed = before[0x5E4];
            for (int y = 0; y < 12; y++)
            {
                int life = before[0x118 + y];
                if (init)
                {
                    int value = prg.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xD8A1 + y))) & 0x3F;
                    paths.Add(value >= 0x2F ? "seed-clamp" : "seed-keep");
                    life = (value >= 0x2F ? 0 : value) | 0x80;
                }
                life = (life - 1) & 0xFF;
                paths.Add(life >= 0x80 ? "fall" : life < 0x77 ? "respawn" : "linger");
                if (life < 0x77)
                {
                    seed = (seed + 1) & 0xFF;
                    int value = prg.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xD891 + seed))) & 0x3C;
                    paths.Add(value >= 0x2F ? "seed-clamp" : "seed-keep");
                }
            }
            if (before[0x5E3] == 0) { paths.Add("no-oam"); return; }
            paths.Add("oam");
            int count = before[0x5E3] < 12 ? before[0x5E3] : 12;
            paths.Add(count == 12 ? "twelve-limit" : "sprite-limit");
            for (int y = 0; y < count; y++)
            {
                paths.Add(y < before[0x3AC] ? "visible" : "hidden");
                paths.Add(after[0x118 + y] >= 0x80 ? "tile-falling" : "tile-landing");
            }
        }
    }

    [Fact]
    public void InvalidRamIsRejected()
    {
        Assert.Throws<ArgumentException>(() => ClassicWeatherA.D993(new byte[1], null!));
        Assert.Throws<ArgumentException>(() => ClassicWeatherA.D891(new byte[1], null!));
    }
}
