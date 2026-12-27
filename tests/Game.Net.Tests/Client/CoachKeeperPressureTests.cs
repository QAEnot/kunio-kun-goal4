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
