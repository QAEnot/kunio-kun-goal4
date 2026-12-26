using Kunio.Game.Core;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Game.Presentation.Tests;

public sealed class CommentatorTrackTests
{
    private static CommentatorTrack.Cue Cue(string text, int duration) =>
        new(text, "", duration, StadiumSkin.Playback.Loop, []);

    [Fact]
    public void OnlyTheWinningSituationConsumesOneVariantForItsWholeSequence()
    {
        var c = new Commentary();
        c.BindVariants("hud.shot", [new(Cue("A", 1), Cue("A2", 1)), new(Cue("B", 1)), new(Cue("C", 1))]);
        c.BindVariants("pass_shot", [new(Cue("P", 1)), new(Cue("Q", 1))]);
        c.Bind("hud.goal", new(Cue("G", 2)));
        var shot = new MatchFact(MatchAction.Shot, 0);
        var pass = new MatchFact(MatchAction.PassShot, 0);
        void Check(string text, params MatchFact[] facts)
        {
            c.Advance(0, false, facts);
            Assert.Equal(text, c.Current.Line!.First);
            Assert.Equal(text, c.Current.Line!.First);
        }
        Check("G", shot, new MatchFact(MatchAction.Goal, 0));
        Check("G", shot);
        Check("A", shot);
        Check("A2", shot);
        Check("P", pass);
        Check("B", shot);
        Check("Q", pass);
        Check("C", shot);
        Check("A", shot);
    }

    [Fact]
    public void IdleCyclesAtSequenceBoundariesAndResumesWithTheNextVariant()
    {
        var c = new Commentary();
        c.BindVariants("hud.live", [new(Cue("A", 1)), new(Cue("B", 2))]);
        c.Bind("hud.shot", new(Cue("SHOT", 1)));
        foreach (string expected in new[] { "A", "B", "B", "A", "B", "SHOT", "A" })
        {
            c.Advance(0, false, expected == "SHOT" ? [new MatchFact(MatchAction.Shot, 2)] : []);
            Assert.Equal(expected, c.Current.Line!.First);
        }
    }

    [Fact]
    public void SequenceRunsOncePerStepAndYieldsToGoal()
    {
        var c = new Commentary();
        var track = new CommentatorTrack(Cue("ONE", 16), Cue("TWO", 2));
        c.Bind("hud.shot", track);
        c.Advance(0, false, [new MatchFact(MatchAction.Shot, 2)]);
        for (int i = 0; i < 16; i++)
        {
            Assert.Equal(("ONE", i), (c.Current.Line!.First, c.Current.Offset));
            c.Advance(0, false, i == 15 ? [new MatchFact(MatchAction.Shot, 3)] : []);
        }
        Assert.Equal("TWO", c.Current.Line!.First);
        Assert.Equal(2, c.Actor);
        c.Advance(0, false, []);
        Assert.Equal(1, c.Current.Offset);
        c.Advance(0, false, []);
        Assert.False(c.Speaking);
        Assert.Null(c.Track);
        c.Advance(0, false, [new MatchFact(MatchAction.PassShot, 1)]);
        Assert.Same(track, c.Track);
        Assert.Equal("hud.boom", c.Caption);
        c.Advance(0, false, [new MatchFact(MatchAction.Goal, 0)]);
        Assert.Equal("hud.goal", c.Caption);
        Assert.Null(c.Track);
    }

    [Fact]
    public void MoreSpecificBindingsWinAndIdleLoopsAfterInterruptions()
    {
        var c = new Commentary();
        var idle = new CommentatorTrack(Cue("IDLE", 2));
        var shot = new CommentatorTrack(Cue("SHOT", 3));
        var pass = new CommentatorTrack(Cue("PASS", 2));
        c.Bind("hud.live", idle);
        c.Bind("hud.shot", shot);
        c.Bind("pass_shot", pass);
        c.Advance(0, false, [new MatchFact(MatchAction.PassShot, 0)]);
        Assert.Same(pass, c.Track);
        c.Advance(0, false, []);
        c.Advance(0, false, []);
        Assert.Same(idle, c.Track);
        Assert.False(c.Speaking);
        Assert.Equal(0, c.Current.Offset);
        c.Advance(0, false, []);
        Assert.Equal(1, c.Current.Offset);
        c.Advance(0, false, []);
        Assert.Equal(0, c.Current.Offset);
        c.Advance(0, false, [new MatchFact(MatchAction.Shot, 1)]);
        Assert.Same(shot, c.Track);
        c.Advance(1, false, []);
        Assert.Same(idle, c.Track);
    }

    [Fact]
    public void WhistleDoesNotOverwriteTrackAndCarrierChangeStopsIt()
    {
        var c = new Commentary();
        var track = new CommentatorTrack(Cue("A", 10), Cue("B", 12));
        c.Bind("keeper_ball", track);
        for (int i = 0; i < 18; i++) c.Advance(0, false, [], carrier: 10);
        Assert.Same(track, c.Track);
        c.Advance(0, false, [], carrier: 2);
        Assert.Null(c.Track);
        c.Bind("hud.tea", track);
        for (int i = 0; i < 30; i++) c.Advance(0, false, [], whistle: Commentary.Whistle.Interval);
        Assert.Equal("hud.hot", c.Caption);
        Assert.Equal("B", c.Current.Line!.First);
    }

    [Theory]
    [InlineData(256)]
    [InlineData(416)]
    [InlineData(640)]
    public void TwoFullRowsAndPaintedCelsUseOnlyTheBroadcastBox(int width)
    {
        var pixels = Enumerable.Repeat((byte)36, 440).ToArray();
        var cue = new CommentatorTrack.Cue("AAAAAAAA", "BBBBBBBB", 4, StadiumSkin.Playback.Once,
            [(1, pixels), (1, new byte[440])]);
        var hud = new Hud(_ => Enumerable.Repeat((byte)255, 8).ToArray(), new HudLabels());
        hud.BindCommentary("hud.goal", new(cue));
        hud.PlayerName = _ => "NAME";
        var ram = new byte[ClassicMatch.StateSize];
        var state = new ClassicStepState();
        int height = Hud.HeightFor(width), left = (width + Hud.MapWidth) / 2 + 2;
        var canvas = new byte[width * height];
        hud.Advance(ram, [new MatchFact(MatchAction.Goal, 0)]);
        hud.ShowCommentator = false;
        hud.Render(ram, state, canvas, width, 0);
        var baseline = canvas.ToArray();
        hud.ShowCommentator = true;
        hud.Render(ram, state, canvas, width, 0);
        for (int y = 0; y < height; y++)
            Assert.True(canvas.AsSpan(y * width, left).SequenceEqual(baseline.AsSpan(y * width, left)));
        Assert.Equal(width == 256 ? 440 : 1760, canvas.Count(p => p == 35));
        var rendered = canvas.ToArray();
        hud.Render(ram, state, canvas, width, 0);
        Assert.Equal(rendered, canvas);
        hud.Advance(ram, []);
        hud.Render(ram, state, canvas, width, 0);
        Assert.DoesNotContain((byte)35, canvas);
    }
}
