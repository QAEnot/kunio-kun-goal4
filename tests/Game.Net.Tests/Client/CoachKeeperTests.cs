using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using static Kunio.Game.Net.Client.PadBot;

namespace Kunio.Game.Net.Tests.Client;

public sealed class CoachKeeperTests
{
    private sealed class Shot
    {
        private readonly CoachTeam _coach;
        private readonly HumanControl _humans = new();
        private readonly byte[] _pads = new byte[12], _ram = new byte[ClassicMatch.StateSize];
        private readonly int _side;

        public Shot(int side = 0, int seconds = 55, int half = 1, KeeperOptions keeping = KeeperOptions.None,
            KeeperRelease distribution = KeeperRelease.Short)
        {
            _side = side;
            var record = new TeamRecord();
            record.SetRoster(TeamRecord.Rows - 1, 0, 0);
            _coach = new CoachTeam(side, record, side, TeamLineup.Default(side, 6),
                new CoachPlan(160, 3, 92, 12, 2, 45, 28, 3, 32, true, 1, keeping: keeping, distribution: distribution));
            _humans.SetObject(3 + side, (byte)(10 + side));
            _ram[0x59] = 2;
            _ram[0x559] = (byte)(half - 1);
            _ram[0x5C0] = (byte)(seconds / 10);
            _ram[0x5BF] = (byte)(seconds % 10);
            _ram[0xF2] = 96;
            if (side == 1) _ram[0xF1] = 3;
        }

        public int Observe(int gap, int height, int y = 196, int keeperHeight = 0, bool visible = true)
        {
            Put(10 + _side, 40, 196, keeperHeight);
            Put(12, 40 + gap, y, height);
            _ram[0x74 + 12] = (byte)(visible ? 0 : 0x7F);
            _coach.Play(_ram, _humans, _pads);
            return _pads[2 + _side];
        }

        public void PlaceOpponent(int depth) => Put(3 - _side, depth, 196, 0);

        public int Possession()
        {
            _ram[0x492] = 0x40;
            _ram[0x4D6] = (byte)(10 + _side);
            return Observe(0, 7);
        }

        private void Put(int obj, int depth, int y, int z)
        {
            int x = _side == 0 ? 112 + depth : 912 - depth;
            _ram[0x314 + obj] = (byte)x;
            _ram[0x327 + obj] = (byte)(x >> 8);
            _ram[0x34D + obj] = (byte)y;
            _ram[0x386 + obj] = (byte)z;
        }
    }

    [Theory]
    [InlineData(0, Left | Up)]
    [InlineData(1, Right | Up)]
    public void LastDefenderCutsOffTheVisibleShotLineFromEitherEnd(int side, int expected)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x59] = 2;
        ram[0xF2] = 96;
        if (side == 1) ram[0xF1] = 3;
        void Set(int obj, int depth, int y)
        {
            int x = side == 0 ? 112 + depth : 912 - depth;
            ram[0x314 + obj] = (byte)x;
            ram[0x327 + obj] = (byte)(x >> 8);
            ram[0x34D + obj] = (byte)y;
        }
        var roster = new TeamRecord();
        roster.SetRoster(TeamRecord.Rows - 1, 0, 0);
        var plan = new CoachPlan(158, 4, 104, 18, 0, 70, tactics: 3, keeping: KeeperOptions.Screen);
        var team = new CoachTeam(side, roster, side, TeamLineup.Default(side, 6), plan);
        var humans = new HumanControl();
        humans.SetObject(1, (byte)(8 + side));
        var pad = new byte[12];
        Set(8 + side, 105, 196);
        Set(12, 179, 205);
        team.Play(ram, humans, pad);
        Set(12, 171, 203);
        team.Play(ram, humans, pad);
        Assert.Equal(expected, pad[0]);
    }

    [Theory]
    [InlineData(0, Right)]
    [InlineData(1, Left)]
    public void KeeperHoldsTheLongPassOnlyWhilePressed(int side, int forward)
    {
        var pressed = new Shot(side, distribution: KeeperRelease.PassShotInTraffic);
        pressed.PlaceOpponent(96);
        Assert.Equal(forward | A, pressed.Possession());
        Assert.Equal(forward | A, pressed.Possession());
        var free = new Shot(side, distribution: KeeperRelease.PassShotInTraffic);
        free.PlaceOpponent(191);
        Assert.Equal(forward | A, free.Possession());
        Assert.Equal(forward, free.Possession());
    }

    [Theory]
    [InlineData(0, KeeperRelease.ClearInTraffic, 80, Right | B)]
    [InlineData(1, KeeperRelease.ClearInTraffic, 80, Left | B)]
    [InlineData(0, KeeperRelease.ClearInTraffic, 172, Right | A)]
    [InlineData(1, KeeperRelease.ClearInTraffic, 172, Left | A)]
    [InlineData(0, KeeperRelease.WideInTraffic, 80, Right | Down | A)]
    [InlineData(1, KeeperRelease.Short, 80, Left | A)]
    public void KeeperDistributesAccordingToTrafficAndEnd(int side, KeeperRelease mode, int depth, int expected)
    {
        var shot = new Shot(side, distribution: mode);
        shot.PlaceOpponent(depth);
        Assert.Equal(expected, shot.Possession());
    }

    [Theory]
    [InlineData(0, KeeperOptions.CatchFast, 12, 190, 0)]
    [InlineData(1, KeeperOptions.CatchFast, 11, 190, B)]
    [InlineData(1, KeeperOptions.CatchInTraffic, 10, 90, 0)]
    [InlineData(0, KeeperOptions.CatchInTraffic, 10, 190, B)]
    [InlineData(0, KeeperOptions.Gather, 10, 190, 0)]
    [InlineData(1, KeeperOptions.Gather | KeeperOptions.JumpLow, 10, 90, A | B)]
    public void KeeperUsesVisiblePaceAndNearbyRunners(int side, KeeperOptions options, int speed, int depth, int expected)
    {
        var shot = new Shot(side, keeping: options);
        shot.PlaceOpponent(depth);
        shot.Observe(24 + speed, 6);
        Assert.Equal(expected, shot.Observe(24, 6) & (A | B));
    }

    [Theory]
    [InlineData(0, true, 0)]
    [InlineData(1, true, 0)]
    [InlineData(0, false, B)]
    public void OnlyAnObservedReturnShotChangesLaterSavesInTraffic(int side, bool visible, int expected)
    {
        var shot = new Shot(side, keeping: KeeperOptions.CatchFast);
        shot.PlaceOpponent(84);
        shot.Observe(37, 17);
        shot.Observe(27, 18);
        shot.Observe(17, 19);
        shot.Observe(18, 26, visible: visible);
        shot.Observe(19, 32, visible: visible);
        shot.Observe(9, 29);
        for (int i = 0; i < 8; i++) shot.Observe(64, 6, visible: false);
        shot.Observe(34, 6);
        Assert.Equal(expected, shot.Observe(24, 6) & (A | B));
    }

    [Theory]
    [InlineData(0, 1, 55, B)]
    [InlineData(1, 2, 55, B)]
    [InlineData(1, 1, 4, 0)]
    [InlineData(0, 2, 0, 0)]
    public void ReleasesJumpThenPunchesUnlessGatheringAtTheEndOfEitherHalf(int side, int half, int seconds, int last)
    {
        var shot = new Shot(side, seconds, half);
        shot.Observe(48, 36);
        Assert.Equal(A | B, shot.Observe(40, 36));
        Assert.Equal(0, shot.Observe(32, 36, keeperHeight: 4));
        Assert.Equal(last, shot.Observe(24, 36, keeperHeight: 9));
    }

    [Fact]
    public void TracksTheNewCourseAndDoesNotPunchAfterTheBallChangesDirectionOrDisappears()
    {
        foreach (bool visible in new[] { true, false })
        {
            var shot = new Shot();
            shot.Observe(48, 36);
            Assert.Equal(A | B, shot.Observe(40, 36));
            shot.Observe(32, 36, keeperHeight: 4);
            Assert.Equal(0, shot.Observe(visible ? 40 : 24, 36, keeperHeight: 9, visible: visible) & (A | B));
        }
    }

    [Theory]
    [InlineData(0, 170, Up)]
    [InlineData(1, 220, Down)]
    public void CoversThePredictedPostThenDivesToThatSide(int side, int y, int direction)
    {
        var shot = new Shot(side);
        shot.Observe(64, 18, y);
        Assert.Equal(direction, shot.Observe(56, 18, y) & (Up | Down));
        for (int gap = 48; gap > 24; gap -= 8) shot.Observe(gap, 18, y);
        Assert.Equal(direction | A | B, shot.Observe(24, 18, y));
    }

    [Theory]
    [InlineData(40, B)]
    [InlineData(3, 0)]
    public void AFlatBallCallsForAGroundSave(int seconds, int expected)
    {
        var shot = new Shot(seconds: seconds);
        shot.Observe(32, 4);
        Assert.Equal(expected, shot.Observe(24, 4));
    }

    [Fact]
    public void SameBallPositionButDifferentHeightAtContactChangesTheSave()
    {
        var falling = new Shot();
        var rising = new Shot();
        falling.Observe(32, 34);
        rising.Observe(32, 24);
        Assert.Equal((int)B, falling.Observe(24, 26));
        Assert.Equal(A | B, rising.Observe(24, 26));
    }
}
