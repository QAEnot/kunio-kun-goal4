using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>Match clock 07:D6E7, background 07:D01F and weather choice far $13 (03:BAF9) against the ROM.</summary>
public class ClassicMatchClockTests(ITestOutputHelper output)
{
    private const int Cases = 24000;

    [SkippableTheory]
    [InlineData(0x44, 0, 3)]   // throw-in
    [InlineData(0x48, 0, 3)]   // corner
    [InlineData(0x48, 1, 10)]  // goal kick
    public void RestartSetupEntersTheLossClock(byte script, byte lastTouch, byte taker)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var ram = new byte[0x800];
        ram[0x59] = 2;
        ram[0x5C] = script;
        ram[0x4D6] = lastTouch;
        ram[0x5C1] = 1;
        ram[0x5BE] = 19;
        var expected = (byte[])ram.Clone();
        Assert.False(runner.Call(0xC89C, expected, new CpuRegisters(0, 0, 0), 0, 12, 13).UnknownRead);
        ClassicFieldEvents.Run(ram, prg);
        ClassicActionMotionTests.AssertRam(expected, ram, "restart");
        Assert.Equal(6, ram[0x59]);
        Assert.Equal(taker, ram[0x4D6]);
        Assert.False(runner.Call(0xD6E7, expected, new CpuRegisters(0, 0, 0), 0, 12, 13).UnknownRead);
        ClassicMatchClock.Tick(ram, prg);
        ClassicActionMotionTests.AssertRam(expected, ram, "restart clock");
        Assert.Equal(1, ram[0x5C2]);
    }

    [SkippableFact]
    public void LossAccruesBeforeCountdownAndSharesItsFractionWithTheCountdown()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var ram = new byte[0x800];
        void Tick(int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                var expected = (byte[])ram.Clone();
                var result = runner.Call(0xD6E7, expected, new CpuRegisters(0, 0, 0), 0, 12, 13);
                Assert.False(result.UnknownRead);
                ClassicMatchClock.Tick(ram, prg);
                ClassicActionMotionTests.AssertRam(expected, ram, "LOSS tick");
            }
        }

        ram[0x5C1] = 2;
        ram[0x59] = 2;
        ram[0x492] = 0x40;
        ram[0x4D6] = 9;
        Tick();                                      // field player
        ram[0x4D6] = 10;
        ram[0x686] = 0x80;
        Tick();                                      // keeper outside own band
        ram[0x686] = ram[0x492] = 0;
        Tick();                                      // loose ball
        ram[0x57] = 0x20;
        ram[0x59] = 6;
        Tick();                                      // shootout
        Assert.Equal(0, ram[0x5C2]);
        ram[0x57] = 0;
        Tick(39);
        Assert.Equal(39, ram[0x5C2]);
        ram[0x59] = 2;
        ram[0x492] = 0x40;
        Tick();
        Assert.Equal(1, ram[0x5C3]);
        Assert.Equal(0, ram[0x5C2]);
        ram[0x5C5] = 1;
        ram[0x5C4] = 5;
        ram[0x5C3] = 9;
        ram[0x5C2] = 39;
        Tick();
        Assert.Equal(new byte[] { 0, 9, 5, 1 }, ram[0x5C2..0x5C6]);

        Array.Clear(ram, 0x5BE, 8);
        ram[0x5C3] = 2;
        ram[0x5C2] = 3;
        Tick(10);                                    // keeper still holds it at 0:00
        Assert.Equal(3, ram[0x5C2]);
        ram[0x492] = 0;
        Tick(4);
        Assert.Equal(1, ram[0x5C3]);
        Assert.Equal(19, ram[0x5C2]);
        Tick(20);
        Assert.Equal(0, ram[0x5C3]);
        ram[0x59] = 6;
        Tick(21);                                    // the new second is spent on that same tick
        Assert.Equal(0, ram[0x5C3]);
        Assert.Equal(19, ram[0x5C2]);
        Assert.Equal(0, ram[0x5C]);
        ram[0x59] = 2;
        Tick();
        Assert.Equal(0x40, ram[0x5C]);
    }

    [SkippableTheory]
    [InlineData((ushort)0xD6E7)]
    [InlineData((ushort)0xD01F)]
    [InlineData((ushort)0xBAF9)]
    public void MatchesRomOnGeneratedState(ushort entry)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(entry);
        var outcomes = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            for (int a = 0x5BE; a <= 0x5C5; a++) if (i % 3 != 0) ram[a] = (byte)random.Next(i % 5 == 0 ? 2 : 10);
            if (i % 2 == 0) ram[0x5C] &= 0xBF;
            if (i % 3 == 0) ram[0x57] &= 0xDF;
            if (i % 4 == 0) ram[0x466] = (byte)(new byte[] { 0, 2, 4, 0x82, 0x84, 1 }[random.Next(6)]);
            if (i % 2 == 0) ram[0x494] = (byte)random.Next(0x50);
            if (i % 2 == 0) ram[0x5FE] = (byte)(random.Next(8) << 5);
            if (i % 5 == 0) ram[0x5FD] = 0;
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = entry == 0xBAF9
                ? runner.Call(entry, expected, new CpuRegisters(0, 0, 0), 0, 6, 7)
                : runner.Call(entry, expected, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead);
            switch (entry)
            {
                case 0xD6E7: ClassicMatchClock.Tick(actual, prg); break;
                case 0xD01F: ClassicMatchClock.TeamBackground(actual); break;
                default: ClassicMatchClock.ChooseWeather(actual, prg); break;
            }
            ClassicActionMotionTests.AssertRam(expected, actual, $"${entry:X4} case {i}");
            for (int a = 0x13F; a <= 0x141; a++)
                Assert.True(expected[a] == actual[a], $"${entry:X4} case {i}: stack-page ${a:X4} ROM={expected[a]:X2} Core={actual[a]:X2}");
            string key = expected[0x466] != ram[0x466] ? $"weather -> ${expected[0x466]:X2}"
                : expected[0x5FD] != ram[0x5FD] ? "wind changed"
                : expected[0x5C] != ram[0x5C] ? "half ended"
                : expected[0x5C2] != ram[0x5C2] ? "stoppage changed" : "other";
            outcomes[key] = outcomes.GetValueOrDefault(key) + 1;
        }
        output.WriteLine($"${entry:X4}: {Cases} ROM calls match (incl. $013F..$0141): " + string.Join(", ", outcomes.Select(kv => $"{kv.Key} {kv.Value}")));
    }

    [SkippableFact]
    public void CameraFollowMatchesRomInBank03()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(0xBCF1);
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            int y = ram[0x3AD] & 0x0F;
            if (i % 2 == 0)
            {
                // Camera near the followed object so that both small and large steps occur.
                int cx = (ram[0x314 + y] | ram[0x327 + y] << 8) - 0x80 + random.Next(-0x60, 0x60);
                int cy = (ram[0x34D + y] | ram[0x360 + y] << 8) - 0x80 + random.Next(-0x60, 0x60);
                ram[0xEC] = (byte)cx; ram[0xED] = (byte)(cx >> 8); ram[0xEE] = (byte)cy; ram[0xEF] = (byte)(cy >> 8);
            }
            if (i % 3 == 0) ram[0x59] = (byte)random.Next(10);
            if (i % 4 == 0) ram[0x5F6] = (byte)(i % 8 == 0 ? 0x30 : 0xD0);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xBCF1, expected, new CpuRegisters(0, 0, 0), 0, 6, 7);
            Assert.False(result.UnknownRead);
            ClassicCamera.Follow(actual);
            ClassicActionMotionTests.AssertRam(expected, actual, $"03:BCF1 case {i}");
        }
        output.WriteLine($"03:BCF1 (far $1B): {Cases} ROM calls match.");
    }

    [SkippableTheory]
    [InlineData((ushort)0xC89C)]
    [InlineData((ushort)0xBE88)]
    public void FieldEventsMatchRom(ushort entry)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var runner = new SubroutineRunner(LocalAssets.Rom!);
        var random = new Random(entry);
        var outcomes = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < Cases; i++)
        {
            byte[] ram = new byte[0x800];
            random.NextBytes(ram);
            if (i % 4 != 0) ram[0x5C] |= 0x40;
            if (i % 3 == 0) ram[0x5C] &= 0xF0;
            if (i % 5 == 0) ram[0x52F] = ram[0x52E];
            if (i % 2 == 0) ram[0x57] &= 0xDF;
            ram[0x4D6] = (byte)random.Next(13);
            ram[0x5AC] = (byte)random.Next(8); ram[0x5AD] = (byte)random.Next(8);
            for (int k = 0; k < 4; k++) ram[0x5AE + k] = (byte)random.Next(0x10);
            if (i % 2 == 0) ram[0x518] = (byte)random.Next(4);
            byte[] expected = (byte[])ram.Clone(), actual = (byte[])ram.Clone();
            SubroutineResult result = entry == 0xBE88
                ? runner.Call(entry, expected, new CpuRegisters(0, 0, 0), 0, 2, 3)
                : runner.Call(entry, expected, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead);
            if (entry == 0xBE88) ClassicFieldEvents.SetPieceSetup(actual, prg); else ClassicFieldEvents.Run(actual, prg);
            ClassicActionMotionTests.AssertRam(expected, actual, $"${entry:X4} case {i}");
            Assert.True(expected[0x13F] == actual[0x13F], $"${entry:X4} case {i}: $013F");
            string key = expected[0x59] != ram[0x59] ? $"sub-screen -> {expected[0x59]}" : expected[0x5F8] != ram[0x5F8] ? "status bar" : expected[0x4D6] != ram[0x4D6] ? "taker chosen" : "other";
            outcomes[key] = outcomes.GetValueOrDefault(key) + 1;
        }
        output.WriteLine($"${entry:X4}: {Cases} ROM calls match: " + string.Join(", ", outcomes.Select(kv => $"{kv.Key} {kv.Value}")));
    }
}
