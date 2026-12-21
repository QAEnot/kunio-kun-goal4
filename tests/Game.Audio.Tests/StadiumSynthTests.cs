namespace Kunio.Game.Audio.Tests;

public sealed class StadiumSynthTests
{
    private static double Power(IEnumerable<float> signal) => signal.Average(x => x * x);

    [Fact]
    public void MutedChannelsLeaveExistingMusicAlone()
    {
        var music = Enumerable.Repeat(0.125f, 1600).ToArray();
        var copy = music.ToArray();
        var synth = new StadiumSynth(70, 50, 90);
        synth.React(StadiumSynth.Reaction.Goal);
        synth.Strike();
        synth.Mix(copy, 0);
        Assert.Equal(music, copy);
        synth.SetLevels(0, 0, 0);
        synth.Mix(copy, 100);
        Assert.Equal(music, copy);
        Assert.Throws<ArgumentOutOfRangeException>(() => synth.Mix(copy, 101));
        Assert.Throws<ArgumentOutOfRangeException>(() => synth.SetLevels(10, -1, 0));
    }

    [Fact]
    public void ChantHasPhrasesAndBreaths()
    {
        var synth = new StadiumSynth(0, 100, 0);
        var song = new float[StadiumSynth.Rate * 11];
        synth.Mix(song, 100);
        Assert.True(Power(song[..48000]) > 0.0001);
        Assert.Equal(0, Power(song[336000..432000]));
        Assert.True(Power(song[480000..]) > 0.0001);
    }

    [Fact]
    public void DrumNeedsAStrikeAndDecays()
    {
        var synth = new StadiumSynth(0, 0, 100);
        var pcm = new float[24000];
        synth.Mix(pcm, 100);
        Assert.Equal(0, Power(pcm));
        synth.Strike();
        synth.Mix(pcm, 100);
        Assert.True(Power(pcm[..1200]) > 20 * Power(pcm[6000..7200]));
        Assert.Equal(0, Power(pcm[18000..]));
    }

    [Theory]
    [InlineData(StadiumSynth.Reaction.Shot)]
    [InlineData(StadiumSynth.Reaction.Save)]
    [InlineData(StadiumSynth.Reaction.Post)]
    [InlineData(StadiumSynth.Reaction.Goal)]
    public void DangerSwellsThenReturnsToBackground(StadiumSynth.Reaction reaction)
    {
        var synth = new StadiumSynth(100, 0, 0);
        synth.React(reaction);
        var pcm = new float[4 * StadiumSynth.Rate];
        synth.Mix(pcm, 100);
        double idle = Power(pcm[^24000..]);
        Assert.True(idle > 0.0001);
        Assert.True(Power(pcm[7200..14400]) > idle * 1.8);
        Assert.True(pcm.All(x => x is >= -1 and <= 1));
    }

    [Fact]
    public void GoalTakesPriorityAndGainIsIndependentOfBlockSize()
    {
        var a = new StadiumSynth(80, 60, 70);
        var b = new StadiumSynth(80, 60, 70);
        a.React(StadiumSynth.Reaction.Goal);
        b.React(StadiumSynth.Reaction.Goal);
        a.Strike();
        b.Strike();
        var song = new float[48000];
        var half = new float[song.Length];
        a.Mix(song, 100);
        b.Mix(half.AsSpan(0, 799), 50);
        b.React(StadiumSynth.Reaction.Post);
        b.Mix(half.AsSpan(799), 50);
        Assert.Equal(song.Select(x => x / 2), half);
        var loud = Enumerable.Repeat(1f, 4096).ToArray();
        a.Mix(loud, 100);
        Assert.Contains(1f, loud);
        Assert.True(loud.All(x => x is >= -1 and <= 1));
    }
}
