using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using static Kunio.Game.Net.Client.PadBot;

namespace Kunio.Game.Net.Tests.Client;

public sealed class CoachZoneTests
{
    private sealed class Scene
    {
        private readonly byte[] _pads = new byte[12], _ram = new byte[ClassicMatch.StateSize];
        private readonly int _side;
        private readonly HumanControl _players = new();
        public readonly CoachTeam Team;

        public Scene(int side, CoachPlan? plan = null)
        {
            _side = side;
            var roster = new TeamRecord();
            roster.SetRoster(TeamRecord.Rows - 1, 0, 0);
            Team = new CoachTeam(side, roster, side, TeamLineup.Default(side, 6), plan);
            _ram[0x59] = 2;
            _ram[0x5C0] = 5;
            _ram[0xF1] = (byte)(side == 0 ? 0 : 3);
            _ram[0xF2] = 80;
            for (int p = 0; p < 6; p++)
            {
                _players.SetObject(p + 1, (byte)(side + p * 2));
                At(p, 490, 180);
                At(p, 600, 211, true);
            }
            At(5, 28);
        }

        public void At(int p, int depth, int y = 196, bool enemy = false)
        {
            int o = p == 6 ? 12 : 2 * p + (enemy ? 1 - _side : _side);
            int x = _side == 0 ? 112 + depth : 912 - depth;
            _ram[0x314 + o] = (byte)x;
            _ram[0x327 + o] = (byte)(x >> 8);
            _ram[0x34D + o] = (byte)y;
            _ram[0x360 + o] = (byte)(y >> 8);
        }

        public int Step(int p, int depth, int owner = -1, bool restart = false)
        {
            _ram[0x59] = (byte)(restart ? 6 : 2);
            At(6, depth);
            _ram[0x492] = owner >= 0 ? (byte)64 : (byte)0;
            _ram[0x4D6] = (byte)owner;
            Team.Play(_ram, _players, _pads);
            return _pads[p];
        }

        public int Pad(int p) => _pads[p];

        public void FaceOwnGoal(int p) => _ram[0x74 + _side + p * 2] = (byte)(_side == 0 ? 0xD1 : 0x51);

        public void Corner(bool top, bool ours)
        {
            _ram[0x59] = 6;
            _ram[0x5C] = 8;
            _ram[0x4D6] = (byte)((top ? 2 : 4) + (ours ? _side : 1 - _side));
            At(6, ours ? 755 : 45, top ? 49 : 345);
            Team.Play(_ram, _players, _pads);
        }

        public int ReceiveAtWing(bool top)
        {
            _ram[0x59] = 2;
            _ram[0x5C] = 0;
            _ram[0xF1] = (byte)(_side == 0 ? 3 : 0);
            _ram[0xF2] = (byte)(top ? 0 : 160);
            _ram[0x492] = 64;
            _ram[0x4D6] = (byte)_side;
            At(0, 720, top ? 98 : 295);
            At(6, 725, top ? 98 : 295);
            Team.Play(_ram, _players, _pads);
            return _pads[0];
        }
    }

    [Theory]
    [InlineData(0, Right)]
    [InlineData(1, Left)]
    public void DefenderPrefersAShortOpenDiagonalToALongPassUnderPressure(int side, int forward)
    {
        int Release(CoachPlan policy, bool marked)
        {
            var scene = new Scene(side, policy);
            scene.At(4, 82);
            scene.At(3, 151, 129);
            scene.At(1, 251);
            if (marked) scene.At(0, 252, 230, true);
            return scene.Step(4, 82, 8 + side);
        }
        Assert.Equal(forward | A, Release(CoachPlan.Spacing, true));
        Assert.Equal(forward | A | Up, Release(CoachPlan.Trained, true));
        Assert.Equal(forward | A, Release(CoachPlan.Trained, false));
    }

    [Theory]
    [InlineData(0, Left)]
    [InlineData(1, Right)]
    public void MidfielderLeavesAnEasyPickupToTheDefenderButCoversAContestedBall(int side, int back)
    {
        var scene = new Scene(side);
        scene.At(4, 111);
        scene.At(3, 170);
        int safe = scene.Step(3, 116);
        Assert.Equal(CoachIntent.HoldZone, scene.Team.Intent(3));
        Assert.Equal(0, safe & back);
        scene.At(0, 137, enemy: true);
        scene.Step(3, 116);
        Assert.Equal(CoachIntent.SplitLane, scene.Team.Intent(3));
        Assert.NotEqual(0, scene.Pad(3) & (Up | Down));
    }

    [Theory]
    [InlineData(0, Left)]
    [InlineData(1, Right)]
    public void ScreenPressesAnUnsecuredBallThenSeparatesFromTheFirstRunner(int side, int back)
    {
        var scene = new Scene(side);
        scene.At(4, 106);
        scene.At(3, 228);
        scene.At(0, 147, enemy: true);
        Assert.Equal(back, scene.Step(3, 149));
        scene.At(4, 144);
        scene.Step(3, 149);
        Assert.Equal(CoachIntent.SplitLane, scene.Team.Intent(3));
        scene.Step(3, 149); // The second poll can be the release in a running double tap.
        Assert.NotEqual(0, scene.Pad(3) & (Up | Down));
    }

    [Theory]
    [InlineData(0, Right)]
    [InlineData(1, Left)]
    public void OneChallengeAgainstTwoNearbyOpponentsAndAnotherPlayerCovers(int side, int forward)
    {
        var scene = new Scene(side);
        scene.At(4, 105);
        scene.At(3, 164);
        scene.At(0, 135, enemy: true);
        scene.At(1, 138, 200, true);
        int pad = scene.Step(4, 134, 1 - side);
        Assert.Equal(CoachIntent.CrowdChallenge, scene.Team.Intent(4));
        Assert.Equal(forward | B, pad);
        Assert.NotEqual(CoachIntent.CrowdChallenge, scene.Team.Intent(3));
        Assert.Equal(0, scene.Pad(3) & (A | B));
    }

    [Fact]
    public void CentresSeparateWhenTheirRoutesOverlap()
    {
        var scene = new Scene(0);
        scene.At(0, 175);
        scene.At(2, 175);
        scene.At(4, 86);
        scene.Step(0, 89, 8);
        Assert.Equal(Up, scene.Pad(0) & (Up | Down));
        Assert.Equal(Down, scene.Pad(2) & (Up | Down));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void MidfielderChasingTowardsOwnGoalAvoidsDivingIntoTheShot(int side)
    {
        var scene = new Scene(side);
        scene.At(4, 150, 236);
        scene.At(3, 86);
        scene.FaceOwnGoal(3);
        scene.At(2, 80, enemy: true);
        int pad = scene.Step(3, 80, 5 - side);
        Assert.Equal(A, pad & (A | B));
    }

    [Theory]
    [InlineData(0, Right, Left)]
    [InlineData(1, Left, Right)]
    public void OneCentreOpensForTheCornerWithoutPullingTheBackOrScreenForward(int side, int forward, int back)
    {
        foreach (bool top in new[] { false, true })
        {
            var scene = new Scene(side);
            scene.At(0, 605);
            scene.At(3, 464);
            scene.At(4, 326);
            scene.Corner(top, true);
            Assert.Equal(forward | (top ? Up : Down), scene.Pad(0));
            Assert.Equal(back, scene.Pad(3) & 3);
            Assert.Equal(back, scene.Pad(4) & 3);
            Assert.Equal(0, scene.Pad(0) & (A | B));
            Assert.Equal(top ? Down : Up, scene.ReceiveAtWing(top));
        }
        var defending = new Scene(side);
        defending.At(0, 605);
        defending.Corner(false, false);
        Assert.Equal(back | Up, defending.Pad(0));
    }

    [Theory]
    [InlineData(0, Left, Right)]
    [InlineData(1, Right, Left)]
    public void RestartLeavesAnOutletAndADefenderOnOppositeHalves(int side, int back, int forward)
    {
        var scene = new Scene(side);
        scene.At(4, 350);
        scene.At(1, 330);
        scene.Step(4, 748, restart: true);
        Assert.Equal(back, scene.Pad(4) & 3);
        Assert.Equal(forward, scene.Pad(1) & 3);
        scene.Step(1, 35, restart: true);
        Assert.Equal(forward, scene.Pad(1) & 3);
    }
}
