using Kunio.Game.Presentation.Port;
using Kunio.Game.Core;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

public sealed class WeatherCTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void DA81MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xDA81);
        var paths = new HashSet<string>();
        var seedIndexes = new HashSet<int>();
        int calls = 0;
        // No unsupported/excluded RAM states. Cycle entry selectors and OAM limits through
        // their byte domains; all remaining bytes are random, including both wind bytes.
        for (int i = 0; i < 3000; i++)
        {
            byte[] original = PortTestKit.RandomRam(random);
            original[0x466] = i % 3 == 0 ? (byte)0x84 : i % 3 == 1 ? (byte)4 : (byte)(i / 3);
            original[0x45] = (byte)i;
            original[0x5E3] = (byte)i;
            original[0x3AC] = (byte)(i >> 1);
            Check(original, (byte[])original.Clone());
        }
        for (int i = 0; i < 3000; i++)
        {
            byte[] original = PortTestKit.RandomRam(random);
            original[0x466] = 0x84;
            byte[] port = (byte[])original.Clone();
            for (int frame = 0; frame <= 20; frame++) Check(original, port);
        }
        string[] expected = ["inactive", "init", "animate", "seed-index-wrap", "seed-index-keep", "seed-loop", "seed-even-pass", "seed-finish", "single-wind", "double-wind", "height-keep", "height-wrap-positive", "height-wrap-negative", "phase-carry", "phase-no-carry", "no-oam", "oam", "visible", "limit-equal", "limit-greater", "sprite-limit", "twelve-limit", "both-limits"];
        Assert.Equal(expected.Order(), paths.Order());
        Assert.Equal(Enumerable.Range(0, 8), seedIndexes.Order());
        output.WriteLine($"07:DA81: {calls} ROM calls match (all non-stack RAM, no PPU/mapper writes); all {expected.Length} path categories and all 8 seed indexes covered.");

        void Check(byte[] original, byte[] port)
        {
            byte[] before = (byte[])original.Clone();
            var result = runner.Call(0xDA81, original, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"call {calls}");
            ClassicWeatherC.DA81(port);
            PortTestKit.AssertRam(original, port, $"07:DA81 call {calls}");
            Assert.Empty(PortTestKit.RomPpuWrites(result));
            Cover(before, result);
            calls++;
        }

        void Cover(byte[] before, SubroutineResult result)
        {
            bool init = before[0x466] == 0x84;
            if (!init && before[0x466] != 4) { paths.Add("inactive"); return; }
            paths.Add(init ? "init" : "animate");
            if (init)
            {
                seedIndexes.Add(before[0x45] & 7);
                // Every init visits twelve consecutive descending indexes (with one wrap),
                // first Y=11,9,..1 then Y=10,8,..0. The ROM write counts assert both passes.
                paths.UnionWith(["seed-index-wrap", "seed-index-keep", "seed-loop", "seed-even-pass", "seed-finish"]);
                var seedWrites = result.Writes.TakeWhile(w => w.Address != 0x466)
                    .Where(w => w.Address >= 0x100 && w.Address < 0x124).ToArray();
                Assert.Equal(36, seedWrites.Length);
                Assert.Equal(Enumerable.Range(0x100, 36), seedWrites.Select(w => (int)w.Address).Order());
                Assert.Equal(new byte[] { 0xB0, 0x90, 0x70, 0x50, 0x30, 0x10, 0xA0, 0x80, 0x60, 0x40, 0x20, 0 },
                    seedWrites.Where(w => w.Address >= 0x10C && w.Address < 0x118).Select(w => w.Value));
            }
            // Classify animation branches on independent random animation entries; this avoids
            // duplicating the initialisation generator in the coverage accounting.
            if (!init)
            {
                for (int x = 0; x < 12; x++)
                {
                    bool twice = (before[0x118 + x] & 0x40) != 0;
                    paths.Add(twice ? "double-wind" : "single-wind");
                    int height = (before[0x10C + x] + before[0x141] * (twice ? 2 : 1)) & 0xFF;
                    bool wrap = height >= 0xB2;
                    paths.Add(!wrap ? "height-keep" : before[0x141] < 0x80 ? "height-wrap-positive" : "height-wrap-negative");
                    paths.Add(wrap ? "phase-carry" : "phase-no-carry");
                }
            }
            if (before[0x5E3] == 0) { paths.Add("no-oam"); return; }
            paths.Add("oam");
            int count = before[0x5E3] < 12 ? before[0x5E3] : 12;
            paths.Add(before[0x5E3] == 12 ? "both-limits" : count < 12 ? "sprite-limit" : "twelve-limit");
            for (int y = 0; y < count; y++)
                paths.Add(y < before[0x3AC] ? "visible" : y == before[0x3AC] ? "limit-equal" : "limit-greater");
        }
    }

    [Fact]
    public void InvalidRamIsRejected() =>
        Assert.Throws<ArgumentException>(() => ClassicWeatherC.DA81(new byte[1]));
}
