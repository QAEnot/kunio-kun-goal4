using System.Text.Json;
using Kunio.Game.Content;
using Kunio.Game.Content.Statistics;
using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Simulation;

namespace Kunio.Game.Server.Tests;

public sealed class RefereeTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("kunio-referee-").FullName;
    private readonly byte[] _ram = new byte[ClassicMatch.StateSize];
    private readonly HumanControl _humans = new();
    private MatchReferee? _referee;

    public void Dispose()
    {
        _referee?.End(false);
        Directory.Delete(_dir, true);
    }

    private MatchReferee Start(MatchConfig? config = null, ClassicPrgRom? rom = null, bool career = false,
        Guid? series = null, int game = 1)
    {
        config ??= new MatchConfig(hostTeam: 1);
        if (rom == null)
        {
            // Empty synthetic rosters at bank 1:$8000, with valid pointers for each engine team.
            byte[] data = new byte[ClassicPrgRom.Size];
            for (int i = 0; i < 16; i++) data[ClassicRomAddress.Source(1, (ushort)(0xBD19 + i * 2)).PrgOffset] = 0x80;
            rom = new ClassicPrgRom(data);
        }
        var teams = TeamRegistry.Build(rom, "base", []);
        string[] names = Enumerable.Range(0, 13).Select(i => "P" + i).ToArray();
        names[1] = "Ваня\n<1>";
        _ram[0x59] = 2;
        _ram[0x5E6] = 3;
        for (int i = 0; i < 12; i++) _ram[0x532 + i] = (byte)(i / 2);
        _humans.SetObject(1, 1);
        _humans.SetObject(2, 0);
        return _referee = new MatchReferee(_dir, teams, Strings.Create("ru"), config, [-1, -1], names, series ?? Guid.NewGuid(), game, career);
    }

    private void Step(params MatchFact[] facts) => _referee!.Record(_ram, _humans, facts);
    private JsonElement Finish()
    {
        _referee!.End(true);
        var bytes = File.ReadAllBytes(Path.Combine(_dir, "current.json"));
        Assert.Equal(bytes, File.ReadAllBytes(Directory.GetFiles(_dir, "summary.json", SearchOption.AllDirectories).Single()));
        return JsonSerializer.Deserialize<JsonElement>(bytes);
    }

    private JsonElement[] Journal() => File.ReadLines(Directory.GetFiles(_dir, "events.jsonl", SearchOption.AllDirectories).Single())
        .Select(line => JsonSerializer.Deserialize<JsonElement>(line)).ToArray();

    private static JsonElement Stats(JsonElement report, int side) => report.GetProperty("teams")[side].GetProperty("stats");
    private static int N(JsonElement obj, string name) => obj.GetProperty(name).GetInt32();

    [Fact]
    public void FinalRoomReviewIncludesLeadersFromAllGames()
    {
        var series = Guid.NewGuid();
        var config = new MatchConfig(winTarget: 2);
        for (int game = 1; game <= 2; game++)
        {
            var referee = Start(config, series: series, game: game);
            _ram[0x52E] = 1;
            Step(new MatchFact(MatchAction.Goal, 0));
            referee.End(true);
            var review = Assert.IsType<MatchReview>(MatchReview.Decode(referee.ExportResult()));
            if (game == 1) Assert.Null(review.Leaders);
            else
            {
                var leaders = Assert.IsType<MinibattleLeaders>(review.Leaders);
                Assert.Equal(2, leaders.Games);
                Assert.Equal(2, Assert.Single(leaders.Scorers).Count);
            }
        }
    }

    [Fact]
    public void OneSeriesPageUpdatesAcrossHostChangesDrawsAndAbandonment()
    {
        var series = Guid.NewGuid();
        string folder = Path.Combine(_dir, "reports");
        string SeriesFile() => Assert.Single(Directory.GetFiles(folder, "серия_минибаттл_*.html"));
        Start(series: series);
        _ram[0x52F] = 1;
        Step(new MatchFact(MatchAction.Goal, 1, 1));
        _referee!.End(true);
        string file = SeriesFile();
        Assert.EndsWith($"_{series.ToString("N")[..8]}.html", file);
        Assert.Contains("Матчей — 1", File.ReadAllText(file));
        Start(new MatchConfig(hostTeam: 0), series: series, game: 2);
        _ram[0x52E] = 2;
        Step(new MatchFact(MatchAction.Goal, 0), new(MatchAction.Goal, 0), new(MatchAction.Goal, 1, 1));
        _referee!.End(true);
        Start(series: series, game: 3);
        _ram[0x52E] = 1;
        Step(new MatchFact(MatchAction.Goal, 0), new(MatchAction.Goal, 1, 1));
        _referee!.End(true);
        Assert.Equal(file, SeriesFile());
        string html = File.ReadAllText(file);
        Assert.Contains("Матчей — 3", html);
        Assert.Contains("Ничьих — 1", html);
        Assert.Contains("<b>2 : 0</b>", html);
        Assert.Contains("<b>4</b>Голы с игры<b>2</b>", html);
        Assert.Contains("Ваня\n&lt;1&gt;", html);
        Assert.DoesNotContain("Неполная серия", html);
        Assert.Equal(3, Directory.GetFiles(folder, "минибаттл_*.html").Length);
        Start(series: series, game: 4);
        Step();
        _referee!.End(false);
        Assert.Equal(html, File.ReadAllText(SeriesFile()));
        File.Delete(file);
        Assert.Equal(file, MatchHtml.SaveSeries(_dir, series.ToString("N")));
        Assert.Equal(html, File.ReadAllText(file));
        Start();
        Step();
        _referee!.End(true);
        Assert.Equal(2, Directory.GetFiles(folder, "серия_минибаттл_*.html").Length);
        Assert.Equal(html, File.ReadAllText(file));
    }

    [Fact]
    public void HtmlUsesTheArchiveDateEscapesNamesAndKeepsTheHostsCompleteReview()
    {
        var referee = Start();
        _ram[0x5C1] = 1;
        _ram[0x5BF] = 4;
        Step(new MatchFact(MatchAction.Pass, 1), new(MatchAction.Shot, 3, 5), new(MatchAction.Goal, 3, 1));
        _ram[0x52F] = 1;
        Step(new MatchFact(MatchAction.Shot, 1), new(MatchAction.Goal, 1, 0));
        Assert.Empty(Directory.GetFiles(_dir, "*.html", SearchOption.AllDirectories));
        Finish();
        var entry = Assert.Single(ReviewEntry.Archive(_dir));
        string path = Assert.Single(Directory.GetFiles(Path.Combine(_dir, "reports"), "минибаттл_*.html"));
        Assert.StartsWith($"минибаттл_{entry.Started:dd_MM_yyyy_HH_mm_ss}_", Path.GetFileName(path));
        Assert.EndsWith(".html", path);
        string html = File.ReadAllText(path);
        Assert.Contains("Т1 · 1:04", html);
        Assert.Contains("Суперудар · Пас от Ваня", html);
        Assert.Contains("Автогол", html);
        Assert.Contains("Реализация ударов<b>50%</b>", html);
        Assert.Contains("Ваня\n&lt;1&gt;", html);
        Assert.DoesNotContain("Ваня\n<1>", html);
        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("NaN", html);
        Assert.Contains("0 : 1", html);
        Assert.Contains("1 : 1", html);
        var full = MatchReview.Decode(referee.ExportResult())!;
        var room = new ReviewEntry(full with { Events = [], Truncated = true });
        Assert.Equal(path, room.SaveHtml(_dir));
        Assert.Equal(html, File.ReadAllText(path));
        File.Delete(path);
        Assert.Equal(path, entry.SaveHtml(_dir));
        Assert.Equal(html, File.ReadAllText(path));
    }

    [Fact]
    public void HtmlDistinguishesGamesAtTheSameTimeAndMarksIncompleteRoomHistory()
    {
        var referee = Start();
        Step();
        Finish();
        var match = MatchReview.Decode(referee.ExportResult())!.Report;
        var time = new DateTime(2026, 12, 26, 19, 55, 42);
        var review = new MatchReview(match with { Mode = "../bad", MatchId = Guid.NewGuid().ToString("N") }, [], true);
        string file = MatchHtml.Save(_dir, review, time);
        string second = MatchHtml.Save(_dir, review with
        {
            Report = review.Report with { MatchId = Guid.NewGuid().ToString("N") }
        }, time);
        Assert.NotEqual(file, second);
        Assert.StartsWith("минибаттл_26_12_2026_19_55_42_", Path.GetFileName(file));
        Assert.Contains("Журнал неполный", File.ReadAllText(file));
        Assert.DoesNotContain("Реализация ударов", File.ReadAllText(file));
        Assert.True(File.Exists(second));
    }

    [Fact]
    public void UnwritableHtmlDirectoryDoesNotBreakTheArchiveOrRoomResult()
    {
        File.WriteAllText(Path.Combine(_dir, "reports"), "busy");
        var referee = Start();
        Step();
        Finish();
        Assert.Single(ReviewEntry.Archive(_dir));
        Assert.NotNull(MatchReview.Decode(referee.ExportResult()));
    }

    [Fact]
    public void ReviewNumbersFollowThePositionEvenWhenTheHostAndCharacterChange()
    {
        var referee = Start();
        (_ram[0x532], _ram[0x53C]) = (_ram[0x53C], _ram[0x532]);
        Step();
        Finish();
        var match = Assert.IsType<MatchReview>(MatchReview.Decode(referee.ExportResult())).Report;
        var rows = match.Rows.Select(r => r.Participant).ToArray();
        Assert.Equal(12, rows.Length);
        int[][] shirts = [[2, 6, 8, 10, 12, 4], [1, 5, 7, 9, 11, 3]];
        foreach (var p in rows)
        {
            int expected = shirts[p.Side][p.Position];
            Assert.Equal(expected, p.MatchNumber);
            Assert.Equal($"#{expected}", p.CharacterName);
        }
        var keeper = rows.Single(p => p.MatchNumber == 4);
        Assert.Equal("GK", keeper.Role);
        Assert.Equal("GK", rows.Single(p => p.MatchNumber == 3).Role);
        Assert.Equal(0, keeper.Character);
        Assert.Equal(7, keeper.Shirt);
        Assert.Equal(2, rows.Single(p => p.MatchNumber == 2).Human);
    }

    [Fact]
    public void ClassicCareerUsesConsecutivePadsAndBothHalvesInOneFile()
    {
        Start(new MatchConfig(2, 0, team1: 2), career: true);
        _ram[0x568] = 0;
        _ram[0x569] = 2;
        _referee!.Record(_ram, null, [new(MatchAction.Pass, 0), new(MatchAction.Shot, 2), new(MatchAction.Goal, 2, 0)]);
        _ram[0x559] = 1;
        _ram[0x52E] = 2;
        _referee.Record(_ram, null, [new(MatchAction.Goal, 0, 0)]);
        Finish();
        string html = File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(_dir, "reports"), "карьера_*.html")));
        Assert.Contains("Т1 · 0:00", html);
        Assert.Contains("Т2 · 0:00", html);
        Assert.Contains("Пас от Ваня", html);
        Assert.Contains("P2 · №", html);
        Assert.Contains("100%</b>Реализация ударов<b>—", html);
    }

    [Fact]
    public void CareerReviewKeepsShirtsAndOmitsPositionLabels()
    {
        var referee = Start(new MatchConfig(1, 0, team1: 2), career: true);
        _ram[0x532] = 9;
        Step();
        var json = Finish();
        Assert.DoesNotContain("matchNumber", json.ToString());
        Assert.Single(Directory.GetFiles(Path.Combine(_dir, "reports"), "карьера_*.html"));
        Assert.Empty(Directory.GetFiles(Path.Combine(_dir, "reports"), "серия_*.html"));
        var match = Assert.IsType<MatchReview>(MatchReview.Decode(referee.ExportResult())).Report;
        Assert.All(match.Rows, row => Assert.Null(row.Participant.MatchNumber));
        var reserve = match.Rows.Select(r => r.Participant).Single(p => p.Side == 0 && p.Position == 0);
        Assert.Equal(10, reserve.Shirt);
        Assert.Equal("#10", reserve.CharacterName);
    }

    [Fact]
    public void ArchiveAndRoomHaveTheSameFinishedMatchAndSeriesTracksLogicalTeams()
    {
        var referee = Start();
        _ram[0x492] = 0x40;
        _ram[0x4D6] = 1;
        Step(new MatchFact(MatchAction.Shot, 1));
        _ram[0x52F] = 1;
        Step(new MatchFact(MatchAction.Goal, 1, 1));
        Finish();
        var entry = Assert.Single(ReviewEntry.Archive(_dir));
        Assert.Empty(ReviewEntry.Archive(_dir, "other"));
        Assert.Equal(referee.MatchId, entry.Report.MatchId);
        var review = Assert.IsType<MatchReview>(MatchReview.Decode(referee.ExportResult()));
        Assert.Equal(JsonSerializer.Serialize(entry.Read()), JsonSerializer.Serialize(review));
        Assert.DoesNotContain(review.Events, e => e.Event is "lineup" or "possession");
        Assert.Contains(review.Events, e => e.Event == "goal");
        var match = review.Report;
        Assert.Equal(1, match.Teams[1].Stats.Goals);
        Assert.Equal(6, match.Teams[1].Stats.PossessionFrames);
        var swapped = match with
        {
            Teams = [match.Teams[1] with { Side = 0 }, match.Teams[0] with { Side = 1 }],
            Rows = match.Rows.Select(r => r with { Participant = r.Participant with { Side = 1 - r.Participant.Side } }).ToArray()
        };
        var totals = new ReviewTotals([match, swapped]);
        Assert.Equal([2, 0], totals.Wins);
        Assert.Equal(2, totals.Teams[0].Sum(t => t.Stats.Goals));
        Assert.Equal(2, totals.Players.Single(p => p.Who.Human == 1).Lines.Sum(s => s.Goals));
        Assert.Null(MatchReview.Decode([1, 2, 3]));
        File.WriteAllText(Directory.GetFiles(_dir, "summary.json", SearchOption.AllDirectories).Single(), "{");
        Assert.Empty(ReviewEntry.Archive(_dir));
    }

    [Fact]
    public void LiveReaderCannotEndRecordingWhenWindowsDeniesFileReplacement()
    {
        Start();
        Step();
        string path = Path.Combine(_dir, "current.json");
        // The name can appear before Windows releases the rename handle. Wait for
        // the actual reader, then keep it open across the two recording attempts.
        FileStream? reader = null;
        Assert.True(SpinWait.SpinUntil(() =>
        {
            try { reader = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read); }
            catch (FileNotFoundException) { return false; }
            catch (IOException e) when (OperatingSystem.IsWindows() && (e.HResult & 0xFFFF) == 32) { return false; }
            return true;
        }, 5000), "Could not acquire the live snapshot reader");
        using (reader)
        {
            string journal = Directory.GetFiles(_dir, "events.jsonl", SearchOption.AllDirectories).Single();
            long first = new FileInfo(journal).Length;
            Step(new MatchFact(MatchAction.Pass, 1));
            Assert.True(SpinWait.SpinUntil(() => new FileInfo(journal).Length > first, 5000));
            Thread.Sleep(100);
            Step(new MatchFact(MatchAction.Shot, 1));
        }
        var result = Finish();
        Assert.Equal(1, N(Stats(result, 1), "passes"));
        Assert.Equal(1, N(Stats(result, 1), "shots"));
    }

    [Fact]
    public void AbandonedMatchCannotReplaceTheLastResult()
    {
        var referee = Start();
        Step();
        referee.End(false);
        Assert.Empty(Directory.GetFiles(_dir, "*.html", SearchOption.AllDirectories));
        Assert.Empty(ReviewEntry.Archive(_dir));
        Assert.Empty(referee.ExportResult());
    }

    [Fact]
    public void OptionalAndRelativeToServerConfig()
    {
        Assert.True(HostOptions.TryParse([], out var o, out _));
        Assert.Null(o.RefereeDir);
        string path = Path.Combine(_dir, "server.conf");
        File.WriteAllText(path, "referee stats");
        Assert.True(HostOptions.TryParse(["--config", path], out o, out _));
        Assert.Equal(Path.Combine(_dir, "stats"), o.RefereeDir);
        Assert.True(HostOptions.TryParse(["--config", path, "--referee", "off"], out o, out _));
        Assert.Null(o.RefereeDir);
    }

    [Fact]
    public void FramesExcludePauseBreakAndLooseBallAndFollowControllers()
    {
        Start();
        _ram[0x492] = 0x40;
        _ram[0x4D6] = 1;
        Step();
        _ram[0x5C] = 0x80;
        _ram[0x531] = 0x7C; // tactics, same formation
        Step();
        _ram[0x5C] = 0;
        _ram[0x59] = 3;
        Step();
        _ram[0x59] = 2;
        _ram[0x492] = 0;
        Step();
        _humans.SetObject(1, 5);
        _ram[0x492] = 0x40;
        _ram[0x5E6] = 4;
        Step(); // CPU at the old position
        _ram[0x4D6] = 5;
        Step();
        var report = Finish();
        Assert.Equal(0, N(report.GetProperty("teams")[1], "team"));
        Assert.Equal(0, N(report.GetProperty("teams")[1], "formation"));
        Assert.Equal(11, N(Stats(report, 1), "possessionFrames"));
        Assert.Equal(183, N(Stats(report, 1), "possessionMs"));
        var rows = report.GetProperty("rows").EnumerateArray().ToArray();
        Assert.Equal(12, rows.Count(r => r.GetProperty("active").GetBoolean()));
        var player = rows.Where(r => N(r.GetProperty("participant"), "human") == 1).ToArray();
        Assert.Equal(2, player.Length);
        Assert.Equal(3, N(player[0].GetProperty("stats"), "possessionFrames"));
        Assert.Equal(4, N(player[1].GetProperty("stats"), "possessionFrames"));
        Assert.Equal(2, N(player[1].GetProperty("participant"), "character"));
        Assert.Equal(2, N(player[1].GetProperty("participant"), "position"));
        Assert.Equal("Ваня\n<1>", player[1].GetProperty("participant").GetProperty("player").GetString());
        Assert.Equal("finished", Journal()[^1].GetProperty("event").GetString());
    }

    [Fact]
    public void SnapshotTailAndStaleOrSentinelOwnerDoNotCountAsPossession()
    {
        var referee = Start();
        _ram[0x52E] = 0x12;
        _ram[0x530] = 0xFE;
        _ram[0x4D6] = 0;
        var snapshot = _ram.Concat(new byte[] { 0xFF, 0xFF }).ToArray();
        referee.Record(snapshot, _humans, []);
        snapshot[0x492] = 0x40;
        snapshot[0x4D6] = 0xFF;
        referee.Record(snapshot, _humans, []);
        snapshot[0x4D6] = 0;
        snapshot[0x5E6] = 0;
        referee.Record(snapshot, _humans, []);

        var report = Finish();
        var left = report.GetProperty("teams")[0];
        Assert.Equal(12, N(left, "score"));
        Assert.Equal(2, N(left, "formation"));
        Assert.Equal(1, N(Stats(report, 0), "possessionFrames"));
        Assert.Equal(0, N(Stats(report, 1), "possessionFrames"));
    }

    [Fact]
    public void ClassicPadsFollowSelectAndShotsKeepTheirOriginalKicker()
    {
        var referee = Start();
        _ram[0x568] = 0;
        _ram[0x569] = 1;
        referee.Record(_ram, null, [new(MatchAction.Shot, 0)]);
        _ram[0x568] = 4;
        _ram[0x52E] = 1;
        referee.Record(_ram, null, [new(MatchAction.Goal, 0, 0)]);
        var rows = Finish().GetProperty("rows").EnumerateArray()
            .Where(r => N(r.GetProperty("participant"), "human") == 2).ToArray();
        Assert.Equal(2, rows.Length);
        Assert.Equal(1, N(rows[0].GetProperty("stats"), "goals"));
        Assert.Equal(0, N(rows[1].GetProperty("stats"), "goals"));
        Assert.Equal(2, N(rows[1].GetProperty("participant"), "position"));
    }

    [Fact]
    public void DangerousRollingBallIsADefenceWithoutInventingAShot()
    {
        Start();
        Step(new MatchFact(MatchAction.Contact, 1, 0x17, true));
        var report = Finish();
        Assert.Equal(1, N(Stats(report, 1), "successfulDefences"));
        Assert.Equal(0, N(Stats(report, 0), "shots"));
        Assert.Equal(0, N(Stats(report, 0), "blockedByOpponent"));
    }

    [Fact]
    public void OneTouchAssistDoesNotSurviveOpponentRestartOrOwnGoal()
    {
        Start();
        var pass = new MatchFact(MatchAction.Pass, 1);
        var finish = new MatchFact(MatchAction.Shot, 3);
        var goal = new MatchFact(MatchAction.Goal, 3, 1);
        Step(pass, new(MatchAction.Contact, 3, 5), finish, goal);
        Step(pass, new(MatchAction.Contact, 2, 3), finish, goal);
        Step(pass, new(MatchAction.ThrowIn, 3), finish, goal);
        Step(pass, finish, new(MatchAction.Goal, 3, 0));
        var s = Stats(Finish(), 1);
        Assert.Equal(3, N(s, "goals"));
        Assert.Equal(1, N(s, "assists"));
        Assert.Equal(1, N(s, "ownGoals"));
        var goals = Journal().Where(e => e.GetProperty("event").GetString() == "goal").ToArray();
        Assert.Equal(2, N(goals[0], "other"));
        Assert.Equal(4, N(goals[0], "actor"));
        Assert.Equal(JsonValueKind.Null, goals[1].GetProperty("other").ValueKind);
    }

    [Fact]
    public void OneSavePerAttemptEvenWithoutPossessionAndOnlyThreatsCountAsDefences()
    {
        Start();
        MatchFact[] kinds = [new(MatchAction.Shot, 0), new(MatchAction.Shot, 0, 4), new(MatchAction.PassShot, 0)];
        foreach (var shot in kinds)
        {
            Step(shot, new(MatchAction.Contact, 11, 0x0F, true));
            Step(shot, new(MatchAction.Contact, 11, 0x10), new(MatchAction.Contact, 11, 0x0F));
        }
        Step(kinds[0], new(MatchAction.Contact, 3, 0x17, true));
        Step(kinds[0], new(MatchAction.Contact, 3, 0x17, true), new(MatchAction.Goal, 3, 0));
        var report = Finish();
        Assert.Equal(7, N(Stats(report, 0), "blockedByOpponent"));
        Assert.Equal(1, N(Stats(report, 0), "goals"));
        var s = Stats(report, 1);
        Assert.Equal(7, N(s, "blocks"));
        Assert.Equal(4, N(s, "successfulDefences"));
        foreach (var name in new[] { "caught", "deflected" })
        {
            var saves = s.GetProperty(name);
            Assert.Equal(3, N(saves, "total"));
            foreach (var kind in new[] { "normal", "super", "passShot" }) Assert.Equal(1, N(saves, kind));
        }
    }

    [Fact]
    public void TieBreakerReboundsShareOneAttemptAndCaptainTakesGoal()
    {
        Start();
        Step(new MatchFact(MatchAction.Shot, 1), new(MatchAction.Goal, 1, 1));
        _ram[0x57] = 0x20;
        _ram[0x5CC] = 1;
        _humans.SetCaptain(0, 2);
        Step(new MatchFact(MatchAction.ShootoutKick, 1, 1, other: 10));
        Step(new MatchFact(MatchAction.Shot, 1), new(MatchAction.Contact, 10, 0x10, true));
        Step(new MatchFact(MatchAction.Shot, 1), new(MatchAction.Goal, 1, 1));
        var report = Finish();
        var stats = Stats(report, 1);
        var pk = stats.GetProperty("penaltyMode");
        Assert.Equal(1, N(stats, "goals"));
        Assert.Equal(1, N(pk, "goals"));
        Assert.Equal(1, N(pk, "attempts"));
        Assert.Equal(2, N(pk, "shots"));
        string html = File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(_dir, "reports"), "минибаттл_*.html")));
        Assert.Contains("Ход серии", html);
        Assert.Contains("100%", html);
        Assert.Contains("Как менялся счёт", html);
        Assert.Equal(0, N(pk, "attemptsSaved"));
        var keeper = report.GetProperty("rows").EnumerateArray().Single(r =>
            N(r.GetProperty("participant"), "human") == 2 && r.GetProperty("active").GetBoolean());
        Assert.Equal("GK", keeper.GetProperty("participant").GetProperty("role").GetString());
        Assert.Equal(1, N(keeper.GetProperty("stats").GetProperty("penaltyMode"), "deflected"));
    }

    [Fact]
    public void MissesRestartsFoulsAndShootoutsAreDistinct()
    {
        Start();
        Step(new MatchFact(MatchAction.Shot, 0), new(MatchAction.GoalKick, 11));
        Step(new MatchFact(MatchAction.PassShot, 0), new(MatchAction.Frame, 0), new(MatchAction.ThrowIn, 1));
        Step(new MatchFact(MatchAction.Corner, 1, 1, other: 2));
        Step(new MatchFact(MatchAction.FreeKickFoul, 1, 3, other: 4));
        Step(new MatchFact(MatchAction.PenaltyFoul, 1, 3, other: 4));
        _ram[0x57] = 0x20;
        Step(new MatchFact(MatchAction.ShootoutKick, 1, 1, other: 10));
        Step(new MatchFact(MatchAction.Shot, 1), new(MatchAction.Goal, 1, 1));
        var report = Finish();
        Assert.Equal(2, N(Stats(report, 0), "missed"));
        Assert.Equal(1, N(Stats(report, 0), "cornersConceded"));
        var corner = Journal().Single(e => e.GetProperty("event").GetString() == "corner");
        Assert.Equal(3, N(corner, "other"));
        Assert.Equal(1, N(corner, "detail"));
        var s = Stats(report, 1);
        foreach (var name in new[] { "throwIns", "goalKicks", "corners", "penaltyFouls", "freeKickFouls" })
            Assert.Equal(1, N(s, name));
        Assert.Equal(1, N(s.GetProperty("penaltyMode"), "goals"));
        Assert.Equal(2, N(s, "fouls"));
        Assert.Equal(0, N(s, "goals"));
    }

    [SkippableTheory]
    [InlineData(MatchMode.Minibattle)]
    [InlineData(MatchMode.PenaltyTournament)]
    public void ObservedAndPlainBotMatchesAgreeAtEveryStep(MatchMode mode)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "Kunio.sln"))) root = root.Parent;
        string path = Path.Combine(root!.FullName, "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes");
        Skip.IfNot(File.Exists(path), "needs the local ROM");
        var rom = ClassicRomImage.Load(path).Prg;
        var config = new MatchConfig(humans0: 0, humans1: 0, mode: mode, overtime: false, penalties: false, team0: 3, team1: 5);
        var observed = ClassicNetMatch.Create(rom, config, 0x1234);
        var plain = ClassicNetMatch.Create(rom, config, 0x1234);
        var referee = Start(config, rom);
        var m = observed.Match;
        m.Facts = [];
        // Generate host inputs once, independently of the observer. Both matches
        // consume the same commands and the same twelve controller bytes.
        var host = plain.Match;
        var bots = new BotPads(config, host.Teams!, host.Ram);
        byte[] pads = new byte[HumanControl.Humans];
        int breaks = 0;
        for (int step = 0; !m.Over && step < 12000; step++)
        {
            if (plain.HeldBreak)
            {
                breaks++;
                var end = MatchCommands.EndBreak(bots.Break(config, host.Ram));
                plain.Apply(end);
                observed.Apply(end);
                Assert.Equal(plain.Hash(), observed.Hash());
                bots = new BotPads(config, host.Teams!, host.Ram);
            }
            Array.Clear(pads);
            bots.Play(host.Rules!, host.Ram, host.Humans!, pads, host.Pause != 0);
            observed.Step(pads);
            plain.Step(pads);
            referee.Record(m.Ram, m.Humans, m.Facts);
            Assert.Equal(plain.Hash(), observed.Hash());
        }
        Assert.True(m.Over);
        Assert.True(host.Over);
        Assert.Equal(mode == MatchMode.Minibattle ? 1 : 0, breaks);
        var report = Finish();
        var teams = report.GetProperty("teams");
        Assert.All(report.GetProperty("rows").EnumerateArray(), row => Assert.Equal(0, N(row.GetProperty("participant"), "human")));
        if (mode == MatchMode.PenaltyTournament)
        {
            string html = File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(_dir, "reports"), "пенальти_*.html")));
            Assert.Contains("Ход серии", html);
            Assert.DoesNotContain("Владение", html);
            Assert.Empty(Directory.GetFiles(Path.Combine(_dir, "reports"), "серия_*.html"));
            Assert.Equal("penaltyTournament", report.GetProperty("mode").GetString());
            for (int side = 0; side < 2; side++)
            {
                var stats = Stats(report, side);
                var pk = stats.GetProperty("penaltyMode");
                Assert.True(N(pk, "attempts") >= 6);
                Assert.Equal(N(pk, "attempts"), N(pk, "missed") + N(pk, "goals") + N(pk, "attemptsSaved"));
                Assert.Equal(N(teams[side], "score"), N(pk, "goals"));
                Assert.Equal(0, N(stats, "fouls") + N(stats, "goals") + N(stats, "shots"));
            }
            return;
        }
        Assert.True(N(Stats(report, 0), "shots") + N(Stats(report, 1), "shots") > 0);
        for (int side = 0; side < 2; side++)
        {
            Assert.True(N(Stats(report, side), "possessionMs") > 0);
            Assert.Equal(N(teams[side], "score"), N(Stats(report, side), "goals") + N(Stats(report, side ^ 1), "ownGoals"));
        }
    }
}
