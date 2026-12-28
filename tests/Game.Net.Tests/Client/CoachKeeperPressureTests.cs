using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Nes.Oracle;
using static Kunio.Game.Net.Client.PadBot;

namespace Kunio.Game.Net.Tests.Client;

public sealed class CoachKeeperPressureTests
{
    private static readonly CoachPlan Parries = CoachPlan.WithTeamwork(520, 16, 11,
        CoachPlan.Defence.Options | CoachOptions.Parries);

    private sealed class Scene
    {
        private readonly int _side;
        private readonly byte[] _pads = new byte[12], _ram = new byte[ClassicMatch.StateSize];
        private readonly HumanControl _players = new();
        public readonly CoachTeam Team;

        public Scene(int side, bool pressure = true, CoachPlan? plan = null)
        {
            _side = side;
            var record = new TeamRecord();
            record.SetRoster(TeamRecord.Rows - 1, 0, 0);
            var options = CoachOptions.SafeKeeper | (pressure ? CoachOptions.KeeperPressure : CoachOptions.None);
            Team = new CoachTeam(side, record, side, TeamLineup.Default(side, 6), plan ?? CoachPlan.WithTeamwork(520, 16, 11, options));
            _players.SetObject(1, (byte)(10 + side));
            _ram[0x59] = 2;
            _ram[0x5C0] = 4;
            _ram[0xF1] = (byte)(side == 0 ? 0 : 3);
            _ram[0xF2] = 64;
            for (int o = 0; o < 12; o++) Put(o, 350);
            Put(10 + side, 40);
        }

        public void Clock(int half, int seconds)
        {
            _ram[0x559] = (byte)(half - 1);
            _ram[0x5C0] = (byte)(seconds / 10);
            _ram[0x5BF] = (byte)(seconds % 10);
        }

        public void AddDefence()
        {
            _players.SetObject(2, (byte)(8 + _side));
            _players.SetObject(3, (byte)(6 + _side));
        }

        public int DefenderButtons => _pads[1];

        public void Put(int obj, int depth, int y = 196, int z = 0, int pose = 0)
        {
            int x = _side == 0 ? 112 + depth : 912 - depth;
            _ram[0x314 + obj] = (byte)x;
            _ram[0x327 + obj] = (byte)(x >> 8);
            _ram[0x34D + obj] = (byte)y;
            _ram[0x360 + obj] = (byte)(y >> 8);
            _ram[0x386 + obj] = (byte)z;
            _ram[0x74 + obj] = (byte)pose;
        }

        public int Step(int depth, int y = 196, int z = 0, int owner = -1, int pose = 0)
        {
            Put(12, depth, y, z, pose);
            _ram[0x492] = owner >= 0 ? (byte)64 : (byte)0;
            _ram[0x4D6] = (byte)owner;
            Team.Play(_ram, _players, _pads);
            return _pads[0];
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PunchesAFastSuperOnlyWhileTheReturnIsSafe(int side)
    {
        int LastButton(CoachPlan policy, int half = 1, int seconds = 6, int rival = 350, int ally = 350)
        {
            var scene = new Scene(side, plan: policy);
            scene.Clock(half, seconds);
            for (int x = 168; x > 72; x -= 8) scene.Step(x, z: 23, pose: 6);
            Assert.Equal(A | B, scene.Step(72, z: 23, pose: 6));
            scene.Put(10 + side, 40, z: 4);
            Assert.Equal(0, scene.Step(64, z: 23, pose: 6));
            // A runner can still enter the return lane after take-off.
            scene.Put(1 - side, rival);
            scene.Put(side, ally);
            scene.Put(10 + side, 40, z: 8);
            return scene.Step(56, z: 23, pose: 6);
        }
        Assert.Equal(0, LastButton(CoachPlan.Defence));
        Assert.Equal((int)B, LastButton(Parries));
        Assert.Equal(0, LastButton(Parries, rival: 86));
        Assert.Equal(0, LastButton(Parries, rival: 125));
        Assert.Equal((int)B, LastButton(Parries, rival: 125, ally: 86));
        Assert.Equal(0, LastButton(Parries, half: 1, seconds: 5));
        Assert.Equal(0, LastButton(Parries, half: 2, seconds: 5));
    }

    private static void AssertKeeperMove(int expected, params int[] buttons)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x568] = 10;
        for (int step = 0; step < buttons.Length; step++)
        {
            ram[4] = ram[8] = (byte)buttons[step];
            ram[0x479 + 10] = 0xFF;
            ClassicPadRouter.Route(ram, 0, rom);
            if (ram[0x479 + 10] == 0x52) ram[0x486 + 10] = 0x80; // airborne after a jump
        }
        Assert.Equal(expected, ram[0x479 + 10]);
    }

    [SkippableFact]
    public void JumpReleaseAndFreshAirborneBRouteToThePunch()
    {
        var scene = new Scene(0, plan: Parries);
        for (int x = 168; x > 72; x -= 8) scene.Step(x, z: 23, pose: 6);
        int jump = scene.Step(72, z: 23, pose: 6);
        scene.Put(10, 40, z: 4);
        int release = scene.Step(64, z: 23, pose: 6);
        scene.Put(10, 40, z: 8);
        int punch = scene.Step(56, z: 23, pose: 6);
        AssertKeeperMove(0x54, jump, release, punch);
    }

    [Fact]
    public void DeflectsLowFastSupersAndGathersSlowOrSpentBalls()
    {
        int LowSuper(int speed)
        {
            var scene = new Scene(0, plan: Parries);
            scene.Step(64 + speed, z: 6, pose: 6);
            return scene.Step(64, z: 6, pose: 6);
        }
        Assert.Equal((int)B, LowSuper(8));
        Assert.Equal(0, LowSuper(4));
        var spent = new Scene(0, plan: Parries);
        for (int step = 0; step < 18; step++) spent.Step(208 - step * 8, z: 6, pose: step & 3);
        Assert.Equal(0, spent.Step(64, z: 6, pose: 2));
        Assert.True(spent.Team.LooksSpent);
        Assert.Equal(CoachIntent.Gather, spent.Team.Intent(5));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void KeeperSmoothsOnePixelJitterButDropsTheOldLineAfterATurnOrBlindStep(int sign)
    {
        var track = new BallTrack();
        track.Watch(new PitchPoint(120, 196), true);
        track.Watch(new PitchPoint(112, 196 + sign), true);
        track.Watch(new PitchPoint(104, 196 + 3 * sign), true);
        Assert.Equal(196 + 9 * sign, track.CrossingY(4));
        Assert.Equal(196 + 11 * sign, track.At(4).Y);
        track.Watch(new PitchPoint(96, 196 + sign), true);
        Assert.Equal(196 - 7 * sign, track.CrossingY(4));
        track.Watch(new PitchPoint(88, 196), false);
        track.Watch(new PitchPoint(80, 196), true);
        Assert.Equal(196, track.CrossingY(4));
        track.Watch(new PitchPoint(72, 196 + sign), true);
        Assert.Equal(196 + 5 * sign, track.CrossingY(4));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void KeeperMarkRequiresSustainedPressureAwayFromTheBallAndExpires(int side)
    {
        var scene = new Scene(side, plan: CoachPlan.Trained);
        scene.Put(1 - side, 52);
        for (int i = 0; i < 30; i++) scene.Step(170);
        Assert.False(scene.Team.Pinned);
        for (int i = 0; i < 23; i++) scene.Step(450);
        Assert.False(scene.Team.Pinned);
        scene.Step(450);
        Assert.True(scene.Team.Pinned);
        scene.Put(1 - side, 330);
        scene.Step(170);
        Assert.True(scene.Team.Pinned);
        for (int i = 0; i < 1500; i++) scene.Step(450);
        Assert.False(scene.Team.Pinned);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void KeeperBlocksAnAlignedDriveOnFootAndStillJumpsForTheHighShot(int side)
    {
        int Buttons(CoachPlan policy, int height)
        {
            var scene = new Scene(side, plan: policy);
            scene.Step(72, z: height, pose: 6);
            return scene.Step(64, z: height, pose: 6);
        }
        Assert.Equal(A | B, Buttons(CoachPlan.Returns, 20));
        Assert.Equal((int)B, Buttons(CoachPlan.Trained, 20));
        Assert.Equal(A | B, Buttons(CoachPlan.Trained, 23));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 6)]
    public void PrimePrefersTheParryEvenLateAndUnderPressure(int side, int picture)
    {
        var scene = new Scene(side, plan: CoachPlan.Trained);
        scene.Clock(2, 1);
        scene.Put(1 - side, 80);
        for (int x = 120; x > 64; x -= 4) scene.Step(x, z: 6, pose: picture);
        Assert.Equal((int)B, scene.Step(64, z: 6, pose: picture));
        Assert.Equal(CoachIntent.Parry, scene.Team.Intent(5));
    }

    [Theory]
    [InlineData(0, 1, Up)]
    [InlineData(1, -1, Down)]
    public void KeeperShadesAwayFromTheRivalAndOnlyOneDefenderPrepares(int side, int lane, int move)
    {
        var scene = new Scene(side, plan: CoachPlan.Trained);
        scene.AddDefence();
        scene.Put(8 + side, 104, 196 + lane * 27);
        scene.Put(6 + side, 162, 196 - lane * 30);
        scene.Put(1 - side, 130, 196 - lane * 24);
        scene.Step(164, z: 24, pose: 6);
        Assert.Equal(move, scene.Step(154, z: 24, pose: 6) & (Up | Down));
        Assert.Equal(CoachIntent.PrepareReturn, scene.Team.Intent(4));
        Assert.NotEqual(CoachIntent.PrepareReturn, scene.Team.Intent(3));
        scene.Put(8 + side, 104, pose: 0x2D);
        scene.Step(144, z: 24, pose: 6);
        Assert.NotEqual(CoachIntent.PrepareReturn, scene.Team.Intent(4));
        Assert.Equal(CoachIntent.PrepareReturn, scene.Team.Intent(3));
        scene.Step(134, owner: 1 - side);
        Assert.NotEqual(CoachIntent.PrepareReturn, scene.Team.Intent(3));
    }

    [Fact]
    public void AfterContactUseTheVisibleArcAndCancelOnLossOfSight()
    {
        var scene = new Scene(0, plan: CoachPlan.Trained);
        scene.AddDefence();
        scene.Put(8, 92);
        scene.Step(81, z: 21, pose: 6);
        scene.Step(68, z: 21, pose: 6);
        scene.Step(55, z: 21, pose: 6);
        scene.Step(60, z: 26);
        Assert.Equal(CoachIntent.ClearReturn, scene.Team.Intent(4));
        scene.Step(65, z: 30, pose: 0x7F);
        Assert.NotEqual(CoachIntent.ClearReturn, scene.Team.Intent(4));
        Assert.NotEqual(CoachIntent.PrepareReturn, scene.Team.Intent(4));
    }

    [Theory]
    [InlineData(0, Right)]
    [InlineData(1, Left)]
    public void ScreenOffersAnOutletAndTheDefenderPassesOnPickup(int side, int direction)
    {
        var scene = new Scene(side, plan: CoachPlan.Trained);
        scene.AddDefence();
        scene.Put(8 + side, 92);
        scene.Put(6 + side, 186, 134);
        scene.Step(81, z: 21, pose: 6);
        scene.Step(68, z: 21, pose: 6);
        scene.Step(55, z: 21, pose: 6);
        scene.Step(60, z: 26);
        Assert.Equal(CoachIntent.SplitLane, scene.Team.Intent(3));
        scene.Step(92, owner: 8 + side);
        Assert.Equal(CoachIntent.ClearReturn, scene.Team.Intent(4));
        Assert.Equal(direction | Up | A, scene.DefenderButtons);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void KeeperProtectsHisSpaceWithASinglePressAtEitherEnd(int side)
    {
        var scene = new Scene(side);
        scene.Put(1 - side, 56);
        Assert.Equal((int)A, scene.Step(180, owner: side));
        Assert.Equal(CoachIntent.KeeperChallenge, scene.Team.Intent(5));
        Assert.Equal(0, scene.Step(180, owner: side));
        for (int i = 0; i < 10; i++) Assert.Equal(0, scene.Step(180, owner: side) & (A | B));
        var control = new Scene(side, false);
        control.Put(1 - side, 56);
        Assert.Equal(0, control.Step(180, owner: side) & (A | B));
    }

    [SkippableFact]
    public void ButtonAndReleaseRouteToTheGroundedElbow()
    {
        var scene = new Scene(0);
        scene.Put(1, 56);
        AssertKeeperMove(0x22, scene.Step(180, owner: 0), scene.Step(180, owner: 0));
    }

    [SkippableFact]
    public void LowSuperUsesTheGroundedDeflection()
    {
        var scene = new Scene(0, plan: Parries);
        scene.Step(72, z: 6, pose: 6);
        AssertKeeperMove(0x22, scene.Step(64, z: 6, pose: 6), scene.Step(56, z: 6, pose: 6));
    }

    [Fact]
    public void NoAttackOnAnInvisibleOpponentOrOnTheEdgeOfTheArea()
    {
        var scene = new Scene(0);
        scene.Put(1, 56);
        scene.Step(110, owner: 0); // remember the visible opponent before losing sight
        scene.Put(1, 56, pose: 0x7F);
        Assert.Equal(0, scene.Step(180, owner: 0) & (A | B));
        scene.Put(10, 112);
        scene.Put(1, 118);
        Assert.Equal(0, scene.Step(238, owner: 0) & (A | B));
    }

    [Fact]
    public void GoToTheBallInsteadOfFightingTheForward()
    {
        var scene = new Scene(0);
        scene.Put(1, 56);
        scene.Step(72, z: 36);
        Assert.Equal(A | B, scene.Step(64, z: 36));
        Assert.NotEqual(CoachIntent.KeeperChallenge, scene.Team.Intent(5));
    }

    [Theory]
    [InlineData(0, -1, Up)]
    [InlineData(1, 1, Down)]
    public void TakesOneStepTowardsNearPostAndStaysUprightForADiagonalHeader(int side, int flank, int direction)
    {
        // Seed 46000, first shot after the corner. Mirror both axes to
        // check that the decision follows the trajectory on either side.
        var scene = new Scene(side);
        scene.Put(10 + side, 41, 196 + flank * 35);
        scene.Step(115, 196 + flank * 68, 29, owner: 7 - side);
        Assert.Equal(direction, scene.Step(93, 196 + flank * 59, 29));
        Assert.Equal(CoachIntent.Gather, scene.Team.Intent(5));
        foreach (var (depth, distance) in new[] { (85, 56), (77, 51), (69, 47), (61, 43), (53, 39) })
            Assert.Equal(0, scene.Step(depth, 196 + flank * distance, 29));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void EarlierRiseRequiresAPersistentMarkAndAnAlignedLongSuper(int side)
    {
        int Buttons(CoachPlan policy, int pose = 6, int offset = 0, int duration = 24, int first = 176)
        {
            var scene = new Scene(side, plan: policy);
            scene.Put(1 - side, 98);
            for (int i = 0; i < duration; i++) scene.Step(450);
            scene.Put(1 - side, 330);
            for (int x = first; x > 104; x -= 8)
                scene.Step(x, 196 + offset, 23, pose: pose);
            return scene.Step(104, 196 + offset, 23, pose: pose) & (A | B);
        }
        Assert.Equal(A | B, Buttons(CoachPlan.Trained));
        Assert.Equal(0, Buttons(CoachPlan.Field));
        Assert.Equal(0, Buttons(CoachPlan.Trained, duration: 23));
        Assert.Equal(0, Buttons(CoachPlan.Trained, pose: 1));
        Assert.Equal(0, Buttons(CoachPlan.Trained, offset: 20));
        Assert.Equal(0, Buttons(CoachPlan.Trained, first: 136));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void StartsVerticalJumpAtFourStepsOnlyForAnAlignedSuper(int side)
    {
        int Buttons(CoachPlan policy, int pose, int offset, int first = 168)
        {
            var scene = new Scene(side, plan: policy);
            for (int x = first; x > 72; x -= 8)
                scene.Step(x, 196 + offset, 23, pose: pose);
            return scene.Step(72, 196 + offset, 23, pose: pose) & (A | B);
        }
        Assert.Equal(A | B, Buttons(CoachPlan.Trained, 6, 0));
        Assert.Equal(0, Buttons(CoachPlan.Spacing, 6, 0));
        Assert.Equal(0, Buttons(CoachPlan.Trained, 6, 20));
        Assert.Equal(0, Buttons(CoachPlan.Trained, 1, 0));
        Assert.Equal(0, Buttons(CoachPlan.Trained, 6, 0, first: 112));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void StartsRisingEarlierForAVisibleHighSuper(int side)
    {
        var scene = new Scene(side);
        scene.Step(88, z: 38, pose: 6);
        Assert.Equal(A | B, scene.Step(80, z: 38, pose: 6));
        var control = new Scene(side, false);
        control.Step(88, z: 38, pose: 6);
        Assert.Equal(0, control.Step(80, z: 38, pose: 6) & (A | B));
    }
}
