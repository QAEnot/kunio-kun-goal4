using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Net.Tests.Client;

public sealed class CoachTeamTests
{
    private static TeamRecord Roster()
    {
        var record = new TeamRecord();
        record.SetRoster(TeamRecord.Rows - 1, 0, 0);
        return record;
    }

    [Fact]
    public void ReplansTheInterceptOnDeflectionAndLosesTheTrackOutOfSight()
    {
        var track = new BallTrack();
        track.Watch(new PitchPoint(300, 180, 34), true);
        track.Watch(new PitchPoint(307, 182, 30), true);
        var target = track.Intercept(new PitchPoint(365, 197), 12, 4).Target;
        Assert.InRange(target.X, 336, 367);
        Assert.True(target.Z <= 20);
        track.Watch(new PitchPoint(302, 180, 25), true);
        Assert.Equal(287, track.At(3).X);
        track.Watch(new PitchPoint(298, 180), false);
        Assert.Equal(0, track.Vx);
        track.Watch(new PitchPoint(241, 130), true);
        Assert.Equal(0, track.Vx);
    }

    [Fact]
    public void KeepsHumanSlotsAndChangesShapeAtHalfTime()
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x52E] = 0x10;
        ram[0x52F] = 9;
        var before = ram.ToArray();
        for (int side = 0; side < 2; side++)
        {
            var start = TeamLineup.Default(side, 6);
            var team = new CoachTeam(side, Roster(), side, start);
            var second = team.Break(ram);
            Assert.Equal(side == 0 ? Formation.F221 : Formation.F122, second.Formation);
            Assert.Equal(start.Controllers.ToArray(), second.Controllers.ToArray());
        }
        Assert.Equal(before, ram);
    }

    [Fact]
    public void ClippedRadarCellsCannotRevealBallHeightOrOffscreenDistance()
    {
        var field = new CoachField(0);
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x333] = 4;
        ram[0x359] = 180;
        ram[0x392] = 36;
        field.Observe(ram);
        var first = field[12];
        Assert.False(field.SeeBall);
        Assert.Equal(0, first.Z);
        ram[0x320] = 90;
        ram[0x392] = 75;
        field.Observe(ram);
        Assert.Equal(first.X, field[12].X);
        Assert.Equal(first.Y, field[12].Y);
        Assert.Equal(0, field[12].Z);
    }

    [Fact]
    public void IgnoresOpponentInputsRngAndInternalVelocity()
    {
        var humans = new HumanControl();
        for (int i = 0; i < 12; i++) humans.SetObject(i + 1, (byte)(11 - i));
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x59] = 2;
        ram[0x320] = 180;
        ram[0x359] = 120;
        var a = new CoachTeam(0, Roster(), 0, TeamLineup.Default(0, 6));
        var b = new CoachTeam(0, Roster(), 0, TeamLineup.Default(0, 6));
        var pads = new byte[12];
        for (int i = 0; i < 40; i++)
        {
            ram[0x320]--;
            var other = ram.ToArray();
            other[0x45] = other[0x46] = 19;
            other.AsSpan(0x3E8, 84).Fill(127);
            other.AsSpan(4, 8).Fill(255);
            var copy = Enumerable.Repeat((byte)255, 12).ToArray();
            a.Play(ram, humans, pads);
            b.Play(other, humans, copy);
            for (int h = 0; h < 12; h++)
            {
                if (h % 2 == 0) Assert.Equal(255, copy[h]);
                else Assert.Equal(pads[h], copy[h]);
            }
        }
    }

    [SkippableTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TwelvePadsFinishEvenWhenPlayersCrowdACorner(bool roles)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var records = MatchStarter.Records(new MatchConfig(6, 6, team0: 10, team1: 4), rom);
        var config = new MatchConfig(6, 6, team0: 10, team1: 4, overtime: false, penalties: false, goalReplays: false,
            lineup0: CoachLineup.Pick(records[0], 10, 0, 0), lineup1: CoachLineup.Pick(records[1], 4, 1, 0));
        var start = MatchStarter.Start(config, rom, 10005, records);
        var rules = new MatchRules(config, holdsBreaks: true);
        var match = start.Match(rom, rules);
        var replay = start.Match(rom, rules);
        match.ViewRule = replay.ViewRule = config.ViewRule;
        var a = new CoachTeam(0, records[0], 10, config.Lineup(0), roles ? CoachPlan.Trained : new CoachPlan(320, 3, 92, 12, 2, 45, 28, 3, 32));
        var b = new CoachTeam(1, records[1], 4, config.Lineup(1), roles ? CoachPlan.Trained : new CoachPlan(580, 4, 128, 18, 2, 70, 24, 5, 28, true));
        a.Scout(records[1], 4, config.Lineup(1));
        b.Scout(records[0], 10, config.Lineup(0));
        var pads = new byte[12];
        var seen = new byte[12];
        var snapshot = new byte[ClassicMatch.MaxSnapshotSize];
        int breaks = 0, setPiece = 0;
        while (!match.Over && match.Steps < 34000)
        {
            if (match.HalfBreak)
            {
                breaks++;
                var left = a.Break(match.Ram);
                var right = b.Break(match.Ram);
                void Apply(Span<byte> ram)
                {
                    MatchRules.WriteLineup(ram, 0, left, Teams.FirstCharacter(10));
                    MatchRules.WriteLineup(ram, 1, right, Teams.FirstCharacter(4));
                }
                match.EndBreak(Apply);
                replay.EndBreak(Apply);
            }
            match.Ram.CopyTo(snapshot);
            a.Play(match.Ram, match.Humans!, pads);
            b.Play(match.Ram, match.Humans!, pads);
            Assert.True(match.Ram.SequenceEqual(snapshot.AsSpan(0, ClassicMatch.StateSize)));
            for (int h = 0; h < pads.Length; h++)
            {
                int pad = pads[h];
                Assert.True((pad & 0x30) == 0 && (pad & 3) != 3 && (pad & 12) != 12);
                seen[h] |= pads[h];
            }
            match.Step(pads);
            replay.Step(pads);
            setPiece = match.Ram[0x59] == 6 ? setPiece + 1 : 0;
            Assert.True(setPiece < 600);
        }
        Assert.True(match.Over);
        Assert.Equal(1, breaks);
        Assert.All(seen, value => Assert.NotEqual(0, value));
        Assert.Equal(match.SaveState(), replay.SaveState());
    }
}
