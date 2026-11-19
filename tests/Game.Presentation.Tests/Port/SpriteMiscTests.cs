using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

public sealed class SpriteMiscTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void BackgroundBankMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xDE0B);
        var paths = new HashSet<string>();
        for (int i = 0; i < 3000; i++)
        {
            byte[] original = PortTestKit.RandomRam(random);
            original[0xED] = (byte)i; // full camera domain, both camera sides and bank branches
            original[0x5F2] = (byte)i; // include byte overflow in the bank addition
            int offset = original[0xED] < 2 ? 4 : 2;
            byte target = (byte)(original[0x5F2] + offset);
            original[0x5BD] = i % 2 == 0 ? target : (byte)(target + 1);
            paths.Add($"{offset}:{original[0x5BD] == target}");
            byte[] port = (byte[])original.Clone();
            var result = runner.Call(0xDE0B, original, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead);
            var log = new List<string>();
            ClassicBackgroundBank.Run(port, PortTestKit.RecordingBus(log));
            PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, $"DE0B #{i}");
            PortTestKit.AssertRam(original, port, $"DE0B #{i}");
        }
        Assert.Equal(new[] { "2:False", "2:True", "4:False", "4:True" }, paths.Order());
        output.WriteLine("07:DE0B: 3000 ROM calls match (RAM and ordered MMC3 writes), all 4 paths.");
    }

    [SkippableFact]
    public void HudBufferMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xF3A5);
        var paths = new HashSet<string>();
        for (int i = 0; i < 3000; i++)
        {
            byte[] original = PortTestKit.RandomRam(random);
            original[0x5FA] = i % 3 == 0 ? (byte)7 : (byte)i;
            original[0x5F7] = (byte)(i / 3);
            original[0x300] = (byte)(i / 6);
            if (original[0x5FA] >= 0x80) paths.Add("inactive");
            else if (original[0x5FA] != 7) paths.Add("queue");
            else
            {
                bool even = (original[0x300] & 1) == 0;
                paths.Add(even ? "increment" : "hold");
                int next = (original[0x5F7] + (even ? 1 : 0)) & 0xFF;
                paths.Add(next == 0xFF ? "restart" : "keep");
            }
            byte[] port = (byte[])original.Clone();
            var result = runner.Call(0xF3A5, original, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead);
            ClassicHudBuffer.Run(port);
            PortTestKit.AssertRam(original, port, $"F3A5 #{i}");
            Assert.Empty(PortTestKit.RomPpuWrites(result));
        }
        Assert.Equal(new[] { "hold", "inactive", "increment", "keep", "queue", "restart" }, paths.Order());
        output.WriteLine("07:F3A5: 3000 ROM calls match (all non-stack RAM), all 6 reachable path categories.");
    }

    [SkippableFact]
    public void SpriteFlickerMatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xBF23);
        var paths = new HashSet<string>();
        var matchedCounts = new HashSet<int>();
        for (int i = 0; i < 4000; i++)
        {
            byte[] original = PortTestKit.RandomRam(random);
            // EB8C appends object ids 0..18, optionally flagged $20/$40/$80. Use unique
            // tokens to keep at most six exact matches in the six-slot BFB1/BFB5 buffers.
            int[] tokens = Enumerable.Range(0, 19).SelectMany(id => new[] { id, id | 0x20, id | 0x40, id | 0x80 })
                .OrderBy(_ => random.Next()).ToArray();
            int count = 1 + i % 32; // list $A1..$C0 precedes sort keys $C1 (ClassicSpriteVisibility)
            original[0xF4] = (byte)count;
            for (int j = 0; j < count; j++) original[0xA1 + j] = (byte)tokens[j];
            original[0x300] = (byte)(i % 11 == 0 ? 1 : 0);
            if (i % 4 != 0)
            {
                // Set the ball ground coordinate to zero; choose 0..6 visible nearby objects.
                original[0x359] = original[0x36C] = original[0x392] = original[0x3A5] = 0;
                for (int j = 0; j <= 12; j++) original[0xD9 + j] = 0;
                int nearby = i % 7;
                for (int j = 0; j < nearby; j++)
                {
                    int id = 12 - j;
                    original[0xD9 + id] = 1;
                    original[0x34D + id] = (byte)(id == 12 ? 0 : random.Next(24));
                    original[0x360 + id] = 0;
                }
                if (i % 4 == 1)
                {
                    count = 19;
                    original[0xF4] = 19;
                    for (int j = 0; j < 19; j++) original[0xA1 + j] = (byte)(j <= 12 ? j : j | 0x40);
                    // Keep <8 plain players while including nearby IDs 7..12 for the group path.
                    for (int j = 0; j < 7; j++) original[0xA1 + j] |= 0x40;
                }
            }
            if (i % 23 == 0) original[0xF4] = 0; // original do-loops still execute once after index underflow
            Cover(original);
            byte[] port = (byte[])original.Clone();
            var result = runner.Call(0xBF23, original, new CpuRegisters(0, 0, 0), 0, 6, 7);
            Assert.False(result.UnknownRead);
            ClassicSpriteFlicker.Run(port);
            PortTestKit.AssertRam(original, port, $"BF23 #{i}");
            Assert.Empty(PortTestKit.RomPpuWrites(result));
        }
        string[] expected = ["odd", "reverse", "group", "few-nearby", "visible", "invisible", "height-high", "height-far", "height-near", "six-limit", "scan-limit", "match", "mismatch"];
        Assert.Equal(expected.Order(), paths.Order());
        Assert.Equal(Enumerable.Range(0, 7), matchedCounts.Order());
        output.WriteLine("03:BF23: 4000 ROM calls match (all non-stack RAM); all 13 path categories, 0..6 exact matches.");

        void Cover(byte[] ram)
        {
            if ((ram[0x300] & 1) != 0) { paths.Add("odd"); return; }
            int count = ram[0xF4];
            if (Enumerable.Range(0, count).Count(j => ram[0xA1 + j] < 12) >= 8) { paths.Add("reverse"); return; }
            int ground = ((ram[0x359] | ram[0x36C] << 8) - (ram[0x392] | ram[0x3A5] << 8)) & 0xFFFF;
            var near = new List<int>();
            for (int id = 12; id >= 0; id--)
            {
                if ((ram[0xD9 + id] & 1) == 0) { paths.Add("invisible"); continue; }
                paths.Add("visible");
                int height = ((ram[0x34D + id] | ram[0x360 + id] << 8) - ground) & 0xFFFF;
                paths.Add(height >= 256 ? "height-high" : height >= 24 ? "height-far" : "height-near");
                if (height < 24) near.Add(id);
                if (near.Count == 6) break;
            }
            paths.Add(near.Count == 6 ? "six-limit" : "scan-limit");
            if (near.Count < 4) { paths.Add("few-nearby"); return; }
            paths.Add("group");
            int matches = 0;
            for (int j = 0; j < count; j++)
                foreach (int id in near)
                {
                    bool equal = ram[0xA1 + j] == id;
                    paths.Add(equal ? "match" : "mismatch");
                    if (equal) matches++;
                }
            matchedCounts.Add(matches);
        }
    }

    [Fact]
    public void OverlappingMatchBuffersAreRejected()
    {
        var ram = new byte[0x800];
        ram[0xF4] = 7; // seven repeated id-zero entries; below the eight-player reversal threshold
        for (int id = 0; id < 6; id++) ram[0xD9 + id] = 1;
        Assert.Throws<NotSupportedException>(() => ClassicSpriteFlicker.Run(ram));
    }

    [Fact]
    public void InvalidArgumentsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => ClassicSpriteFlicker.Run(new byte[1]));
        Assert.Throws<ArgumentException>(() => ClassicHudBuffer.Run(new byte[1]));
        Assert.Throws<ArgumentException>(() => ClassicBackgroundBank.Run(new byte[1], null!));
        Assert.Throws<ArgumentNullException>(() => ClassicBackgroundBank.Run(new byte[0x800], null!));
    }
}
