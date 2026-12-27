using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using static Kunio.Game.Net.Client.PadBot;

namespace Kunio.Game.Net.Tests.Client;

public sealed class CoachReboundTests
{
    private static readonly PitchPoint Keeper = new(775, 196);

    [Fact]
    public void ReversalOnAVisibleSaveForecastsTheDescendingArc()
    {
        var track = new ReboundTrack();
        track.Read(new PitchPoint(745, 192, 28), true, Keeper);
        track.Read(new PitchPoint(755, 192, 29), true, Keeper);
        track.Read(new PitchPoint(765, 192, 30), true, Keeper);
        Assert.False(track.Active);
        track.Read(new PitchPoint(763, 191, 37), true, Keeper);
        Assert.True(track.Active);
        for (int i = 1; i <= 20; i++)
            track.Read(new PitchPoint(763 - 2 * i, 191 - i, 37 + 7 * i - i * i / 4), true, Keeper);
        Assert.InRange(track.Arrival, 7, 9);
        Assert.InRange(track.Target.X, 705, 709);
        Assert.InRange(track.Target.Y, 162, 164);
        track.Read(new PitchPoint(721, 170, 0), false, Keeper);
        Assert.False(track.Active);
        track.Read(new PitchPoint(719, 169, 70), true, Keeper);
        Assert.False(track.Active);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(210, 8)]
    public void AnOrdinaryTurnOrABounceFarFromGoalIsNotAKeeperRebound(int shift, int rise)
    {
        var tracker = new ReboundTrack();
        tracker.Read(new PitchPoint(735 - shift, 195, 10), true, Keeper);
        tracker.Read(new PitchPoint(745 - shift, 195, 10), true, Keeper);
        tracker.Read(new PitchPoint(744 - shift, 195, 10 + rise), true, Keeper);
        Assert.False(tracker.Active);
    }

    [Theory]
    [InlineData(0, 0, 10, true)]
    [InlineData(1, 2, 12, true)]
    [InlineData(0, 2, 12, false)]
    [InlineData(1, 0, 10, false)]
    public void OneNearbyCentreChallengesForAVisibleParry(int side, int nearest, int lead, bool visible)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x59] = 2;
        ram[0xF2] = 96;
        if (side == 1) ram[0xF1] = 3;
        void Set(int obj, int depth, int z)
        {
            int x = side == 0 ? 112 + depth : 912 - depth;
            ram[0x314 + obj] = (byte)x;
            ram[0x327 + obj] = (byte)(x >> 8);
            ram[0x34D + obj] = 196;
            ram[0x386 + obj] = (byte)z;
        }
        var roster = new TeamRecord();
        roster.SetRoster(TeamRecord.Rows - 1, 0, 0);
        var plan = new CoachPlan(158, 4, 104, 18, 0, 70, tactics: 3, airLead: lead);
        var team = new CoachTeam(side, roster, side, TeamLineup.Default(side, 6), plan);
        var humans = new HumanControl();
        foreach (int p in new[] { 0, 2 })
        {
            Set(side + 2 * p, p == nearest ? 89 : 112, 0);
            humans.SetObject(p + 1, (byte)(side + 2 * p));
        }
        Set(side + 10, 25, 0);
        var input = new byte[12];
        void Read(int x, int z)
        {
            Set(12, x, z);
            team.Play(ram, humans, input);
        }
        Read(56, 27);
        Read(46, 28);
        Read(36, 29);
        int jump = -1;
        for (int t = 0; t <= 24; t++)
        {
            if (!visible && t == 5) ram[0x74 + 12] = 0x7F;
            Read(38 + 2 * t, 36 + 7 * t - t * t / 4);
            Assert.Equal(0, input[2 - nearest] & (A | B));
            if ((input[nearest] & (A | B)) == (A | B)) { jump = t; break; }
        }
        if (visible) Assert.InRange(jump, 24 - lead, 31 - lead);
        else Assert.Equal(-1, jump);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void DefenderJumpsForADescendingDeflectionOnEitherSide(int side)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x59] = 2;
        ram[0xF2] = 96;
        if (side == 1) ram[0xF1] = 3;
        void Set(int obj, int depth, int z)
        {
            int x = side == 0 ? 112 + depth : 912 - depth;
            ram[0x314 + obj] = (byte)x;
            ram[0x327 + obj] = (byte)(x >> 8);
            ram[0x34D + obj] = 196;
            ram[0x386 + obj] = (byte)z;
        }
        var roster = new TeamRecord();
        roster.SetRoster(TeamRecord.Rows - 1, 0, 0);
        var plan = new CoachPlan(158, 4, 104, 18, 1, 70, 24, 5, 36, true, 3,
            FinishOptions.ReadRebound | FinishOptions.CoverRebound);
        var coach = new CoachTeam(side, roster, side, TeamLineup.Default(side, 6), plan);
        Set(10 + side, 25, 0);
        Set(8 + side, 98, 0);
        var humans = new HumanControl();
        humans.SetObject(1, (byte)(8 + side));
        var input = new byte[12];
        int Read(int depth, int z)
        {
            Set(12, depth, z);
            coach.Play(ram, humans, input);
            return input[0] & (A | B);
        }
        Read(56, 27);
        Read(46, 28);
        Read(36, 29);
        int start = -1;
        for (int t = 0; t <= 25; t++)
            if (Read(38 + 2 * t, 36 + 7 * t - t * t / 4) == (A | B)) { start = t; break; }
        Assert.InRange(start, 15, 23);
    }
}
