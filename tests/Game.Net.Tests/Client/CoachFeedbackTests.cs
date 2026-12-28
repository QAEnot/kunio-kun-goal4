using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using static Kunio.Game.Net.Client.PadBot;

namespace Kunio.Game.Net.Tests.Client;

public sealed class CoachFeedbackTests
{
    private sealed class Scene
    {
        public readonly byte[] Ram = new byte[ClassicMatch.StateSize], Pads = new byte[12];
        public readonly HumanControl Bots = new();
        public readonly CoachTeam Team;
        private readonly int _side;
        public Scene(int side = 0)
        {
            _side = side;
            var record = new TeamRecord();
            record.SetRoster(TeamRecord.Rows - 1, 0, 0);
            Team = new CoachTeam(side, record, side, TeamLineup.Default(side, 6));
            for (int p = 0; p < 6; p++) Bots.SetObject(p + 1, (byte)(2 * p + side));
            Ram[0x59] = 2;
            Ram[0x5C0] = 5;
            Ram[0xF2] = 64;
            for (int o = 0; o < 12; o++) At(o, 350);
        }

        public void At(int o, int depth)
        {
            int x = _side == 0 ? 112 + depth : 912 - depth;
            Ram[0x314 + o] = (byte)x;
            Ram[0x327 + o] = (byte)(x >> 8);
            Ram[0x34D + o] = 196;
        }

        public void Step(int depth, int owner = -1, bool start = false)
        {
            At(12, depth);
            int camera = Math.Clamp((_side == 0 ? 112 + depth : 912 - depth) - 128, 0, 768);
            Ram[0xF0] = (byte)camera;
            Ram[0xF1] = (byte)(camera >> 8);
            Ram[0x5C] = (byte)(start ? 1 : 0);
            Ram[0x492] = (byte)(owner < 0 ? 0 : 64);
            Ram[0x4D6] = (byte)owner;
            Team.Play(Ram, Bots, Pads);
        }

        public int Start()
        {
            Step(400, _side, true);
            int choice = Team.OpeningChoice;
            for (int i = 0; i < 10; i++) Step(400, _side, true);
            Assert.Equal(choice, Team.OpeningChoice);
            return choice;
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void KeepAScoringStartOnceIncludingAfterATransientKeeperTouch(int side)
    {
        var scene = new Scene(side);
        int start = scene.Start();
        for (byte goals = 1; goals <= 2; goals++)
        {
            scene.Step(718);
            scene.Step(730, 11 - side);
            scene.Step(724);
            scene.Ram[0x52E + side] = goals;
            scene.Step(800);
            scene.Step(400, side ^ 1, true);
            scene.Step(400);
            Assert.Equal(goals == 1, scene.Start() == start);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SeparateAnEarlyInterceptionFromAStoppedFinish(int side)
    {
        var early = new Scene(side);
        var late = new Scene(side);
        int initial = early.Start();
        Assert.Equal(initial, late.Start());
        for (int i = 0; i < 3; i++)
        {
            early.Step(420, 1 - side);
            late.Step(721, 11 - side);
        }
        int next = early.Start();
        Assert.NotEqual(initial, next);
        Assert.NotEqual(next, late.Start());
        early.Team.Break(early.Ram);
        early.Step(400);
        Assert.Equal(initial, early.Start());
    }

    [Theory]
    [InlineData(0, 63, 1, A | B)]
    [InlineData(0, 64, 0, 0)]
    [InlineData(1, 63, 1, A | B)]
    [InlineData(1, 64, 0, 0)]
    public void FirstTouchUsesVisibleSpaceToSkipTheRunUp(int side, int distance, int finish, int buttons)
    {
        var s = new Scene(side);
        Assert.Equal(0, s.Start());
        s.At(2 + side, 412);
        s.At(1 - side, 412 + distance);
        s.Step(412, 2 + side);
        Assert.Equal(distance, s.Team.OpeningPressure);
        Assert.Equal(finish, s.Team.OpeningChoice);
        Assert.Equal(buttons, s.Pads[1] & (A | B));
    }

    [Fact]
    public void AHumanReceiverRetainsControlAndDoesNotTrainTheBotOpening()
    {
        var s = new Scene();
        s.Bots.SetObject(2, HumanControl.None);
        s.Pads[1] = Up | A;
        s.Start();
        s.Step(412, 2);
        Assert.Equal(Up | A, s.Pads[1]);
        Assert.Equal(-1, s.Team.OpeningPressure);
    }

    [Fact]
    public void InvisibleBallCancelsTheRunAndARadarMarkerCannotRestartIt()
    {
        var s = new Scene();
        s.At(0, 510);
        s.At(2, 470);
        s.Step(470, 2);
        Assert.Equal(CoachIntent.SupportRun, s.Team.Intent(0));
        s.Ram[0x80] = 0x7f;
        s.Step(480);
        s.Ram[0x80] = 0;
        s.Step(490);
        Assert.NotEqual(CoachIntent.SupportRun, s.Team.Intent(0));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 2)]
    [InlineData(1, 0)]
    [InlineData(1, 2)]
    public void OneCentreJoinsTheStrikerAndCancelsOnTurnover(int side, int runner)
    {
        var s = new Scene(side);
        s.At(2 * runner + side, 510);
        s.At(2 + side, 470);
        s.Step(470, 2 + side);
        Assert.Equal(CoachIntent.SupportRun, s.Team.Intent(runner));
        Assert.NotEqual(CoachIntent.SupportRun, s.Team.Intent(2 - runner));
        s.Step(478);
        Assert.Equal(CoachIntent.SupportRun, s.Team.Intent(runner));
        s.Step(479, 1 - side);
        Assert.NotEqual(CoachIntent.SupportRun, s.Team.Intent(runner));
        s.Ram[0x559] = 1;
        s.Ram[0x52E + side] = 1;
        s.Step(470, 2 + side);
        Assert.NotEqual(CoachIntent.SupportRun, s.Team.Intent(runner));
    }
}
