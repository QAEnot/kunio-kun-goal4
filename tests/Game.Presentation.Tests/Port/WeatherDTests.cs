using Kunio.Game.Core;
using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

public sealed class WeatherDTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void DCB1MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = PortTestKit.Prg();
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xDCB1);
        var paths = new HashSet<string>();
        int calls = 0;
        byte[] selectors = [5, 6, 0x85, 0x86];
        // Unrestricted RAM, with selectors and camera Y systematically cycled over all bytes.
        for (int i = 0; i < 3000; i++)
        {
            byte[] original = PortTestKit.RandomRam(random);
            original[0x466] = i % 5 < 4 ? selectors[i % 5] : (byte)(i / 5);
            original[0xEE] = (byte)i;
            Check(original, (byte[])original.Clone());
        }
        for (int i = 0; i < 3000; i++) Sequence(i, 20);
        // Full effect lifetimes: moving sequences reach $38, frozen ones retain their state.
        // Cover every camera byte and both directions on independent RAM images.
        for (int i = 0; i < 256; i++) Sequence(i, 60);
        string[] expected = ["inactive", "init-five", "init-six", "animate-five", "animate-six", "seed-borrow", "seed-no-borrow", "frozen", "moving", "x-skip", "x-five-step", "x-five-clamp", "x-six-step", "x-six-clamp", "y-step", "y-skip", "life-reset", "life-keep", "attribute-add", "attribute-mask-phase", "attribute-mask-last-three", "finish", "continue"];
        Assert.Equal(expected.Order(), paths.Order());
        output.WriteLine($"07:DCB1: {calls} ROM calls match (all non-stack RAM, no PPU/mapper writes); all {expected.Length} path categories covered.");

        void Sequence(int i, int frames)
        {
            byte[] original = PortTestKit.RandomRam(random);
            original[0x466] = (byte)(i % 2 == 0 ? 0x85 : 0x86);
            original[0xEE] = (byte)i;
            // Alternate moving/frozen by a different bit from the direction selector.
            original[0x5C] = (byte)((original[0x5C] & 0x7F) | ((i & 2) << 6));
            byte[] port = (byte[])original.Clone();
            for (int frame = 0; frame <= frames; frame++) Check(original, port);
        }

        void Check(byte[] original, byte[] port)
        {
            byte[] before = (byte[])original.Clone();
            var result = runner.Call(0xDCB1, original, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"call {calls}");
            ClassicWeatherD.DCB1(port, prg);
            PortTestKit.AssertRam(original, port, $"07:DCB1 call {calls}");
            Assert.Empty(PortTestKit.RomPpuWrites(result));
            Cover(before, original, result);
            calls++;
        }

        void Cover(byte[] before, byte[] after, SubroutineResult result)
        {
            int effect = before[0x466] & 0x7F;
            if (effect != 5 && effect != 6) { paths.Add("inactive"); return; }
            bool init = before[0x466] >= 0x80;
            paths.Add((init ? "init-" : "animate-") + (effect == 5 ? "five" : "six"));
            if (init)
            {
                var seedWrites = result.Writes.TakeWhile(w => w.Address != 0x466)
                    .Where(w => w.Address >= 0x100 && w.Address < 0x130).ToArray();
                Assert.Equal(48, seedWrites.Length);
                Assert.Equal(Enumerable.Range(0x100, 48), seedWrites.Select(w => (int)w.Address).Order());
                // Classify the original's chained subtraction using the observed writes,
                // including carry passed from the preceding particle for effect 5.
                int carry = 1;
                for (int y = 11; y >= 0; y--)
                {
                    if (effect == 6)
                        carry = (prg.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xDDDB + y))) ^ 0xFF) >= 7 ? 1 : 0;
                    int height = prg.ReadByte(ClassicRomAddress.Source(7, (ushort)(0xDDE7 + y))) - before[0xEE] - (1 - carry);
                    carry = height >= 0 ? 1 : 0;
                    paths.Add(carry == 0 ? "seed-borrow" : "seed-no-borrow");
                }
            }
            bool moving = before[0x5C] < 0x80;
            paths.Add(moving ? "moving" : "frozen");
            if (moving && !init)
            {
                int phase = ((before[0x13F] + 1) & 0xFF) & 3;
                for (int y = 0; y < 12; y++)
                {
                    int group = y & 3;
                    if (group < phase) paths.Add("x-skip");
                    else if (effect == 5) paths.Add(before[0x100 + y] >= 0xFE ? "x-five-clamp" : "x-five-step");
                    else paths.Add(before[0x100 + y] < 2 ? "x-six-clamp" : "x-six-step");
                    paths.Add(group == phase ? "y-step" : "y-skip");
                    paths.Add(((before[0x118 + y] - 1) & 0x80) != 0 ? "life-reset" : "life-keep");
                }
            }
            for (int y = 0; y < 12; y++)
                paths.Add(y >= 9 ? "attribute-mask-last-three" : (after[0x118 + y] & 7) == 0 ? "attribute-add" : "attribute-mask-phase");
            paths.Add(after[0x13F] >= 0x38 ? "finish" : "continue");
        }
    }

    [Fact]
    public void InvalidArgumentsAreRejected()
    {
        Assert.Throws<ArgumentException>(() => ClassicWeatherD.DCB1(new byte[1], null!));
        Assert.Throws<ArgumentNullException>(() => ClassicWeatherD.DCB1(new byte[0x800], null!));
    }
}
