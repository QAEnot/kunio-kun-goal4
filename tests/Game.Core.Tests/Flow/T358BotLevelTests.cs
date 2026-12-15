using System;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E28.a: the Medium and Hard bots, T358's bot speeds 1 and 2 (<see cref="T358Bots"/>).</summary>
public sealed class T358BotLevelTests(ITestOutputHelper output)
{
    private static byte[] Ram(int x, bool bot)
    {
        var ram = new byte[0x800];
        ram[0x650 + x] = bot ? (byte)0x80 : (byte)0x00;
        return ram;
    }

    [Fact]
    public void VectorBoostIsTheHacksTableChoice()
    {
        Assert.Equal(0, T358Bots.VectorBoost(Ram(3, true), 3, BotSpeed.Normal));    // the original's table (developer's Normal)
        Assert.Equal(3, T358Bots.VectorBoost(Ram(3, true), 3, BotSpeed.Medium));    // 16:9CC0
        Assert.Equal(1, T358Bots.VectorBoost(Ram(3, true), 3, BotSpeed.Hard));      // 16:9CE0
        Assert.Equal(0, T358Bots.VectorBoost(Ram(3, false), 3, BotSpeed.Hard));     // a human: 16:9C80, the original's
        byte[] taker = Ram(5, true);
        taker[0x59] = 6;
        taker[0x4D6] = 5;
        Assert.Equal(1, T358Bots.VectorBoost(taker, 5, BotSpeed.Medium));           // the set piece's taker: 16:9CA0
        taker[0x59] = 3;
        Assert.Equal(3, T358Bots.VectorBoost(taker, 5, BotSpeed.Medium));
    }

    [Theory]
    [InlineData(0x0000, 3, 0x0000)]
    [InlineData(0xF800, 3, 0xF500)]   // -8 -> -11 (16:9CC0 entry 0)
    [InlineData(0x05A8, 3, 0x08A8)]   // the diagonal 5.A8 -> 8.A8
    [InlineData(0xFA58, 3, 0xF758)]
    [InlineData(0x0800, 1, 0x0900)]
    [InlineData(0xFA58, 1, 0xF958)]   // 16:9CE0
    public void BoostAddsWholePixelsAwayFromZero(int word, int boost, int expected)
    {
        var ram = new byte[0x800];
        ram[0x2C] = (byte)word;
        ram[0x2D] = (byte)(word >> 8);
        T358Bots.Boost(ram, 0x2C, boost);
        Assert.Equal(expected, ram[0x2C] | ram[0x2D] << 8);
    }

    [Fact]
    public void HardRunsWhereTheAiWouldWalk()
    {
        Assert.Equal(0x1D, T358Bots.Action(Ram(3, true), 3, 0x21, BotSpeed.Hard));
        Assert.Equal(0x20, T358Bots.Action(Ram(3, true), 3, 0x20, BotSpeed.Hard));
        Assert.Equal(0x21, T358Bots.Action(Ram(3, true), 3, 0x21, BotSpeed.Medium));
        Assert.Equal(0x21, T358Bots.Action(Ram(3, true), 3, 0x21, BotSpeed.Normal));
        byte[] keeper = Ram(0x0A, true);
        Assert.Equal(0x21, T358Bots.Action(keeper, 0x0A, 0x21, BotSpeed.Hard));     // $067C+X = 0
        keeper[0x67C + 0x0A] = 1;
        Assert.Equal(0x1D, T358Bots.Action(keeper, 0x0A, 0x21, BotSpeed.Hard));
        byte[] taker = Ram(4, true);
        taker[0x59] = 6;
        taker[0x4D6] = 4;
        Assert.Equal(0x21, T358Bots.Action(taker, 4, 0x21, BotSpeed.Hard));
    }

    [SkippableFact]
    public void EachLevelPlaysAMatch()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var runs = new int[3];
        var speeds = new int[3];
        foreach (BotSpeed level in new[] { BotSpeed.Normal, BotSpeed.Medium, BotSpeed.Hard })
        {
            var config = new MatchConfig(1, 0, botSpeed: level);
            ClassicMatch match = MatchStarter.Start(config, rom, 0x2468).Match(rom, new MatchRules(config));
            for (int s = 0; s < 6000 && !match.Over; s++)
            {
                match.Step(new byte[] { (byte)(s % 16 == 0 ? 0x80 : 0), 0, 0, 0 });   // A: the kickoffs
                for (int x = 0; x < 12; x++)
                {
                    if (match.Ram[0x650 + x] < 0x80) continue;
                    int movement = match.Ram[0x459 + x] & 0x7F;
                    if (movement == 0x1D) runs[(int)level]++;
                    if (movement != 0x21 && movement != 0x1D && movement != 0x20) continue;
                    int vx = Math.Abs((short)(match.Ram[0x3E8 + x] | match.Ram[0x3F6 + x] << 8));
                    speeds[(int)level] = Math.Max(speeds[(int)level], vx);
                }
            }
            output.WriteLine($"{level}: run steps {runs[(int)level]}, top walking X speed {speeds[(int)level]:X4}");
        }
        Assert.True(runs[(int)BotSpeed.Hard] > runs[(int)BotSpeed.Normal], "Hard bots run");
        Assert.True(speeds[(int)BotSpeed.Medium] > speeds[(int)BotSpeed.Normal], "Medium bots walk faster");
    }
}
