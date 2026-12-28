using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Nes.Oracle;
using static Kunio.Game.Net.Client.PadBot;

namespace Kunio.Game.Net.Tests.Client;

public sealed class CoachTeamworkTests
{
    private readonly byte[] _ram = new byte[ClassicMatch.StateSize], _pads = new byte[12];
    private readonly HumanControl _players = new();
    private int _side;

    private CoachTeam Make(int side = 0, int shooter = 0, CoachPlan? plan = null)
    {
        _side = side;
        var record = new TeamRecord();
        record.SetRoster(11, 0, 0);
        for (int p = 0; p < 3; p++) _players.SetObject(p + 1, (byte)(2 * p + side));
        _ram[0x59] = 2;
        _ram[0x5C0] = 5;
        _ram[0xF1] = (byte)(side == 0 ? 3 : 0);
        _ram[0xF2] = 64;
        for (int o = 0; o < 12; o++) At(o, 255);
        At(shooter * 2 + side, 640);
        At((2 - shooter) * 2 + side, 712);
        At(2 + side, 745);
        At(11 - side, 760);
        return new CoachTeam(side, record, 0, TeamLineup.Default(side, 6), plan ?? CoachPlan.Trained);
    }

    private void At(int o, int depth, int z = 0)
    {
        int x = _side == 0 ? 112 + depth : 912 - depth;
        _ram[0x314 + o] = (byte)x;
        _ram[0x327 + o] = (byte)(x >> 8);
        _ram[0x34D + o] = 196;
        _ram[0x386 + o] = (byte)z;
    }

    private void Step(CoachTeam team, int x, int owner = -1, int z = 0)
    {
        At(12, x, z);
        _ram[0x492] = (byte)(owner >= 0 ? 64 : 0);
        _ram[0x4D6] = (byte)owner;
        team.Play(_ram, _players, _pads);
    }

    [Theory]
    [InlineData(0, Right, 174, Down)]
    [InlineData(1, Left, 218, Up)]
    public void JumpUnderPressureUsesTheLessCrowdedSide(int side, int forward, int defenderY, int lane)
    {
        var team = Make(side);
        _ram[0xF0] = 128;
        _ram[0xF1] = 1;
        At(side, 308);
        At(1 - side, 324);
        _ram[0x34D + 1 - side] = (byte)defenderY;
        Step(team, 308, side);
        Assert.Equal(forward | lane | A | B, _pads[0]);
    }

    [Theory]
    [InlineData(0, Right, 174, Down)]
    [InlineData(1, Left, 218, Up)]
    public void JumpFromTheMiddleAvoidsTheDefenderOnTheInside(int side, int forward, int defenderY, int lane)
    {
        var team = Make(side);
        At(side, 530);
        At(1 - side, 563);
        _ram[0x34D + side] = (byte)(defenderY < 196 ? 204 : 188);
        _ram[0x34D + 1 - side] = (byte)defenderY;
        Step(team, 530, side);
        Assert.Equal(forward | lane | A | B, _pads[0]);
    }

    [Theory]
    [InlineData(0, Right)]
    [InlineData(1, Left)]
    public void LastDefenderOnlyUsesTheEscapeInACloseTrap(int side, int forward)
    {
        int Buttons(CoachPlan policy, int second)
        {
            var team = Make(side, plan: policy);
            _players.SetObject(4, (byte)(8 + side));
            int camera = (side == 0 ? 272 : 752) - 128;
            _ram[0xF0] = (byte)camera;
            _ram[0xF1] = (byte)(camera >> 8);
            At(8 + side, 160);
            At(1 - side, 174);
            _ram[0x34D + 1 - side] = 175;
            At(3 - side, 160 + second);
            _ram[0x34D + 3 - side] = 180;
            Step(team, 160, 8 + side);
            return _pads[3];
        }
        Assert.Equal(forward | Down | A | B, Buttons(CoachPlan.Trained, 36));
        Assert.Equal(Buttons(CoachPlan.Field, 65), Buttons(CoachPlan.Trained, 65));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void UseAFreeLateralOutletOnlyIfTheNearestReceiverIsSafe(int side)
    {
        int Buttons(bool blocked)
        {
            var team = Make(side);
            _ram[0xF0] = 128;
            _ram[0xF1] = 1;
            At(side, 310);
            At(2 + side, 288);
            At(4 + side, 310);
            _ram[0x34D + 4 + side] = 120;
            At(1 - side, 357);
            At(3 - side, 371);
            if (blocked)
            {
                At(8 + side, 287);
                _ram[0x34D + 8 + side] = 145;
            }
            Step(team, 310, side);
            return _pads[0];
        }
        Assert.Equal(Up | A, Buttons(false));
        Assert.NotEqual(Up | A, Buttons(true));
    }

    [Theory]
    [InlineData(0, Right)]
    [InlineData(1, Left)]
    public void ShootLowWithHeldPassWhenTheKeeperIsAlreadyAirborne(int side, int forward)
    {
        var team = Make(side);
        At(side, 700);
        At(11 - side, 763, 18);
        Step(team, 700, side);
        Assert.Equal(forward | A, _pads[0]);
        Step(team, 700, side);
        Assert.Equal(forward | A, _pads[0]);
    }

    [Theory]
    [InlineData(0, Left)]
    [InlineData(1, Right)]
    public void NearestStrikerTurnsToContestTheOutletInsteadOfLeavingItForTheCentres(int side, int back)
    {
        var team = Make(side);
        At(side, 395);
        At(4 + side, 342);
        At(2 + side, 673);
        At(1 - side, 622);
        Step(team, 622, 1 - side);
        Assert.Equal(back, _pads[1] & 3);
    }

    [Theory]
    [InlineData(0, Left)]
    [InlineData(1, Right)]
    public void StrikerOpensADiagonalBeforeTheAttackReachesTheBox(int side, int back)
    {
        int StrikerPad(CoachPlan policy)
        {
            var team = Make(side, plan: policy);
            _ram[0xF0] = 128;
            _ram[0xF1] = 1;
            At(side, 340);
            At(2 + side, 650);
            At(4 + side, 480);
            Step(team, 340, side);
            return _pads[1];
        }
        Assert.Equal(back ^ 3, StrikerPad(CoachPlan.Returns) & 3);
        Assert.Equal(back | Up, StrikerPad(CoachPlan.Trained));
    }

    [Theory]
    [InlineData(0, 0, Right)]
    [InlineData(0, 2, Right)]
    [InlineData(1, 0, Left)]
    [InlineData(1, 2, Left)]
    public void EitherCentreCanLeadAndTheStrikerWaitsForVisibleFlight(int side, int shooter, int forward)
    {
        var team = Make(side, shooter);
        Step(team, 640, 2 * shooter + side);
        Assert.Equal(CoachIntent.SupportRun, team.Intent(2 - shooter));
        Assert.Equal(CoachIntent.DrawKeeper, team.Intent(1));
        Assert.Equal(0, _pads[1] & (A | B));
        Step(team, 645);
        Assert.Equal(CoachIntent.DrawKeeper, team.Intent(1));
        Step(team, 655);
        Assert.Equal(CoachIntent.TimedDive, team.Intent(1));
        Assert.Equal(forward | B, _pads[1]);
        Step(team, 665);
        Assert.NotEqual(CoachIntent.TimedDive, team.Intent(1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void CancelOnInterceptionLostSightStoppageOrRestart(int reason)
    {
        var team = Make();
        Step(team, 640, 0);
        Assert.Equal(CoachIntent.SupportRun, team.Intent(2));
        if (reason == 1) _ram[0x80] = 0x7f;
        if (reason == 2) _ram[0x59] = 1;
        if (reason == 3) _ram[0x5C] = 0x40;
        Step(team, 650, reason == 0 ? 1 : -1);
        _ram[0x80] = _ram[0x5C] = 0;
        _ram[0x59] = 2;
        Step(team, 660);
        Step(team, 670);
        Assert.NotEqual(CoachIntent.TimedDive, team.Intent(1));
        Assert.NotEqual(CoachIntent.SupportRun, team.Intent(2));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void WaitForVisibleParryAndAbandonASettledCatch(int holds, bool expectVolley)
    {
        var team = Make();
        Step(team, 640, 0);
        for (int x = 650; x <= 730; x += 10) Step(team, x, z: 20);
        for (int i = 0; i < holds; i++)
        {
            Step(team, 740, 11, 20);
            Assert.Equal(0, _pads[2] & (A | B));
        }
        bool jumped = false, struck = false;
        for (int i = 1; i <= 30; i++)
        {
            At(4, 712, jumped ? 24 : 0);
            Step(team, 740 - i, z: 20 + 8 * i - i * i / 4);
            if (team.Intent(2) == CoachIntent.ReturnJump)
            {
                Assert.Equal(A | B, _pads[2] & (A | B));
                jumped = true;
            }
            if (team.Intent(2) == CoachIntent.ReturnStrike)
            {
                Assert.True(jumped);
                Assert.Equal(B, _pads[2] & (A | B));
                struck = true;
            }
        }
        Assert.Equal(expectVolley, jumped);
        Assert.Equal(expectVolley, struck);
    }

    [Fact]
    public void RelinquishTheRunWhenThePartnerReceivesTheBall()
    {
        var team = Make();
        Step(team, 640, 0);
        Assert.Equal(CoachIntent.SupportRun, team.Intent(2));
        Step(team, 712, 4);
        Assert.NotEqual(CoachIntent.SupportRun, team.Intent(2));
        Assert.Equal(CoachIntent.SupportRun, team.Intent(0));
        team.Break(_ram);
        Step(team, 720);
        Step(team, 730);
        Assert.NotEqual(CoachIntent.SupportRun, team.Intent(0));
        Assert.NotEqual(CoachIntent.TimedDive, team.Intent(1));
    }

    [Theory]
    [InlineData(0, 0, 410, true)]
    [InlineData(1, 0, 410, false)]
    [InlineData(0, 1, 410, true)]
    [InlineData(1, 0, 610, true)]
    [InlineData(0, 1, 275, false)]
    public void KeepACentreBackWhenProtectingALead(int own, int rival, int depth, bool run)
    {
        var team = Make();
        _ram[0x559] = 1;
        _ram[0x52E] = (byte)own;
        _ram[0x52F] = (byte)rival;
        At(4, depth);
        Step(team, 640, 0);
        Assert.Equal(run, team.Intent(2) == CoachIntent.SupportRun);
    }

    [Fact]
    public void PriorPolicyLeavesAssignmentsOff()
    {
        var team = Make(plan: CoachPlan.Combinations);
        Step(team, 640, 0);
        Assert.NotEqual(CoachIntent.SupportRun, team.Intent(2));
        Step(team, 650);
        Assert.NotEqual(CoachIntent.TimedDive, team.Intent(1));
    }
}
