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
