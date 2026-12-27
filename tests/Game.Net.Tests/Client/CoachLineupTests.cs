using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Net.Tests.Client;

public sealed class CoachLineupTests
{
    [Theory]
    [InlineData(-1, Formation.F221, "MF FW MF DF DF GK")]
    [InlineData(0, Formation.F212, "MF FW FW DF DF GK")]
    [InlineData(1, Formation.F122, "MF FW FW MF DF GK")]
    public void ShapesMatchTheTacticsScreenAndKeepAllTwelveControllers(int strategy, Formation shape, string roles)
    {
        var roster = new TeamRecord();
        roster.SetRoster(TeamRecord.Rows - 1, 0, 0);
        var config = new MatchConfig(6, 6, lineup0: CoachLineup.Pick(roster, Teams.Japan1, 0, strategy),
            lineup1: CoachLineup.Pick(roster, Teams.Japan2, 1, strategy));
        for (int side = 0; side < 2; side++)
        {
            TeamLineup lineup = config.Lineup(side);
            Assert.Equal(shape, lineup.Formation);
            Assert.Equal(roles, string.Join(" ", Enumerable.Range(0, 6).Select(i => CoachLineup.Role(shape, i))));
            TeamLineup defaults = TeamLineup.Default(side, 6);
            Assert.Equal(defaults.Captain, lineup.Captain);
            Assert.Equal(defaults.Controllers.ToArray(), lineup.Controllers.ToArray());
            Assert.Equal(defaults.Characters.ToArray(), lineup.Characters.ToArray()); // identical cards tie
        }
    }

    [Fact]
    public void PrefersStrongKeeperFastMidfielderPowerfulShootersAndTacklersAtTheBack()
    {
        var roster = new TeamRecord();
        int[] hp = { 80, 70, 50, 50, 55, 50 };
        int[] contact = { 0, 3, 0, 1, 3, 3 };
        for (int c = 0; c < TeamLineup.Positions; c++)
        {
            roster.SetRoster(6 + c, 0, (byte)hp[c]);
            roster.SetRoster(6 + c, 1, (byte)(c == 5 ? 0 : 1));
            roster.SetRoster(6 + c, 2, (byte)contact[c]);
        }
        var original = roster.Canonical();
        TeamLineup lineup = CoachLineup.Pick(roster, Teams.Japan2, 1, 0);
        Assert.Equal(new byte[] { 5, 1, 4, 2, 3, 0 }, lineup.Characters.ToArray());
        int score = CoachLineup.Strength(roster, Teams.Japan2);
        Assert.True(score > CoachLineup.Strength(roster, Teams.Japan1));
        Assert.Equal(original, roster.Canonical());

        // Changes to the other squad, AI icons, skills or supers cannot influence the coach.
        roster.SetRoster(0, 0, 255);
        roster.SetRoster(6, 2, 0xC0);
        roster.SetRoster(7, 3, 255);
        roster.SetSuper(8, 0, 255);
        Assert.Equal(score, CoachLineup.Strength(roster, Teams.Japan2));
        Assert.Equal(lineup.Characters.ToArray(), CoachLineup.Pick(roster, Teams.Japan2, 0, 0).Characters.ToArray());
    }

    [SkippableFact]
    public void ReadsAllEightyFourCardsAsShownInTheLockerRoom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        for (int team = 0; team < MatchConfig.TeamCount; team++)
        {
            var roster = TeamRecord.FromClassic(rom, Teams.EngineTeam(team));
            for (int c = 0; c < TeamLineup.Positions; c++)
                Assert.Equal(PlayerCards.Read(rom, team, c), CoachLineup.Card(roster, team, c));
        }
    }
}
