using Kunio.Game.Core.Flow;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class CpuDuelBotTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LevelsFollowTeamsAcrossSidesIncludingKeepersAndShootoutPads(int host)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x65A] = ram[0x65B] = 0x80;
        foreach (var first in Enum.GetValues<BotSpeed>())
        foreach (var second in Enum.GetValues<BotSpeed>())
        {
            var config = new MatchConfig(0, 0, hostTeam: host, botSpeed: first, botSpeed1: second);
            Assert.True(config.CpuDuel);
            var rules = new MatchRules(config);
            using var scope = ClassicStepState.Enter(new ClassicStepState { Rules = rules });
            var humans = new HumanControl();
            for (int phase = 0; phase < 2; phase++)
            {
                ram[0x57] = phase == 0 ? MatchStarter.Mode : MatchStarter.TournamentMode;
                using var controls = PrimeControls.ForStep(rules, ram, humans);
                for (int team = 0; team < 2; team++)
                {
                    int side = team ^ host;
                    var level = team == 0 ? first : second;
                    Assert.Equal(level, rules.BotForSide(side));
                    Assert.Equal(level == BotSpeed.Prime ? BotSpeed.Normal : level, T358Bots.ForSide(side));
                    var coaching = level is BotSpeed.Medium or BotSpeed.Hard ? level : BotSpeed.Normal;
                    Assert.Equal(coaching, BotTactics.Level(side));
                    Assert.Equal(coaching, BotKeepers.Level(ram, 10 + side));
                    for (int i = 0; i < TeamLineup.Positions; i++)
                    {
                        byte pad = TeamLineup.HumanNumber(team, i);
                        Assert.Equal(level == BotSpeed.Prime, humans.IsPrimePad(pad));
                        int obj = side + 2 * (phase == 0 ? TeamLineup.PadPosition(i) : i);
                        Assert.Equal(level == BotSpeed.Prime ? obj : HumanControl.None, humans.Object(pad));
                    }
                }
            }
            Assert.False(humans.Active);
        }
    }

    [Fact]
    public void SeparateLevelsAreLocalOnlyAndCannotLeakIntoOtherModes()
    {
        Assert.Throws<ArgumentException>(() => new MatchConfig(0, 1, botSpeed1: BotSpeed.R5));
        Assert.Throws<ArgumentException>(() => new MatchConfig(1, 0, botSpeed1: BotSpeed.R5));
        Assert.Throws<ArgumentException>(() => new MatchConfig(0, 0, MatchMode.PenaltyTraining, botSpeed1: BotSpeed.R5));
        Assert.Throws<ArgumentException>(() => new MatchConfig(0, 0, MatchMode.PenaltyTournament, botSpeed1: BotSpeed.R5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MatchConfig(0, 0, botSpeed1: (BotSpeed)5));
        var mixed = new MatchConfig(0, 0, botSpeed1: BotSpeed.R5);
        Assert.Throws<InvalidOperationException>(() => mixed.ToBytes());
        Assert.Throws<ArgumentException>(() => MatchRules.ForNetplay(mixed));
        foreach (var level in Enum.GetValues<BotSpeed>())
        {
            var shared = new MatchConfig(0, 0, botSpeed: level);
            Assert.Equal(shared.ToBytes(), new MatchConfig(0, 0, botSpeed: level, botSpeed1: level).ToBytes());
            Assert.Equal(level, MatchConfig.Read(shared.ToBytes()).BotSpeed1);
        }
    }
}
