using Kunio.Game.Core.Flow;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class BotLevelsTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void MixedLevelsFollowPositionsAndAllFreePlayersUsePads(int host)
    {
        var levels = new BotLevels().WithTeam(0, [0, 1, 2, 3, 4, 5]).WithTeam(1, [1, 2, 4, 3, 5, 2]);
        var config = new MatchConfig(hostTeam: host, botSpeed: BotSpeed.Hard, botLevels: levels);
        var bytes = config.ToBytes();
        var copy = MatchConfig.Read(bytes);
        Assert.Equal(bytes, copy.ToBytes());
        Assert.Equal(9, bytes[0]);
        Assert.Equal(config.Lineup(0).Controllers.ToArray(), copy.Lineup(0).Controllers.ToArray());
        var rules = MatchRules.ForNetplay(copy);
        var ram = new byte[ClassicMatch.StateSize];
        Array.Fill(ram, (byte)0x80, 0x650, 12);
        ram[0x59] = 2;
        using var scope = ClassicStepState.Enter(new ClassicStepState { Rules = rules });
        var humans = new HumanControl();
        humans.SetObject(1, (byte)host);
        using (BotControls.ForStep(rules, ram, humans))
        {
            for (int team = 0; team < 2; team++)
            for (int p = 0; p < 6; p++)
            {
                int obj = 2 * p + (team ^ host);
                int code = levels.Code(team, p);
                BotSpeed speed = code == 0 ? BotSpeed.Hard : (BotSpeed)(code - 1);
                Assert.Equal(speed, rules.BotForPlayer(obj));
                Assert.Equal(obj != host, humans.IsBotPad(humans.HumanOf(obj)));
                Assert.InRange(humans.HumanOf(obj), 1, 12);
                Assert.False(ClassicAiTeam.R5Player(ram, obj));
                Assert.Equal(BotSpeed.Normal, BotTactics.Level(obj));
            }
            Assert.Equal(BotSpeed.Normal, BotKeepers.Level(ram, 10 + (1 ^ host)));
            Assert.Equal(0, T358Bots.VectorBoost(ram, host + 2, T358Bots.ForPlayer(host + 2)));
            Assert.Equal(0, T358Bots.VectorBoost(ram, host + 4, T358Bots.ForPlayer(host + 4)));
        }
        Assert.Equal(host, humans.Object(1));
        Assert.Equal(0, humans.HumanOf(host + 8));
        bytes[26] |= 0xF0;
        Assert.Throws<FormatException>(() => MatchConfig.Read(bytes));
    }
}
