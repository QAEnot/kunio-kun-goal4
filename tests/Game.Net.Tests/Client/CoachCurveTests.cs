using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using static Kunio.Game.Net.Client.PadBot;

namespace Kunio.Game.Net.Tests.Client;

public sealed class CoachCurveTests
{
    [Fact]
    public void RepeatedInterceptionsAffectOnlyOneLaneAndFadeAfterSuccessOrTime()
    {
        var lanes = new PassLanes();
        lanes.Observe(250, -1, 1, true);
        Assert.True(lanes.RecentlyCut(266, -1, 2));
        Assert.False(lanes.RecentlyCut(266, 1, 2));
        Assert.False(lanes.RecentlyCut(80, -1, 2));
        Assert.False(lanes.RecentlyCut(266, -1, 251));
        int first = lanes.Penalty(250, -1, 2);
        Assert.True(first > 0);
        lanes.Observe(280, -1, 30, true);
        Assert.True(lanes.Penalty(310, -1, 32) > first);
        Assert.Equal(0, lanes.Penalty(310, 0, 32));
        Assert.Equal(0, lanes.Penalty(650, -1, 32));
        lanes.Observe(310, -1, 70, false);
        Assert.False(lanes.RecentlyCut(310, -1, 71));
        Assert.Equal(first, lanes.Penalty(320, -1, 71));
        Assert.Equal(0, lanes.Penalty(320, -1, 671));
        lanes.Observe(320, -1, 720, true);
        lanes.Clear();
        Assert.Equal(0, lanes.Penalty(320, -1, 721));
    }

    [Theory]
    [InlineData(0, 174, -1)]
    [InlineData(-3, 174, 0)]
    [InlineData(-5, 174, 1)]
    [InlineData(0, 218, 1)]
    [InlineData(3, 218, 0)]
    [InlineData(5, 218, -1)]
    public void CorrectsOvershootAndStopsSteeringOnceOnCourse(int twiceVy, int target, int side)
    {
        Assert.Equal(side, CoachTeam.CurveDirection(196, twiceVy, 96, 6, target, false));
        Assert.Equal(side, CoachTeam.CurveDirection(196, twiceVy, 96, 6, target, true));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public void AdjustsShortPassBeforeContactOrFinishesOnReceipt(int side, bool blocked)
    {
        var ram = new byte[ClassicMatch.StateSize];
        var pads = new byte[12];
        var humans = new HumanControl();
        var roster = new TeamRecord();
        roster.SetRoster(TeamRecord.Rows - 1, 0, 0);
        var plan = new CoachPlan(158, 4, 104, 18, 0, 70, tactics: 1, options: CoachOptions.Curves);
        var team = new CoachTeam(side, roster, 0, TeamLineup.Default(side, 6), plan);
        int forward = side == 0 ? Right : Left;
        int camera = side == 0 ? 640 : 96;
        ram[0x59] = 2;
        ram[0xF0] = (byte)camera;
        ram[0xF1] = (byte)(camera >> 8);
        ram[0xF2] = 96;
        void Place(int obj, int depth, int y)
        {
            int x = side == 0 ? depth + 112 : 912 - depth;
            ram[0x314 + obj] = (byte)x;
            ram[0x327 + obj] = (byte)(x >> 8);
            ram[0x34D + obj] = (byte)y;
        }
        int Read(int p)
        {
            team.Play(ram, humans, pads);
            return pads[p];
        }
        for (int p = 0; p < 6; p++)
        {
            humans.SetObject(p + 1, (byte)(side + 2 * p));
            Place(side + 2 * p, 450, 196);
            Place(1 - side + 2 * p, 420, 196);
        }
        Place(11 - side, 780, 196);
        Place(side, 635, 130);
        Place(side + 2, 700, 215);
        Place(side + 8, 530, 196);
        Place(12, 530, 196);
        ram[0x492] = 64;
        ram[0x4D6] = (byte)(side + 8);
        Assert.Equal(forward | A, Read(4));

        if (blocked) Place(1 - side, 700, 215);
        Assert.Equal(blocked ? forward | Up : forward, Read(4));
        if (blocked) return;

        ram[0x492] = 0;
        for (int x = 540; x < 700; x += 10)
        {
            Place(12, x, 196 + (x - 530) / 9);
            Read(4);
        }
        ram[0x492] = 64;
        ram[0x4D6] = (byte)(side + 2);
        Place(12, 700, 215);
        Assert.Equal(forward | A, Read(1));
        Assert.Equal(forward | A, Read(1));
    }
}
