using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>06:9D65 (player contact, HP duel) and 06:9EBF (landing on a teammate) on crowded generated states.</summary>
public class ClassicPlayerContactTests(ITestOutputHelper output)
{
    private const int Cases = 24000;
    private static readonly byte[] Movements = { 0x01, 0x20, 0x21, 0x22, 0x23, 0x30, 0x3B, 0x42, 0x52, 0x09, 0x0A, 0x0F };

    [SkippableTheory]
    [InlineData((ushort)0x9D65)]
    [InlineData((ushort)0x9EBF)]
    public void MatchesRomWithPlayersOverlapping(ushort entry)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!) { InstructionLimit = 20000 };
        var random = new Random(entry);
        int rejected = 0, hp = 0, moved = 0, events = 0;
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            byte x = (byte)random.Next(entry == 0x9EBF ? 10 : 12);
            ram[0x58] = 0;
            ram[0x5C] &= (byte)(i % 3 == 0 ? 0xFF : 0xB3);
            for (int p = 0; p < 12; p++)
            {
                if (p != x)
                {
                    ram[0x314 + p] = (byte)(ram[0x314 + x] + random.Next(-6, 7));
                    ram[0x327 + p] = ram[0x327 + x];
                    ram[0x34D + p] = (byte)(ram[0x34D + x] + random.Next(-4, 5));
                    ram[0x360 + p] = ram[0x360 + x];
                    ram[0x386 + p] = (byte)(ram[0x386 + x] + random.Next(-8, 9));
                    ram[0x399 + p] = ram[0x399 + x];
                }
                ram[0x459 + p] = (byte)(Movements[random.Next(Movements.Length)] | (random.Next(2) << 7));
                ram[0x46C + p] = (byte)random.Next(3);
                ram[0x94 + p] = (byte)random.Next(3);
                ram[0xD9 + p] = 1;
                if (i % 2 == 0) ram[0x486 + p] &= 0x7F;
            }
            if (entry == 0x9EBF)
            {
                ram[0x5C] &= 0xBF;
                ram[0x650 + x] &= 0x7F;
                ram[0x42E + x] |= 0x80;            // falling
                ram[0x399 + x] = 0;
                if (i % 2 == 0) ram[0x486 + x] &= 0xBF;
                ram[0x459 + x] = (byte)(new byte[] { 0x30, 0x52, 0x3B, 0x22 }[random.Next(4)] | 0x80);
                for (int p = x & 1; p < 10; p += 2)
                {
                    if (p == x) continue;
                    ram[0x650 + p] |= 0x80; ram[0x486 + p] &= 0x7E;
                    ram[0x386 + p] = (byte)(ram[0x386 + x] - random.Next(0, 0x30)); ram[0x399 + p] = 0;
                    if ((ram[0x459 + p] & 0x7F) == 0x14) ram[0x459 + p] = 0x01;
                }
            }

            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(entry, expected, new CpuRegisters(0, x, 0), 0, 12, 13);
            if (result.UnknownRead)
            {
                Assert.Throws<NotSupportedException>(() => ClassicActionMotionTests.RunCore(entry, actual, x, 0, prg));
                rejected++;
                continue;
            }
            try { ClassicActionMotionTests.RunCore(entry, actual, x, 0, prg); }
            catch (NotSupportedException e) when (e.Message.Contains("stack page")) { rejected++; continue; }
            ClassicActionMotionTests.AssertRam(expected, actual, $"${entry:X4} X={x} case {i}");
            Assert.Equal(x, result.Registers.X);
            if (!expected.AsSpan(0x4E4, 12).SequenceEqual(ram.AsSpan(0x4E4, 12))) hp++;
            if (!expected.AsSpan(0x459, 12).SequenceEqual(ram.AsSpan(0x459, 12))) moved++;
            if (expected[0x55B] != ram[0x55B] || expected[0x4D6] != ram[0x4D6]) events++;
        }

        output.WriteLine($"${entry:X4}: {Cases - rejected} ROM calls match; {hp} changed HP, {moved} changed movements, {events} set $055B/owner; {rejected} rejected.");
        Assert.True(rejected < Cases / 20, $"{rejected} rejected states.");
        Assert.True(moved > Cases / 50, $"Only {moved} contacts.");
        if (entry == 0x9D65) Assert.True(hp > Cases / 50, $"Only {hp} HP changes.");
    }
}
