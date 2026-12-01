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
    public void UsedTeamsAreMarkedPerSideAndStaySelectable()
    {
        var s = new Series(1);
        Play(s, 3, 7, 0);
        Assert.True(s.IsUsed(0, 3) && s.IsUsed(1, 7));
        Assert.False(s.IsUsed(0, 7) || s.IsUsed(1, 3));
        Assert.Equal((-1, -1), (s.Pick(0), s.Pick(1)));
        Play(s, 3, 7, 0);
        s.SetUsed(0, 3, false);
        s.SetUsed(1, 13, true);
        Assert.False(s.IsUsed(0, 3));
        Assert.True(s.IsUsed(1, 13));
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
            Assert.Equal(3, a.DrawBans(3));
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
    public void BansLeaveEnoughTeamsAndSkipUsedOnes()
    {
        Assert.Equal((12, 13), (new Series(1).BanLimit, new Series(1, true).BanLimit));
        var s = new Series(9);
        Play(s, 2, 4, 0);
        Assert.Equal(11, s.BanLimit);                                           // twelve unused teams less one
        Assert.Equal(11, s.DrawBans(13));
        Assert.False(s.IsBanned(2) || s.IsBanned(4));
        Assert.Equal(0, s.DrawBans(0));
        Assert.Empty(Bans(s));
        for (int t = 0; t < MatchConfig.TeamCount; t++) s.SetUsed(0, t, true);
        Assert.Equal(0, s.DrawBans(5));
        Play(s, 0, 1, 0);                                                       // the pool never runs out: marks do not block
        Assert.Throws<ArgumentOutOfRangeException>(() => s.DrawBans(14));
    }

    [Fact]
    public void AGameEndsTheBansAndTheNextDrawDiffers()
    {
        var s = new Series(77);
        s.DrawBans(5);
        int[] first = Bans(s);
        int[] free = Enumerable.Range(0, 14).Except(first).ToArray();
        Play(s, free[0], free[1], 0);
        Assert.Empty(Bans(s));
        s.DrawBans(5);
        Assert.NotEqual(first, Bans(s));
    }

    [Fact]
    public void BinaryFormRoundTripsAndContinuesEqually()
    {
        var s = new Series(0xDEADBEEF);
        Play(s, 1, 2, 1);
        s.SetWins(0, 42);
        s.DrawBans(4);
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
        foreach (var (at, value) in new[] { (0, 2), (1, 2), (2, 100), (3, 255), (5, 0x40), (7, 0x80), (9, 0x40), (10, 14), (11, 0xFE) })
        {
            byte[] bad = (byte[])good.Clone();
            bad[at] = (byte)value;
            Assert.Throws<FormatException>(() => Series.Read(bad));
        }

        byte[] same = (byte[])good.Clone();
        same[10] = same[11] = 3;                                                // the same team while it is not allowed
        Assert.Throws<FormatException>(() => Series.Read(same));
        byte[] banned = (byte[])good.Clone();
        banned[8] = 8;
        banned[10] = 3;
        Assert.Throws<FormatException>(() => Series.Read(banned));
        byte[] zero = (byte[])good.Clone();
        zero.AsSpan(12, 4).Clear();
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
    public void ConfigLimitsFollowTheSameTeamSetting()
    {
        Assert.Equal(13, new MatchConfig(autoban: true, autobanCount: 13, allowSameTeam: true).AutobanCount);
        Assert.Equal(12, new MatchConfig(autoban: true, autobanCount: 12).AutobanCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MatchConfig(autoban: true, autobanCount: 13));
    }
}
