using System.Text.Json;
using Kunio.Game.Content.Statistics;

namespace Kunio.Game.Content.Tests;

public sealed class MinibattleTests
{
    private static Row Player(int side, int character, string role, string stats, int human = 0) =>
        new(new Participant(character, side, human, human == 0 ? "CPU" : "P1", character, role, character, character,
            $"Player {character}"), true, JsonSerializer.Deserialize<Counters>(stats)!);

    private static MatchReport Game(int game, params Row[] players) =>
        new("series", game, "minibattle", $"match{game}", "finished", 0, 2, 0, false,
            [new(0, 0, "a", "Alpha", 0, 1, new()), new(1, 1, "b", "Beta", 0, 0, new())], players);

    [Fact]
    public void EarlierReportsFilterAbortedDuplicateAndUnrelatedFixtures()
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        var series = Guid.NewGuid();
        void Write(int number, string status = "finished", Guid? other = null)
        {
            var report = Game(number) with
            {
                SeriesId = (other ?? series).ToString("N"), MatchId = Guid.NewGuid().ToString("N"), Status = status
            };
            string folder = Directory.CreateDirectory(Path.Combine(root, report.SeriesId, "20261229-100000-" + report.MatchId)).FullName;
            File.WriteAllText(Path.Combine(folder, "summary.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            File.WriteAllText(Path.Combine(folder, "events.jsonl"), "");
        }
        try
        {
            Write(2);
            Write(1, "aborted");
            Write(1);
            Write(2, other: Guid.NewGuid());
            Write(3);
            Write(3);
            Write(4, "aborted");
            Write(5);
            var games = ReviewEntry.EarlierReports(root, series, 4).Select(item => MatchReview.Decode(item.Bytes)!.Report.Game);
            Assert.Equal(new[] { 1, 2 }, games);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void LocalSummaryCountsLogicalSidesAndExcludesShootoutKicks()
    {
        var first = Game(1);
        first = first with { Teams = [first.Teams[0] with { Score = 2 }, first.Teams[1] with { Score = 1 }] };
        var draw = Game(2) with
        {
            Teams = [first.Teams[1] with { Side = 0, Score = 3 }, first.Teams[0] with { Side = 1, Score = 3 }]
        };
        var kicks = Game(3) with
        {
            Shootout = true,
            Teams = [
                first.Teams[0] with { Score = 5, Stats = JsonSerializer.Deserialize<Counters>("""{"Goals":1,"PenaltyMode":{"Goals":4}}""")! },
                first.Teams[1] with { Score = 6, Stats = JsonSerializer.Deserialize<Counters>("""{"Goals":1,"PenaltyMode":{"Goals":5}}""")! }]
        };
        var summary = new MinibattleSummary(3, "series", "match3",
            [kicks, draw, first, first, first with { SeriesId = "other", MatchId = "old" },
                draw with { Status = "aborted", MatchId = "early" }, draw with { Mode = "career", MatchId = "career" }]);
        Assert.True(summary.Complete);
        Assert.Equal(new MinibattleSummary.Pair(6, 5), summary.Goals);
        Assert.Equal(new MinibattleSummary.Pair(3, 2), summary.Away);
        Assert.Equal(new MinibattleSummary.Pair(5, 6), summary.Last);
        Assert.True(summary.LastShootout);
        var score = new Kunio.Game.Core.Flow.Series(7);
        score.SetWins(0, 1);
        score.SetWins(1, 1);
        Assert.False(summary.Edited(score));
        score.SetWins(0, 2);
        Assert.True(summary.Edited(score));
    }

    [Fact]
    public void GapsDoNotInventTotalsOrUseThePreviousSeries()
    {
        var missing = new MinibattleSummary(2, "series", "match2", [Game(2)]);
        Assert.False(missing.Complete);
        Assert.Null(missing.Goals);
        Assert.Null(missing.Away);
        Assert.Equal(new MinibattleSummary.Pair(1, 0), missing.Last);
        Assert.Null(new MinibattleSummary(2, "series", "match2", [Game(1)]).Last);
        Assert.Null(new MinibattleSummary(1, "other", "match1", [Game(1)]).Last);
        Assert.Null(new MinibattleSummary(1, "series", "new", [Game(1)]).Last);
        Assert.False(new MinibattleSummary(2, "series", "match2", [Game(1), Game(1) with { MatchId = "extra" }, Game(2)]).Complete);
        var empty = new MinibattleSummary(0, null, null, [Game(1)]);
        Assert.Null(empty.Last);
        Assert.Equal(new MinibattleSummary.Pair(0, 0), empty.Goals);
    }

    [Fact]
    public void RoomPageUsesOnlyThisSeriesCountsAppearancesAndFlagsGaps()
    {
        string root = Directory.CreateTempSubdirectory("kunio-series-").FullName;
        try
        {
            string id = Guid.NewGuid().ToString("N");
            static ReviewEntry Entry(MatchReport game) => new(new MatchReview(game, [], true));
            var first = Game(1, Player(0, 1, "FW", """{"Goals":2}""", 1),
                Player(0, 2, "DF", """{"Assists":1}""", 1)) with { SeriesId = id };
            var second = Game(2, Player(0, 1, "FW", """{"Goals":1}""", 1)) with
            {
                SeriesId = id,
                Teams = [first.Teams[0] with { TeamId = "c", Name = "<Gamma>" }, first.Teams[1]]
            };
            var third = Game(3) with { SeriesId = id };
            var path = MatchHtml.SaveSeries(root, id, [Entry(third), Entry(first), Entry(first),
                Entry(second with { Status = "aborted" }), Entry(second with { Mode = "career" }),
                Entry(second with { SeriesId = Guid.NewGuid().ToString("N") })]);
            string partial = File.ReadAllText(path);
            Assert.Contains("Неполная серия", partial);
            Assert.Contains("Матчей — 2", partial);
            Assert.DoesNotContain("Бомбардир", partial);
            Assert.Equal(path, MatchHtml.SaveSeries(root, id, [Entry(second), Entry(third), Entry(first)]));
            string html = File.ReadAllText(path);
            Assert.DoesNotContain("Неполная серия", html);
            Assert.DoesNotContain("<Gamma>", html);
            Assert.Contains("Alpha, &lt;Gamma&gt;</small></th><td>2</td><td>3</td><td>1</td>", html);
            Assert.Contains("Бомбардир", html);
            Assert.Contains("Команда 1 · Alpha", html);
            Assert.True(html.IndexOf("№1", StringComparison.Ordinal) < html.IndexOf("№2", StringComparison.Ordinal));
            Assert.DoesNotContain("<script", html);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void FollowsTheFootballerAcrossHostChangesAndControllersButKeepsClubsSeparate()
    {
        var first = Game(1, Player(0, 1, "FW", """{"Goals":2}""", 1),
            Player(0, 1, "FW", """{"Goals":1}"""), Player(1, 1, "FW", """{"Goals":4}"""));
        var second = Game(2, Player(1, 1, "MF", """{"Goals":2}""")) with
        {
            Teams = [first.Teams[1] with { Side = 0 }, first.Teams[0] with { Side = 1 }]
        };
        var other = Game(3, Player(0, 1, "FW", """{"Goals":3}""")) with
        {
            Teams = [first.Teams[0] with { TeamId = "c", Name = "Gamma" }, first.Teams[1]]
        };
        var leaders = new MinibattleLeaders([first, second, other, first with { Status = "aborted" },
            first with { Mode = "penaltyTournament" }]);
        Assert.Equal(3, leaders.Games);
        Assert.Equal(new MinibattleLeader(0, "Alpha", "Player 1", 5), Assert.Single(leaders.Scorers));
        Assert.Empty(leaders.Defenders);
        Assert.Empty(leaders.Keepers);
    }

    [Fact]
    public void SharesTiesAndSeparatesOutfieldDefenceFromSavesAndShootoutKicks()
    {
        var match = Game(1,
            Player(0, 4, "DF", """{"SuccessfulDefences":2,"PenaltyMode":{"Goals":2}}"""),
            Player(1, 3, "MF", """{"SuccessfulDefences":2}"""),
            Player(0, 5, "GK", """{"SuccessfulDefences":5,"Caught":{"Normal":2},"Deflected":{"Super":3},"PenaltyMode":{"Caught":1}}"""),
            Player(1, 5, "GK", """{"Caught":{"PassShot":5}}"""));
        var leaders = new MinibattleLeaders([match]);
        Assert.Empty(leaders.Scorers);
        Assert.Equal([0, 1], leaders.Defenders.Select(p => p.Team));
        Assert.All(leaders.Defenders, p => Assert.Equal(2, p.Count));
        Assert.Equal(6, Assert.Single(leaders.Keepers).Count);
    }
}
