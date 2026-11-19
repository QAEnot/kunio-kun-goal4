using Kunio.Game.Core;
using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

public sealed class WeatherBTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void DB78MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = PortTestKit.Prg();
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xDB78);
        var paths = new HashSet<string>();
        int calls = 0;
        // No RAM restrictions: enumerate selectors, RNG seeds, freeze bits and visibility limits.
        for (int i = 0; i < 3000; i++)
        {
            byte[] original = PortTestKit.RandomRam(random);
            original[0x466] = i % 3 == 0 ? (byte)0x83 : i % 3 == 1 ? (byte)3 : (byte)(i / 3);
            original[0x45] = (byte)i;
            original[0x5C] = (byte)i;
            original[0x3AC] = (byte)i;
            Check(original, (byte[])original.Clone());
        }
        // Each sequence performs initialisation and twenty animation calls on independent copies.
        for (int i = 0; i < 3000; i++)
        {
            byte[] original = PortTestKit.RandomRam(random);
            original[0x466] = 0x83;
            byte[] port = (byte[])original.Clone();
            for (int frame = 0; frame <= 20; frame++) Check(original, port);
        }
        string[] expected = ["inactive", "init", "animate", "seed-carry", "seed-no-carry", "frozen", "moving", "respawn", "keep-age", "height-borrow", "height-high", "height-visible", "young", "middle", "old", "cmp-negative", "cmp-positive", "inc-negative", "inc-positive", "dec-negative", "dec-positive", "limit-equal", "limit-greater", "clip", "visible", "flip", "normal"];
        Assert.Equal(expected.Order(), paths.Order());
        output.WriteLine($"07:DB78: {calls} ROM calls match (all non-stack RAM, no PPU/mapper writes); all {expected.Length} path categories covered.");

        void Check(byte[] original, byte[] port)
        {
            byte[] before = (byte[])original.Clone();
            var result = runner.Call(0xDB78, original, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"call {calls}");
            ClassicWeatherB.DB78(port, prg);
            PortTestKit.AssertRam(original, port, $"07:DB78 call {calls}");
            Assert.Empty(PortTestKit.RomPpuWrites(result));
            Cover(before, original);
            calls++;
        }

        void Cover(byte[] before, byte[] after)
        {
            if (before[0x466] != 3 && before[0x466] != 0x83) { paths.Add("inactive"); return; }
            bool init = before[0x466] == 0x83;
            paths.Add(init ? "init" : "animate");
            // Recover pre-animation state for coverage classification; the ROM comparison above
            // is the independent correctness oracle, not this branch accounting.
            byte[] state = (byte[])before.Clone();
            if (init)
            {
                int a = state[0x45], b = state[0x46], carry = 1;
                state[0x13D] = state[0x13E] = 0x80;
                for (int x = 11; x >= 0; x--)
                {
                    b ^= a;
                    int sum = b + a + carry;
                    carry = sum >> 8;
                    paths.Add(carry == 0 ? "seed-no-carry" : "seed-carry");
                    a = sum & 0xFF;
                    state[0x100 + x] = (byte)a;
                    state[0x124 + x] = 0;
                    state[0x118 + x] = prg.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xDCA5 + x)));
                }
            }
            paths.Add(before[0x5C] >= 0x80 ? "frozen" : "moving");
            if (before[0x5C] < 0x80)
            {
                for (int x = 11; x >= 0; x--)
                {
                    int age = (state[0x118 + x] + 1) & 0xFF;
                    bool respawn = age >= 0x6E;
                    paths.Add(respawn ? "respawn" : "keep-age");
                    int pos = state[0x100 + x], velocity = state[0x124 + x];
                    if (respawn)
                    {
                        age = 0; velocity = 0;
                        pos = ((state[0x45] & 0x1E) - 0x0F + state[0x13D]) & 0xFF;
                    }
                    int height = state[0x13E] - age;
                    paths.Add(height < 0 ? "height-borrow" : height >= 0xC0 ? "height-high" : "height-visible");
                    paths.Add(age < 0x14 ? "young" : age < 0x28 ? "middle" : "old");
                    bool negative = ((state[0x13D] - pos) & 0x80) != 0;
                    paths.Add(negative ? "cmp-negative" : "cmp-positive");
                    int updated = (velocity + (negative ? -1 : 1)) & 0xFF;
                    paths.Add((negative ? "dec-" : "inc-") + (updated >= 0x80 ? "negative" : "positive"));
                }
            }
            for (int y = 0; y < 12; y++)
            {
                paths.Add(y == before[0x3AC] ? "limit-equal" : y > before[0x3AC] ? "limit-greater" : after[0x10C + y] >= before[0x56] ? "clip" : "visible");
                paths.Add(after[0x124 + y] >= 0x80 ? "flip" : "normal");
            }
        }
    }

    [Fact]
    public void InvalidArgumentsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => ClassicWeatherB.DB78(new byte[1], null!));
        Assert.Throws<ArgumentNullException>(() => ClassicWeatherB.DB78(new byte[0x800], null!));
    }
}
