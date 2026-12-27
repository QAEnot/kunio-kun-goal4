using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using static Kunio.Game.Net.Client.PadBot;

namespace Kunio.Game.Net.Tests.Client;

public sealed class CoachRoleTests
{
    private readonly byte[] _ram = new byte[ClassicMatch.StateSize], _pads = new byte[12];
    private readonly HumanControl _humans = new();
    private readonly CoachTeam _coach;

    public CoachRoleTests()
    {
        var roster = new TeamRecord();
        roster.SetRoster(TeamRecord.Rows - 1, 0, 0);
        _coach = new CoachTeam(0, roster, 0, TeamLineup.Default(0, 6),
            new CoachPlan(160, 4, 116, 18, 2, 45, 24, 4, 36, true, 1));
        _ram[0x59] = 2;
        _ram[0xF2] = 96;
        for (byte p = 0; p < 6; p++) _humans.SetObject(p + 1, (byte)(2 * p));
        for (int i = 0; i < 12; i++) Place(i, i % 2 == 0 ? 190 : 800, 196);
    }

    private void Place(int obj, int x, int y, int z = 0)
    {
        x += 112;
        _ram[0x314 + obj] = (byte)x;
        _ram[0x327 + obj] = (byte)(x >> 8);
        _ram[0x34D + obj] = (byte)y;
        _ram[0x386 + obj] = (byte)z;
    }

    private void Holder(int obj, int x, int y, int z = 0)
    {
        Place(12, x, y, z);
        Place(obj, x, y, z);
        _ram[0x492] = 64;
        _ram[0x4D6] = (byte)obj;
    }

    private int Read(int p)
    {
        _coach.Play(_ram, _humans, _pads);
        return _pads[p];
    }

    [Theory]
    [InlineData(71, 80, false, 23, true)]
    [InlineData(72, 80, false, 23, false)]
    [InlineData(76, 80, true, 14, true)]
    [InlineData(88, 80, true, 14, false)]
    public void UsesSlidesAgainstTheStrongerRunner(int hp, int rival, bool running, int gap, bool slide) =>
        Assert.Equal(slide, CoachTeam.Slide(hp, rival, running, gap));

    [Fact]
    public void OneStoppageIsInconclusiveButTwoChangeTheNextChallenge()
    {
        Place(0, 210, 196);
        Holder(1, 230, 196);
        for (int attempt = 0; attempt < 2; attempt++)
        {
            Assert.Equal(B, Read(0) & (A | B));
            _ram[0x59] = 6;
            _ram[0x5C] = 0x60;
            for (int step = 0; step < 30; step++) Read(0);
            _ram[0x59] = 2;
            _ram[0x5C] = 0;
        }
        Assert.Equal(0, Read(0) & (A | B));
    }

    [Fact]
    public void RepeatsTheRunAfterAnInterruptedApproachAndResetsOnTurning()
    {
        var roster = new TeamRecord();
        roster.SetRoster(TeamRecord.Rows - 1, 0, 0);
        var lineup = TeamLineup.Default(0, 6);
        var current = new CoachTeam(0, roster, 0, lineup);
        var previous = new CoachTeam(0, roster, 0, lineup, CoachPlan.Aerial);
        int Next(CoachTeam team)
        {
            team.Play(_ram, _humans, _pads);
            return _pads[4] & 3;
        }
        Holder(0, 210, 196);
        Place(8, 184, 196);
        Assert.Equal(new[] { Left, 0, Left, Left, 0, Left }, Enumerable.Range(0, 6).Select(_ => Next(current)));
        Assert.Equal(new[] { Left, 0, Left, Left, Left, Left }, Enumerable.Range(0, 6).Select(_ => Next(previous)));
        Place(8, 35, 196);
        Assert.Equal(Right, Next(current));
        Assert.Equal(0, Next(current));
        Place(8, 72, 196);
        for (int i = 0; i < 6; i++) Assert.Equal(Right, Next(current));
    }

    [Theory]
    [InlineData(ForwardPress.Challenge, false, true)]
    [InlineData(ForwardPress.Challenge, true, false)]
    [InlineData(ForwardPress.Screen, false, false)]
    [InlineData(ForwardPress.MatchStrength, false, false)]
    public void StrikerOnlyChallengesAfterRelease(ForwardPress press, bool held, bool dive)
    {
        var roster = new TeamRecord();
        roster.SetRoster(TeamRecord.Rows - 1, 0, 0);
        var team = new CoachTeam(0, roster, 0, TeamLineup.Default(0, 6), CoachPlan.WithPress(true, press));
        team.Scout(roster, 0, TeamLineup.Default(1, 6));
        _ram[0xF1] = 3;
        Place(2, 745, 195);
        Place(11, 775, 196);
        Holder(0, 675, 196);
        if (!held) _ram[0x492] = 0;
        team.Play(_ram, _humans, _pads);
        Assert.Equal(Right | (dive ? B : 0), _pads[1]);
    }

    [Fact]
    public void StrikerAnticipatesTheKeepersReboundBeforeContact()
    {
        _ram[0xF1] = 3;
        Place(2, 728, 175);
        Place(11, 774, 205);
        Place(12, 743, 196, 24);
        Read(1);
        Place(12, 752, 196, 24);
        Assert.Equal(A | B, Read(1) & (A | B));
    }

    [Fact]
    public void StrikerStaysUpAndTheLastDefenderProtectsTheMiddle()
    {
        Holder(0, 230, 160);
        Place(2, 240, 196);
        Place(8, 201, 188);
        Assert.Equal(Right, Read(1) & 3);
        Assert.Equal(Left, _pads[4] & 3);
    }

    [Fact]
    public void StrikerJumpsWithTheBallThenReleasesBothButtonsToKick()
    {
        _ram[0xF1] = 3;
        Holder(2, 660, 212);
        Assert.Equal(Right | Up | A | B, Read(1));
        Holder(2, 663, 210, 4);
        Assert.Equal(Right, Read(1));
        Holder(2, 670, 208, 29);
        Assert.Equal(B, Read(1));
        Assert.Equal(0, Read(1));
    }

    [Fact]
    public void ForwardReleasesEarlyWhenKeeperClosesTheGap()
    {
        var roster = new TeamRecord();
        roster.SetRoster(TeamRecord.Rows - 1, 0, 0);
        var team = new CoachTeam(0, roster, 0, TeamLineup.Default(0, 6),
            new CoachPlan(158, 4, 104, 18, 0, 70, tactics: 3, window: ShotWindow.KeeperDeep, shotDelay: 9));
        _ram[0xF1] = 3;
        Holder(2, 660, 200, 28);
        Place(11, 775, 196);
        team.Play(_ram, _humans, _pads);
        Assert.Equal(Right, _pads[1]);
        Place(11, 756, 196);
        team.Play(_ram, _humans, _pads);
        Assert.Equal(B, _pads[1]);
    }

    [Theory]
    [InlineData(ShotWindow.KeeperCentral, 768, 202, 650, Right)]
    [InlineData(ShotWindow.KeeperCentral, 768, 218, 650, B)]
    [InlineData(ShotWindow.KeeperSet, 753, 210, 650, Right)]
    [InlineData(ShotWindow.KeeperSet, 746, 210, 650, B)]
    [InlineData(ShotWindow.UnderPressure, 776, 196, 677, Right)]
    [InlineData(ShotWindow.UnderPressure, 776, 196, 650, B)]
    [InlineData(ShotWindow.OutsideBox, 780, 196, 650, B)]
    [InlineData(ShotWindow.Any, 780, 196, 734, B)]
    public void ShotDelayUsesTheCurrentWindow(ShotWindow window, int keeperX, int keeperY, int x, int expected)
    {
        var roster = new TeamRecord();
        roster.SetRoster(TeamRecord.Rows - 1, 0, 0);
        var team = new CoachTeam(0, roster, 0, TeamLineup.Default(0, 6),
            new CoachPlan(158, 4, 104, 18, 0, 70, tactics: 3, window: window, shotDelay: 9));
        _ram[0xF1] = 3;
        Holder(2, x, 196, 28);
        Place(1, 724, 196);
        Place(11, keeperX, keeperY);
        team.Play(_ram, _humans, _pads);
        Assert.Equal(expected, _pads[1]);
    }

    [Fact]
    public void ForwardClosesTheGapInTheAirThenUsesNeutralB()
    {
        var roster = new TeamRecord();
        roster.SetRoster(TeamRecord.Rows - 1, 0, 0);
        var team = new CoachTeam(0, roster, 0, TeamLineup.Default(0, 6),
            new CoachPlan(158, 4, 104, 18, 0, 70, tactics: 3, shotDelay: 7));
        _ram[0xF1] = 3;
        for (int t = 0; t <= 7; t++)
        {
            Holder(2, 662 + 3 * t, 205, 28);
            team.Play(_ram, _humans, _pads);
            Assert.Equal(t < 7 ? Right : B, _pads[1]);
        }
    }

    [Fact]
    public void ShortPassKeepsTheLaneButReleasesA()
    {
        Holder(8, 80, 196);
        Assert.Equal(Right | A, Read(4));
        Assert.Equal(Right, Read(4));
    }

    [Fact]
    public void PassShotKeepsAUntilTheBallLeavesThenCurlsAwayFromKeeper()
    {
        _ram[0xF1] = 3;
        Holder(2, 698, 196);
        Place(11, 774, 210);
        for (int step = 0; step < 7; step++) Assert.Equal(Right | A, Read(1));
        _ram[0x492] = 0;
        Place(12, 704, 196, 8);
        Assert.Equal(Up, Read(1));
    }
}
