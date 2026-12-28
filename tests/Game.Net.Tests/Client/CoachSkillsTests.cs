using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Nes.Oracle;
using static Kunio.Game.Net.Client.PadBot;

namespace Kunio.Game.Net.Tests.Client;

public sealed class CoachSkillsTests
{
    private readonly TeamRecord _record = new();
    private readonly byte[] _ram = new byte[ClassicMatch.StateSize], _pads = new byte[12];
    private readonly HumanControl _players = new();
    private int _side;
    private CoachTeam Make(int side = 0, int team = 0, int position = 0, CoachPlan? policy = null)
    {
        _side = side;
        _record.SetRoster(11, 0, 0);
        _players.SetObject(1, (byte)(2 * position + side));
        _ram[0x59] = 2;
        _ram[0x5C0] = 5;
        _ram[0xF2] = 96;
        if (side == 1) _ram[0xF1] = 3;
        for (int o = 0; o < 12; o++) At(o, 228, 166);
        return new CoachTeam(side, _record, team, TeamLineup.Default(side, 6), policy);
    }

    private void At(int o, int depth, int y = 196, int z = 0)
    {
        int x = _side == 0 ? 112 + depth : 912 - depth;
        _ram[0x314 + o] = (byte)x;
        _ram[0x327 + o] = (byte)(x >> 8);
        _ram[0x34D + o] = (byte)y;
        _ram[0x386 + o] = (byte)z;
    }

    private int Step(CoachTeam team, int x, int picture = 0, int owner = -1, int y = 196, int z = 0)
    {
        At(12, x, y, z);
        _ram[0x80] = (byte)picture;
        _ram[0x492] = (byte)(owner >= 0 ? 64 : 0);
        _ram[0x4D6] = (byte)owner;
        team.Play(_ram, _players, _pads);
        return _pads[0];
    }

    [Fact]
    public void ReadsTheAssignedRosterIncludingJapanTwoAndTheVolleyOverride()
    {
        var team = Make(team: Teams.Japan2);
        _record.SetRoster(6, 3, 0x70);
        _record.SetRoster(11, 3, 0x10);
        Assert.True(team.Has(0, Skill.Knee));
        Assert.False(team.Has(0, Skill.Volley));
        Assert.False(team.Has(0, Skill.Spinner));
        Assert.True(team.Has(5, Skill.Spinner));
        _ram[0x5FD] = 4;
        Step(team, 160);
        Assert.True(team.Has(0, Skill.Volley));
        var home = new CoachTeam(0, _record, Teams.Japan1, TeamLineup.Default(0, 6));
        Assert.True(home.Has(2, Skill.Volley));
        Assert.False(home.Has(0, Skill.Knee));
    }

    [Theory]
    [InlineData(0, 4, 8, Right)]
    [InlineData(1, 4, 8, Left)]
    [InlineData(0, 0, 9, Right)]
    [InlineData(1, 0, 9, Left)]
    public void ApproachesThenReleasesNeutralShotForTheAssignedJump(int side, int flags, int delay, int direction)
    {
        var team = Make(side, policy: CoachPlan.Defence); // Prime 12 counted possession steps.
        _record.SetRoster(0, 3, (byte)flags);
        _ram[0xF1] = (byte)(side == 0 ? 2 : 0);
        At(side, 590);
        At(1-side, 624);
        Assert.Equal(A | B, Step(team, 590, owner: side) & (A | B));
        for (int i = 1; i < delay; i++)
        {
            At(side, 590 + 4*i, z: 24);
            Assert.Equal(direction, Step(team, 590 + 4*i, owner: side, z: 24));
            Assert.Equal(CoachIntent.Advance, team.Intent(0));
        }
        Assert.Equal(B, Step(team, 590 + 4*delay, owner: side, z: 28));
        Assert.Equal(CoachIntent.JumpShot, team.Intent(0));
        Assert.Equal(0, Step(team, 594 + 4*delay, owner: side, z: 28) & (A | B));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void PrimeTimesTheShotFromTakeoffAndTheObservedHeight(int side, bool high)
    {
        var team = Make(side);
        _ram[0xF1] = (byte)(side == 0 ? 2 : 0);
        _record.SetRoster(0, 3, high ? (byte)4 : (byte)0);
        At(side, 590);
        At(1-side, 624);
        Assert.Equal(A | B, Step(team, 590, owner: side) & (A | B));
        int[] rise = high ? new[] { 0, 6, 11, 16, 21, 25 } : new[] { 4, 7, 10, 13, 15, 16, 17, 17, 18 };
        for (int i = 0; i < rise.Length; i++)
        {
            At(side, 590 + 2*i, z: rise[i]);
            int pad = Step(team, 590 + 2*i, owner: side, z: rise[i]);
            if (i < rise.Length - 1) Assert.Equal(0, pad & (A | B));
            else Assert.Equal(B, pad);
        }
        Assert.Equal(CoachIntent.JumpShot, team.Intent(0));
    }

    [Theory]
    [InlineData(0, Left)]
    [InlineData(1, Right)]
    public void ForwardTurnsAwayFromKeeperToReachAnUnclaimedBall(int side, int back)
    {
        var team = Make(side, position: 1);
        _ram[0xF1] = (byte)(side == 0 ? 2 : 0);
        At(2 + side, 708);
        At(11 - side, 736);
        Assert.Equal(back, Step(team, 678));
        Assert.Equal(CoachIntent.Collect, team.Intent(1));
        Step(team, 678, owner: 1 - side);
        Assert.NotEqual(CoachIntent.Collect, team.Intent(1));
    }

    [Fact]
    public void KickoffKeepsOneLaneUntilReleaseAndRotatesOnTheNextGoal()
    {
        var team = Make();
        At(0, 388);
        for (int n = 0; n < 3; n++)
        {
            _ram[0x59] = 1;
            _ram[0x5C] = 1;
            int lane = new[] { 0, Up, Down }[n];
            bool passed = false;
            for (int i = 0; i < 10; i++)
            {
                int pad = Step(team, 400, owner: 0);
                Assert.Equal(lane, pad & 15);
                passed |= (pad & A) != 0;
            }
            Assert.True(passed);
            _ram[0x59] = 2;
            _ram[0x5C] = 0;
            Step(team, 400);
        }
    }

    [Theory]
    [InlineData(0, Right)]
    [InlineData(1, Left)]
    public void UsesTheActiveCharactersSuperPowerForTheChoiceOfFinish(int side, int forward)
    {
        int ThirdShot(int power)
        {
            var team = Make(side, team: Teams.Japan2);
            _record.SetSuper(6, 12, (byte)power);
            _ram[0xF1] = (byte)(side == 0 ? 2 : 0);
            int pad = 0;
            for (int n = 0; n < 3; n++)
            {
                At(side, 584);
                At(1-side, 625);
                Assert.Equal(A | B, Step(team, 584, owner: side) & (A | B));
                foreach (int z in new[] { 4, 7, 10, 13, 15, 16, 17, 18 })
                {
                    At(side, 584 + z, z: z);
                    pad = Step(team, 584 + z, owner: side, z: z);
                }
                At(1-side, 720);
                Step(team, 720, owner: 1-side);
            }
            return pad;
        }
        Assert.Equal(forward | B, ThirdShot(15));
        Assert.Equal(B, ThirdShot(30));
    }

    [Fact]
    public void ANewOwnerCancelsTheJumpFinish()
    {
        var team = Make(policy: CoachPlan.WithSkills(CoachOptions.All));
        _ram[0xF1] = 2;
        At(0, 620, z: 25);
        for (int i = 0; i < 9; i++) Step(team, 620, owner: 0, z: 25);
        Assert.Equal(CoachIntent.Advance, team.Intent(0));
        Step(team, 624, owner: 1, z: 25);
        Assert.NotEqual(CoachIntent.JumpShot, team.Intent(0));
    }

    [Fact]
    public void DodgeCompletesItsSecondTapBeforeTheJumpChord()
    {
        var team = Make(position: 1);
        _ram[0xF1] = 2;
        _record.SetRoster(1, 3, 128);
        for (int i = 0; i < 11; i++)
        {
            At(2, 550 + 4*i);
            Step(team, 550 + 4*i, owner: 2);
        }
        At(2, 594);
        At(1, 627, 198);
        Assert.Equal(Right | Up, Step(team, 594, owner: 2));
        Assert.Equal(CoachIntent.Dodge, team.Intent(1));
        At(1, 775);
        Assert.Equal(Right, Step(team, 594, owner: 2));
        Assert.Equal(Right | Up, Step(team, 594, owner: 2));
        Assert.Equal(A | B, Step(team, 594, owner: 2) & (A | B));
        Assert.Equal(CoachIntent.Advance, team.Intent(1));
    }

    [Theory]
    [InlineData(true, CoachIntent.Advance)]
    [InlineData(false, CoachIntent.TestKeeper)]
    public void RepeatedCatchesDoNotRushTheNewJumpFinish(bool trained, CoachIntent expected)
    {
        var team = Make(policy: trained ? CoachPlan.Trained : CoachPlan.Skilled);
        _ram[0xF1] = 3;
        At(11, 780);
        for (int n = 0; n < 2; n++)
        {
            for (int i = 0; i <= 5; i++) Step(team, 700 + 10*i, i%4);
            Step(team, 780, owner: 11);
        }
        At(0, 605, z: 8);
        Step(team, 605, owner: 0, z: 8);
        At(0, 612, z: 28);
        Step(team, 612, owner: 0, z: 28);
        Assert.Equal(expected, team.Intent(0));
    }

    [Theory]
    [InlineData(0, 172, Up)]
    [InlineData(1, 220, Down)]
    public void CoversOnlyTheUnmarkedSideOfAnOrdinaryShot(int side, int y, int button)
    {
        var team = Make(side, position: 4);
        At(8 + side, 98);
        At(10 + side, 26);
        for (int i = 0; i < 4; i++) Step(team, 230 - 10 * i, i, y: y);
        Assert.Equal(button, Step(team, 190, 0, y: y));
        Assert.Equal(CoachIntent.GuardPost, team.Intent(4));
        At(10 + side, 26, y);
        Step(team, 180, 1, y: y);
        Assert.NotEqual(CoachIntent.GuardPost, team.Intent(4));
        At(10 + side, 26);
        Step(team, 170, 28, y: y);
        for (int i = 0; i < 5; i++) Step(team, 160 - 10 * i, i % 4, y: y);
        Assert.NotEqual(CoachIntent.GuardPost, team.Intent(4));
    }

    [Fact]
    public void FlightRequiresContinuousSightAndDropsTheCostEstimateOnAcceleration()
    {
        var flight = new VisualFlight();
        for (int i = 0; i < 18; i++) flight.Watch(i % 4, true, -8);
        Assert.True(flight.Spent);
        flight.Watch(2, true, -13);
        Assert.False(flight.Spent);
        Assert.False(flight.Plain);
        flight.Watch(28, true, -8);
        Assert.True(flight.Special);
        flight.Watch(-1, true, -8);
        Assert.False(flight.Plain);
        flight.Watch(6, true, -8);
        Assert.True(flight.Special);
        flight.Watch(1, false, 0);
        Assert.False(flight.Special);
    }

    [Theory]
    [InlineData(0, Right)]
    [InlineData(1, Left)]
    public void FreshKneeFollowsASlideOnlyAgainstTheSameCarrier(int side, int direction)
    {
        var team = Make(side);
        _record.SetRoster(0, 3, 64);
        At(side, 150);
        At(1-side, 184);
        Assert.Equal(A | direction, Step(team, 184, owner: 1-side));
        Assert.Equal(0, Step(team, 184, owner: 1-side) & (A | B));
        Assert.Equal(0, Step(team, 184, owner: 1-side) & (A | B));
        Assert.Equal(B | direction, Step(team, 184, owner: 1-side));
        Assert.Equal(CoachIntent.Knee, team.Intent(0));
    }

    [Theory]
    [InlineData(true, 1, true)]
    [InlineData(false, 1, false)]
    [InlineData(true, 2, false)]
    public void ChecksCustomMovePermissionAndTheCharacterMask(bool allowed, int mask, bool selected)
    {
        var team = Make();
        _record.SetCustomSkills([new CustomSkill("Challenge", mask, B, Right | Up, false, false,
            [new SkillPhase(3, Right, 3, attack: SkillAttack.Power)], allowBots: allowed)]);
        At(0, 150);
        At(1, 184);
        _ram[0x74] = 0x80;
        int pad = Step(team, 184, owner: 1);
        Assert.Equal(selected, team.Intent(0) == CoachIntent.Custom);
        if (selected) Assert.Equal(Left | Up | B, pad);
    }

    [Fact]
    public void CancelsKneeFollowUpWhenTheCarrierChanges()
    {
        var team = Make();
        _record.SetRoster(0, 3, 64);
        At(0, 150);
        At(1, 184);
        At(3, 184);
        Assert.Equal(A | Right, Step(team, 184, owner: 1));
        Step(team, 184, owner: 1);
        Step(team, 184, owner: 1);
        Assert.NotEqual(B | Right, Step(team, 184, owner: 3));
    }

    // Controlled contacts on dry ground, with no simultaneous player hit.
    // A non-super can cost HP even when power is zero if its timer is active.
    [SkippableTheory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(0, 1, 0, 5)]
    [InlineData(1, 0, 0, 5)]
    [InlineData(1, 1, 1, 7)]
    [InlineData(1, 1, 3, 7)]
    [InlineData(1, 1, 4, 9)]
    public void KeeperCatchCostDependsOnTheFlight(int power, int timer, int subtype, int cost)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        const int keeper = 10;
        _ram[0x459 + keeper] = 1;
        _ram[0x4E4 + keeper] = 100;
        _ram[0x4D6] = 1;
        _ram[0x4F0] = (byte)power;
        _ram[0x4C9] = (byte)timer;
        _ram[0x510] = (byte)subtype;
        ClassicBallContact.Apply(_ram, 12, keeper, rom);
        Assert.Equal(0x0F, _ram[0x465] & 127);
        Assert.Equal(100 - cost, _ram[0x4E4 + keeper]);
    }

    [Theory]
    [InlineData(true, 5, CoachIntent.Parry, false)]
    [InlineData(false, 18, CoachIntent.Gather, false)]
    [InlineData(false, 5, CoachIntent.Parry, false)]
    [InlineData(true, 18, CoachIntent.Parry, true)]
    [InlineData(false, 18, CoachIntent.Parry, true)]
    public void KeeperUsesFlightHistoryAndIgnoresHiddenPower(bool powered, int duration, CoachIntent intent, bool current)
    {
        var team = Make(position: 5, policy: current ? CoachPlan.Trained : CoachPlan.Adaptive);
        At(10, 25);
        _ram[0x4F0] = powered ? (byte)120 : (byte)0;
        _ram[0x4C9] = powered ? (byte)12 : (byte)0;
        _ram[0x4E4 + 10] = powered ? (byte)10 : (byte)120;
        for (int i = 0; i <= duration; i++) Step(team, 48 + (duration-i)*9, i%4, z: 8);
        Assert.Equal(intent, team.Intent(5));
    }

    [Theory]
    [InlineData(true, 1, 604, 196, false)]
    [InlineData(true, 2, 604, 196, true)]
    [InlineData(true, 2, 680, 196, true)]
    [InlineData(true, 2, 680, 210, false)]
    [InlineData(true, 2, 550, 196, false)]
    [InlineData(false, 2, 604, 196, false)]
    public void DriveNeedsRepeatedCatchesCloseRangeAndNoOpenFinish(bool same, int count, int x, int keeperY, bool expected)
    {
        var team = Make();
        _ram[0xF1] = 3;
        var roster = TeamLineup.Default(1, 6);
        team.UpdateOpposition(roster);
        At(11, 780);
        for (int n = 0; n < count; n++)
        {
            for (int i = 0; i <= 5; i++) Step(team, 700 + 10*i, i%4);
            Step(team, 780, owner: 11);
        }
        if (!same) team.UpdateOpposition(new TeamLineup(Formation.F212,
            [0,1,2,3,5,4], roster.Controllers, roster.Captain));
        At(11, 780, keeperY);
        At(0, x, 196, 27);
        Step(team, x, owner: 0, z: 27);
        Assert.Equal(expected, team.Intent(0) == CoachIntent.TestKeeper);
    }
}
