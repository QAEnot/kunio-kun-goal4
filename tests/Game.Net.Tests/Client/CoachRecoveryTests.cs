using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using static Kunio.Game.Net.Client.PadBot;

namespace Kunio.Game.Net.Tests.Client;

public sealed class CoachRecoveryTests
{
    private sealed class Scene
    {
        private readonly byte[] _pads = new byte[12];
        private readonly HumanControl _humans = new();
        private readonly int _side;
        public readonly byte[] Ram = new byte[ClassicMatch.StateSize];
        public readonly CoachTeam Team;

        public Scene(int side = 0, CoachPlan? policy = null)
        {
            _side = side;
            var record = new TeamRecord();
            record.SetRoster(TeamRecord.Rows - 1, 0, 0);
            Team = new CoachTeam(side, record, side, TeamLineup.Default(side, 6), policy);
            _humans.SetObject(1, (byte)side);
            _humans.SetObject(2, (byte)(10 + side));
            Ram[0x59] = 2;
            Ram[0x5C0] = 5;
            Ram[0xF1] = (byte)(side == 0 ? 0 : 3);
            Ram[0xF2] = 96;
            for (int o = 0; o < 12; o++) At(o, 350);
            At(10 + side, 24);
        }

        public void At(int o, int depth, int y = 196, int z = 0, int pose = 0)
        {
            int x = _side == 0 ? 112 + depth : 912 - depth;
            Ram[0x314 + o] = (byte)x;
            Ram[0x327 + o] = (byte)(x >> 8);
            Ram[0x34D + o] = (byte)y;
            Ram[0x360 + o] = (byte)(y >> 8);
            Ram[0x386 + o] = (byte)z;
            Ram[0x74 + o] = (byte)(pose | (_side << 7));
        }

        public int Step(int x, int owner = -1, int y = 196, int z = 0, bool keeper = true)
        {
            At(12, x, y, z);
            Ram[0x492] = owner >= 0 ? (byte)64 : (byte)0;
            Ram[0x4D6] = (byte)owner;
            Team.Play(Ram, _humans, _pads);
            return _pads[keeper ? 1 : 0];
        }
    }

    [Theory]
    [InlineData(0, Right)]
    [InlineData(1, Left)]
    public void CatchInTrafficWaitsThenReleasesFromRest(int side, int forward)
    {
        var scene = new Scene(side);
        int keeper = 10 + side;
        scene.At(1 - side, 56);
        foreach (int pose in new[] { 0x40, 0x17, 0x11 })
        {
            scene.At(keeper, 35, pose: pose);
            for (int i = 0; i < 6; i++) Assert.Equal(0, scene.Step(35, keeper));
        }
        scene.At(keeper, 35, pose: 0x10);
        Assert.Equal(forward | B, scene.Step(35, keeper));
        for (int i = 0; i < 5; i++) Assert.Equal(0, scene.Step(35, keeper));
        Assert.Equal(forward | B, scene.Step(35, keeper));
    }

    [Theory]
    [InlineData(0, 115, Left)]
    [InlineData(1, 132, Right)]
    public void ThreatAtOrBeyondLineTriggersOneInwardJumpThenRelease(int side, int x, int back)
    {
        var scene = new Scene(side);
        int keeper = 10 + side;
        scene.At(keeper, x);
        scene.At(1 - side, x + 24, 202);
        Assert.Equal(back | Up | A | B, scene.Step(x, keeper));
        Assert.Equal(CoachIntent.KeeperEscape, scene.Team.Intent(5));
        scene.At(keeper, x - 5, z: 15);
        for (int i = 0; i < 5; i++) Assert.Equal(0, scene.Step(x, keeper));
        Assert.Equal(B, scene.Step(x, keeper) & (A | B));
        scene.At(keeper, x);
        for (int i = 0; i < 6; i++) Assert.NotEqual(A | B, scene.Step(x, keeper) & (A | B));
    }

    [Theory]
    [InlineData(0, Right)]
    [InlineData(1, Left)]
    public void KeeperRunsToAnUncontestedBallAndRetreatsWhenBeaten(int side, int forward)
    {
        var scene = new Scene(side);
        Assert.Equal(forward, scene.Step(80));
        Assert.Equal(CoachIntent.KeeperSweep, scene.Team.Intent(5));
        Assert.Equal(0, scene.Step(80));
        Assert.Equal(forward, scene.Step(80));
        scene.At(10 + side, 78);
        scene.At(1 - side, 92);
        Assert.Equal(forward ^ 3, scene.Step(94));
        Assert.NotEqual(CoachIntent.KeeperSweep, scene.Team.Intent(5));
        Assert.Equal(0, scene.Step(94));
        Assert.Equal(forward ^ 3, scene.Step(94));
    }

    [Fact]
    public void KeeperLeavesTheBallToACloserBackAndStopsShortOfTheLine()
    {
        var scene = new Scene();
        scene.At(8, 95);
        Assert.Equal(0, scene.Step(90));
        scene.At(8, 350);
        Assert.Equal(0, scene.Step(120));
        Assert.Equal(0, scene.Step(132));
    }

    [Theory]
    [InlineData(0, 260, 232)]
    [InlineData(1, 132, 160)]
    public void WideTrajectoryDoesNotTakeKeeperOverTheSideOfTheBox(int side, int y, int post)
    {
        var scene = new Scene(side);
        scene.Ram[0xF2] = 80;
        scene.At(10 + side, 32, post);
        scene.Step(61, y: y, z: 39);
        Assert.Equal(0, scene.Step(56, y: y, z: 38) & (A | B));
        // A ball that starts curving back towards goal still needs a save.
        Assert.Equal(A | B, scene.Step(51, y: y + (side == 0 ? -4 : 4), z: 37) & (A | B));
    }

    [Theory]
    [InlineData(0, 0x0C)]
    [InlineData(1, 0x22)]
    [InlineData(0, 0x2D)]
    [InlineData(1, 0x2E)]
    public void GroundedPoseStopsDirectionalInputsUntilThePlayerRises(int side, int pose)
    {
        var scene = new Scene(side);
        scene.At(side, 85, pose: pose);
        for (int i = 0; i < 12; i++)
        {
            Assert.Equal(0, scene.Step(168, keeper: false));
            Assert.Equal(CoachIntent.StandUp, scene.Team.Intent(0));
        }
        scene.At(side, 85);
        scene.Step(168, keeper: false);
        Assert.NotEqual(CoachIntent.StandUp, scene.Team.Intent(0));
    }

    [Theory]
    [InlineData(0, Right)]
    [InlineData(1, Left)]
    public void OnlyOneRepeatAgainstAReachableCarrier(int side, int forward)
    {
        var scene = new Scene(side);
        scene.At(side, 80, pose: 0x0C);
        scene.At(1 - side, 101);
        Assert.Equal(forward | B, scene.Step(102, 1 - side, keeper: false));
        Assert.Equal(CoachIntent.RepeatDive, scene.Team.Intent(0));
        scene.At(side, 80, pose: 0x22);
        Assert.Equal(forward, scene.Step(102, 1 - side, keeper: false));
        scene.At(side, 80, pose: 0x0C);
        for (int i = 0; i < 20; i++) Assert.Equal(0, scene.Step(102, 1 - side, keeper: false));
    }

    [Theory]
    [InlineData(0, Right)]
    [InlineData(1, Left)]
    public void NoSecondButtonWhileAForwardPassIsLeavingTheBox(int side, int forward)
    {
        var scene = new Scene(side);
        scene.At(side, 77, pose: 0x05);
        scene.Ram[0x74 + side] ^= 0x80;
        scene.At(1 - side, 105);
        for (int i = 0; i < 8; i++) Assert.Equal(forward, scene.Step(65, side, keeper: false));
        Assert.NotEqual(0, scene.Step(80, side, keeper: false) & (A | B));
    }

    [Theory]
    [InlineData(0, 0x2B, Right)]
    [InlineData(1, 0x0E, Left)]
    public void FaceOutWhileTurningOverABallBehindTheFeet(int side, int pose, int forward)
    {
        var scene = new Scene(side);
        scene.At(side, 168, 208, pose: pose);
        scene.At(1 - side, 155);
        Assert.Equal(forward, scene.Step(155, 1 - side, keeper: false));
        scene.At(1 - side, 181);
        Assert.NotEqual(0, scene.Step(181, 1 - side, keeper: false) & (A | B));
    }

    [Fact]
    public void NoRepeatOnHighEscapingOrFriendlyBall()
    {
        var scene = new Scene();
        scene.At(0, 80, pose: 0x0C);
        Assert.Equal(0, scene.Step(88, z: 28, keeper: false));
        Assert.Equal(0, scene.Step(102, keeper: false));
        Assert.Equal(0, scene.Step(91, 2, keeper: false));
        Assert.Equal(0, scene.Step(91, 11, keeper: false));
        Assert.Equal(CoachIntent.StandUp, scene.Team.Intent(0));
    }

    [Fact]
    public void LastVisibleDiveSurvivesAThrowInButRadarCannotRevealNewPoses()
    {
        var scene = new Scene();
        scene.At(0, 90, z: 8, pose: 0x0C);
        scene.Step(165, keeper: false);
        Assert.NotEqual(CoachIntent.StandUp, scene.Team.Intent(0));
        scene.Ram[0x59] = 6;
        scene.At(0, 660);
        for (int i = 0; i < 70; i++) scene.Step(165, keeper: false);
        scene.Ram[0x59] = 2;
        Assert.Equal(0, scene.Step(165, keeper: false));
        Assert.Equal(CoachIntent.StandUp, scene.Team.Intent(0));
        scene.At(0, 660, pose: 0x0C);
        for (int i = 0; i < 32; i++) scene.Step(165, keeper: false);
        Assert.NotEqual(CoachIntent.StandUp, scene.Team.Intent(0));
    }
}
