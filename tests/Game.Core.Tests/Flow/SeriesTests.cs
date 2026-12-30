using Kunio.Game.Core.Flow;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class SeriesTests
{
    private static int[] Bans(Series s) => Enumerable.Range(0, MatchConfig.TeamCount).Where(s.IsBanned).ToArray();

    private static void Play(Series s, int a, int b, int winner)
    {
        s.SetPick(0, a);
        s.SetPick(1, b);
        s.FinishGame(winner);
    }

    [Theory]
    [InlineData(Series.DefaultHostInterval, "00110011")]
    [InlineData(0, "00000000")]
    [InlineData(1, "01010101")]
    [InlineData(3, "00011100")]
    public void HostingCountsFinishedGamesIncludingDraws(int interval, string hosts)
    {
        var series = new Series(17);
        for (int i = 0; i < hosts.Length; i++)
        {
            series.SetWins(1, 5);
            series.SetUsed(0, 3, true);
            int next = hosts[i] - '0';
            Assert.Equal(next, Series.HostForNextGame(series.Games, interval));
            series = Series.Read(series.ToBytes());
            Assert.Equal(next, Series.HostForNextGame(series.Games, interval));
            Play(series, 1, 3, i % 3 - 1);
        }
        Assert.Equal(0, Series.HostForNextGame(new Series(18).Games, interval));
    }

    [Fact]
    public void HostingAcceptsTheMaximumAndRejectsBadIntervals()
    {
        Assert.Equal(1, Series.HostForNextGame(99, Series.MaxHostInterval));
        Assert.Throws<ArgumentOutOfRangeException>(() => Series.HostForNextGame(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Series.HostForNextGame(0, 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => Series.HostForNextGame(-1, 2));
    }

    [Fact]
    public void EditsKeepBansAndOnlyFinishedMatchesIncreaseTheCount()
    {
        var series = new Series(17, allowSameTeam: true);
        series.DrawBans(4);
        var bans = Bans(series);
        int look = Enumerable.Range(0, MatchConfig.TeamCount).First(t => !series.IsBanned(t));
        series.SetWins(0, 2);
        series.SetWins(1, 1);
        series.SetUsed(0, look, true);
        Assert.True(series.CanPick(0, look));
        Assert.False(series.IsUsed(1, look));
        Assert.Equal(0, series.Games);
        Play(series, look, look, 1);
        Assert.Equal((2, 2, 1), (series.Wins(0), series.Wins(1), series.Games));
        Assert.Equal(bans, Bans(series));
        Assert.All(bans, team => Assert.False(series.CanPick(0, team)));
    }

    [Fact]
    public void ScoreCountsWinsWithoutALimitOfGames()
    {
        var s = new Series(1);
        for (int i = 0; i < 12; i++) Play(s, 0, 1, i % 3 - 1);                  // -1 draw, 0, 1
        Assert.Equal((4, 4, 12), (s.Wins(0), s.Wins(1), s.Games));
        s.SetWins(1, 99);
        Play(s, 0, 1, 1);
        Assert.Equal(99, s.Wins(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => s.SetWins(0, 100));
    }

    [Fact]
    public void PlayedTeamsAreMarkedForTheSideThatPlayedThemAndStaySelectable()
    {
        var s = new Series(1);
        Play(s, 3, 7, 0);
        Assert.Equal(new[] { 3 }, Enumerable.Range(0, 14).Where(t => s.IsUsed(0, t)));
        Assert.Equal(new[] { 7 }, Enumerable.Range(0, 14).Where(t => s.IsUsed(1, t)));
        Assert.Equal((-1, -1), (s.Pick(0), s.Pick(1)));
        Play(s, 7, 3, 0);
        s.SetUsed(0, 3, false);
        s.SetUsed(1, 13, true);
        Assert.Equal(new[] { 7 }, Enumerable.Range(0, 14).Where(t => s.IsUsed(0, t)));
        Assert.Equal(new[] { 3, 7, 13 }, Enumerable.Range(0, 14).Where(t => s.IsUsed(1, t)));
    }

    [Fact]
    public void SameTeamIsASetting()
    {
        var s = new Series(1);
        s.SetPick(0, 5);
        Assert.False(s.CanPick(1, 5));
        Assert.Throws<InvalidOperationException>(() => s.SetPick(1, 5));
        Assert.True(s.CanPick(0, 5));                                           // its own pick again
        s.ClearPick(0);
        Assert.True(s.CanPick(1, 5));
        Assert.Throws<InvalidOperationException>(() => s.FinishGame(0));
        var same = new Series(1, allowSameTeam: true);
        Play(same, 5, 5, 1);
        Assert.Equal(1, same.Wins(1));
    }

    [Fact]
    public void BansAreDeterministicRandomAndTheSameForBothSides()
    {
        var seen = new HashSet<string>();
        var hits = new int[MatchConfig.TeamCount];
        for (uint seed = 1; seed <= 2000; seed++)
        {
            var a = new Series(seed);
            var b = new Series(seed);
            a.DrawBans(3);
            b.DrawBans(3);
            int[] bans = Bans(a);
            Assert.Equal(3, bans.Length);
            Assert.Equal(bans, Bans(b));
            foreach (int t in bans)
            {
                hits[t]++;
                Assert.False(a.CanPick(0, t) || a.CanPick(1, t));
            }

            seen.Add(string.Join(",", bans));
        }

        Assert.True(seen.Count > 300, $"{seen.Count} different triples of 364");
        Assert.All(hits, h => Assert.InRange(h, 340, 520));                     // 2000 x 3 / 14 = 429
    }

    [Fact]
    public void BansAreDrawnOnceForTheWholeSeries()
    {
        var s = new Series(9);
        s.DrawBans(10);
        s.DrawBans(5);                                                          // before the first game the count may be changed
        int[] bans = Bans(s);
        Assert.Equal(5, bans.Length);
        int[] free = Enumerable.Range(0, 14).Except(bans).ToArray();
        Play(s, free[0], free[1], 0);
        Assert.Equal(bans, Bans(s));
        Assert.Throws<InvalidOperationException>(() => s.DrawBans(3));
        for (int t = 0; t < MatchConfig.TeamCount; t++) { s.SetUsed(0, t, true); s.SetUsed(1, t, true); }
        Play(s, free[0], free[1], 0);                                           // the pool never runs out: marks do not block
        Assert.Throws<ArgumentOutOfRangeException>(() => new Series(1).DrawBans(11));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Series(1).DrawBans(-1));
    }

    [Fact]
    public void BinaryFormRoundTripsAndContinuesEqually()
    {
        var s = new Series(0xDEADBEEF);
        s.DrawBans(4);
        s.SetUsed(0, 6, true);
        s.SetUsed(1, 9, true);
        s.SetWins(0, 42);
        s.SetPick(1, Enumerable.Range(0, 14).First(t => s.CanPick(1, t)));
        byte[] bytes = s.ToBytes();
        Assert.Equal(Series.Size, bytes.Length);
        Series r = Series.Read(bytes);
        Assert.Equal(bytes, r.ToBytes());
        s.DrawBans(6);
        r.DrawBans(6);
        Assert.Equal(s.ToBytes(), r.ToBytes());
    }

    [Fact]
    public void BadBytesAreRejected()
    {
        byte[] good = new Series(5).ToBytes();
        Assert.Throws<FormatException>(() => Series.Read(good.AsSpan(1)));
        foreach (var (at, value) in new[] { (0, 1), (0, 3), (1, 2), (2, 100), (3, 255), (5, 0x40), (7, 0x40), (8, 14), (9, 0xFE), (17, 0x40) })
        {
            byte[] bad = (byte[])good.Clone();
            bad[at] = (byte)value;
            Assert.Throws<FormatException>(() => Series.Read(bad));
        }

        byte[] same = (byte[])good.Clone();
        same[8] = same[9] = 3;                                                // the same team while it is not allowed
        Assert.Throws<FormatException>(() => Series.Read(same));
        byte[] banned = (byte[])good.Clone();
        banned[6] = 8;
        banned[8] = 3;
        Assert.Throws<FormatException>(() => Series.Read(banned));
        byte[] many = (byte[])good.Clone();
        many[6] = 0xFF;
        many[7] = 7;                                                            // eleven bans
        Assert.Throws<FormatException>(() => Series.Read(many));
        byte[] zero = (byte[])good.Clone();
        zero.AsSpan(10, 4).Clear();
        Assert.Throws<FormatException>(() => Series.Read(zero));

        // Random bytes are either rejected or read and written back unchanged.
        var random = new Random(3);
        for (int i = 0; i < 20000; i++)
        {
            byte[] noise = (byte[])good.Clone();
            for (int k = 0; k < 3; k++) noise[random.Next(noise.Length)] = (byte)random.Next(256);
            try { Assert.Equal(noise, Series.Read(noise).ToBytes()); }
            catch (FormatException) { }
        }
    }

    [Fact]
    public void ConfigAutobanLimit()
    {
        Assert.Equal(10, new MatchConfig(autoban: true, autobanCount: 10).AutobanCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MatchConfig(autoban: true, autobanCount: 11));
    }
}
