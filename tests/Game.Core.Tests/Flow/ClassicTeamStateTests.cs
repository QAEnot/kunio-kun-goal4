using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class ClassicTeamStateTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LiveLineupAndTacticsOnlyChangeOneSidesBytes(int side)
    {
        byte[] raw = new byte[ClassicMatch.StateSize];
        for (int i = 0; i < raw.Length; i++) raw[i] = (byte)(13 * i + 37);
        raw[0x52C + side] = 0xEB;
        var team = new ClassicTeamState(raw, side);
        Assert.True(team.UsesStockLineup);
        Assert.Equal(11, team.EngineTeam);
        var edit = new ClassicTeamEditor(raw, side);
        var expected = raw.ToArray();
        byte[] order = [4, 5, 1, 0, 3, 2];
        var lineup = new TeamLineup(Formation.F221, order, new byte[6], 0);
        MatchRules.WriteLineup(raw, side, lineup, 6);
        expected[0x530 + side] = 2;
        for (int p = 0; p < 6; p++)
        {
            expected[0x532 + side + 2 * p] = (byte)(order[p] + 6);
            Assert.Equal(6 + order[p], team.RosterIndex(p));
        }
        Assert.Equal(Formation.F221, team.Formation);
        Assert.Equal(expected, raw);
        edit.SetTactics(0x52);
        expected[0x5D3 + side] = 0x52;
        Assert.Equal(0x52, team.Tactics);
        Assert.Equal(expected, raw);
        raw[0x52C + side] = 3;
        Assert.False(team.UsesStockLineup);
        Assert.Equal(3, team.EngineTeam);
    }

    [SkippableTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void HostSwapKeepsTheTwoJapanRostersDistinct(int host)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(0, 0, team0: Teams.Japan1, team1: Teams.Japan2, hostTeam: host);
        var start = MatchStarter.StartPlayable(config, rom, 7);
        for (int side = 0; side < 2; side++)
        {
            var team = new ClassicTeamState(start.Ram, side);
            Assert.False(team.UsesStockLineup);
            Assert.Equal(0, team.EngineTeam);
            for (int p = 0; p < 6; p++)
                Assert.Equal((side ^ host) * 6 + p, team.RosterIndex(p));
        }
    }

    [Fact]
    public void InvalidSideOrPositionCannotAliasTheOpponentOrClock()
    {
        var ram = new byte[ClassicMatch.StateSize];
        Assert.Throws<ArgumentException>(() => new ClassicTeamState(ram.AsSpan(1), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicTeamState(ram, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicTeamEditor(ram, 2).SetTactics(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicTeamState(ram, 0).RosterIndex(6));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicTeamEditor(ram, 1).SetRosterIndex(-1, 4));
        Assert.Equal(new byte[ram.Length], ram);
    }
}
