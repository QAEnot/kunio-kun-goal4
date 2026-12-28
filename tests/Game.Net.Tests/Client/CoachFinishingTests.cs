using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Nes.Oracle;
using static Kunio.Game.Net.Client.PadBot;

namespace Kunio.Game.Net.Tests.Client;

public sealed class CoachFinishingTests
{
    private sealed class Scene
    {
        private readonly byte[] _ram = new byte[ClassicMatch.StateSize], _pads = new byte[12];
        private readonly HumanControl _players = new();
        private readonly CoachField _field;
        private readonly int _side;
        private int _step;
        public readonly AttackRead Read = new();
        public readonly CoachTeam Team;

        public Scene(int side, CoachPlan? plan = null, bool trailing = true)
        {
            _side = side;
            _field = new CoachField(side);
            var team = new TeamRecord();
            team.SetRoster(11, 0, 0);
            Team = new CoachTeam(side, team, 0, TeamLineup.Default(side, 6), plan ?? CoachPlan.Trained);
            _ram[0x59] = 2;
            _ram[0x52E + 1 - side] = (byte)(trailing ? 1 : 0);
            _ram[0x5C0] = 4;
            _ram[0xF2] = 64;
            for (int o = 0; o < 12; o++) At(o, 250);
            At(11 - side, 776, 218);
        }

        public void At(int o, int depth, int y = 196)
        {
            int x = _side == 0 ? 112 + depth : 912 - depth;
            _ram[0x314 + o] = (byte)x;
            _ram[0x327 + o] = (byte)(x >> 8);
            _ram[0x34D + o] = (byte)y;
            if (o != 12) return;
            _ram[0xF0] = (byte)(x - 128);
            _ram[0xF1] = (byte)((x - 128) >> 8);
        }

        public int Tick(int owner, int depth = 560, int y = 196, bool hidden = false, int state = 0, int score = 0)
        {
            At(12, depth, y);
            _ram[0x74 + 12] = (byte)(hidden ? 0x7F : 0);
            _ram[0x5C] = (byte)state;
            _ram[0x52E + _side] = (byte)score;
            _ram[0x492] = owner >= 0 ? (byte)64 : (byte)0;
            _ram[0x4D6] = (byte)owner;
            _field.Observe(_ram);
            Read.Observe(_field, _side, ++_step, _field.Live && !_field.Kickoff);
            Team.Play(_ram, _players, _pads);
            return _pads[0];
        }

        public void Lose(int y = 218)
        {
            Tick(_side, y: y);
            Tick(-1);
            for (int i = 0; i < 3; i++) Tick(1 - _side);
        }

        public void KeeperHeight(int z) => _ram[0x386 + 11 - _side] = (byte)z;

        public int Attack(int depth, int score = 0)
        {
            _players.SetObject(1, (byte)_side);
            At(_side, depth);
            At(1 - _side, depth + 61);
            return Tick(_side, depth, score: score);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void CountSettledPossessionOnlyOnceAndAllowARebound(int side)
    {
        var scene = new Scene(side);
        scene.Tick(side);
        scene.Tick(11 - side);
        scene.Tick(11 - side);
        scene.Tick(-1);
        scene.Tick(side);
        Assert.Equal(0, scene.Read.Failures);
        scene.Lose();
        for (int i = 0; i < 8; i++) scene.Tick(1 - side);
        Assert.Equal(1, scene.Read.Failures);
        Assert.False(scene.Read.Adjust);
        scene.Lose(171);
        Assert.True(scene.Read.Adjust);
        Assert.Equal(-1, scene.Read.LastLane);
        scene.Tick(-1, score: 1);
        Assert.False(scene.Read.Adjust);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void IgnoreUnobservedOrInterruptedAttacks(int reason)
    {
        var scene = new Scene(0);
        scene.Tick(0, reason == 0 ? 390 : 560);
        scene.Tick(-1, hidden: reason == 1, state: reason == 2 ? 64 : 0);
        if (reason == 3)
            for (int i = 0; i < 85; i++) scene.Tick(-1);
        for (int i = 0; i < 6; i++) scene.Tick(1);
        Assert.Equal(0, scene.Read.Failures);
    }

    [Fact]
    public void KeepTheNormalAngleAtADrawAndStopTakingRisksAfterAnEqualizer()
    {
        var tied = new Scene(0, trailing: false);
        tied.Lose(171);
        tied.Lose(171);
        Assert.True(tied.Read.Adjust);
        Assert.Equal(Right | Up | A | B, tied.Attack(560));
        Assert.False(tied.Team.ChangedFinish);

        var level = new Scene(0);
        level.Lose(171);
        level.Lose(171);
        Assert.Equal(Right | Up | A | B, level.Attack(560, score: 1));
        Assert.False(level.Read.Adjust);
        Assert.False(level.Team.ChangedFinish);
    }

    [Fact]
    public void OldEvidenceExpires()
    {
        var scene = new Scene(0);
        scene.Lose();
        scene.Lose();
        Assert.True(scene.Read.Adjust);
        for (int i = 0; i < 1201; i++) scene.Tick(-1);
        Assert.Equal(0, scene.Read.Failures);
    }

    [Theory]
    [InlineData(0, Right)]
    [InlineData(1, Left)]
    public void TakeOffBeforeABlockerClosesButKeepTheLowOptionAgainstAnAirborneKeeper(int side, int forward)
    {
        var scene = new Scene(side);
        Assert.Equal(forward | Up | A | B, scene.Attack(680));
        var high = new Scene(side);
        high.KeeperHeight(16);
        Assert.Equal(forward | A, high.Attack(680));
    }

    [Theory]
    [InlineData(0, Right)]
    [InlineData(1, Left)]
    public void ADefenderOnTheNewLaneOverridesThePreviousLosses(int side, int forward)
    {
        var scene = new Scene(side);
        scene.Lose(171);
        scene.Lose(171);
        scene.At(3 - side, 593, 228);
        Assert.Equal(forward | Up | A | B, scene.Attack(560));
    }

    [Theory]
    [InlineData(0, Right)]
    [InlineData(1, Left)]
    public void SwitchTheJumpLaneAfterTwoFailures(int side, int forward)
    {
        var scene = new Scene(side);
        scene.Lose(171);
        scene.Lose(171);
        Assert.Equal(forward | Down | A | B, scene.Attack(560));
        Assert.True(scene.Team.ChangedFinish);
        var control = new Scene(side, CoachPlan.Control);
        control.Lose(171);
        control.Lose(171);
        Assert.Equal(forward | Up | A | B, control.Attack(560));
        Assert.False(control.Team.ChangedFinish);
        var single = new Scene(side);
        single.Lose(171);
        Assert.Equal(forward | Up | A | B, single.Attack(560));
        Assert.False(single.Team.ChangedFinish);
    }
}
