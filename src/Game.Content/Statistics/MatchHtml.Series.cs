using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Kunio.Game.Content.Statistics;

public static partial class MatchHtml
{
    /// <summary>Use the host archive when available, otherwise the reviews received in this room.</summary>
    public static string SaveSeries(string root, string series, IEnumerable<ReviewEntry>? received = null)
    {
        if (!Guid.TryParseExact(series, "N", out var id)) throw new ArgumentException("Invalid series ID.", nameof(series));
        var archive = ReviewEntry.Archive(Path.Combine(root, id.ToString("N")), series);
        var entries = archive.Concat(received ?? [])
            .Where(e => e.Report is { Status: "finished", Mode: "minibattle", Game: > 0 } && e.Report.SeriesId == series)
            .DistinctBy(e => e.Report.MatchId)
            .OrderBy(e => e.Report.Game).ToArray();
        if (entries.Length == 0) throw new InvalidOperationException("No finished Minibattle games.");
        var first = entries[0].LocalTime;
        string stamp = first.ToString("dd_MM_yyyy", CultureInfo.InvariantCulture);
        string name = $"серия_минибаттл_{stamp}_{series[..8]}";
        var games = entries.DistinctBy(e => e.Report.Game).Select(e => e.Report).ToArray();
        bool complete = games.Length == entries.Length && games.Length == games[^1].Game;
        return WritePage(root, name, RenderSeries(games, first, complete));
    }

    private static string RenderSeries(MatchReport[] games, DateTime first, bool complete)
    {
        var totals = new ReviewTotals(games);
        var sides = totals.Teams;
        bool penalties = games.Any(g => g.Teams.Any(t => t.Stats.PenaltyMode.Attempts > 0));
        string TeamName(int team) => sides[team].All(t => t.TeamId == sides[team][0].TeamId)
            ? sides[team][0].Name : $"Команда {team + 1}";
        int draws = games.Length - totals.Wins.Sum();
        var html = Header(TeamName(0), TeamName(1), totals.Wins[0], totals.Wins[1],
            "Серия минибаттла", "Минибаттл · Победы в серии", first);
        html.Append($"<div class=\"record\">Матчей — {games.Length} &nbsp; · &nbsp; Ничьих — {draws}</div></header>");
        if (!complete)
            html.Append("<section class=\"warning\">Неполная серия. В нумерации матчей есть пропуски или повторы. Показаны только доступные результаты без рейтинга лидеров.</section>");
        else
        {
            var leaders = new MinibattleLeaders(games);
            html.Append("<div class=\"awards\">");
            Award(html, "Бомбардир", "Голы без серий пенальти", leaders.Scorers);
            Award(html, "Защитник", "Спасения полевых игроков", leaders.Defenders);
            Award(html, "Вратарь", "Сейвы с учётом пенальти", leaders.Keepers);
            html.Append("</div>");
        }

        html.Append("<div class=\"grid\"><section><h2>Сравнение команд</h2>");
        long Sum(int team, Func<Counters, long> metric) => sides[team].Sum(t => metric(t.Stats));
        void Metric(string label, Func<Counters, long> metric) => Bar(html, label, Sum(0, metric), Sum(1, metric));
        Possession(html, Sum(0, c => c.PossessionFrames), Sum(1, c => c.PossessionFrames));
        Metric("Голы с игры", c => c.Goals);
        Metric("Автоголы", c => c.OwnGoals);
        Metric("Удары", c => c.Shots);
        Metric("Пасы", c => c.Passes);
        Metric("Голевые пасы", c => c.Assists);
        Metric("Блоки", c => c.Blocks);
        Metric("Сейвы вратаря", c => (long)c.Caught.Total + c.Deflected.Total);
        Metric("Угловые", c => c.Corners);
        Metric("Фолы", c => c.Fouls);
        if (penalties)
        {
            Metric("Попытки в серии пенальти", c => c.PenaltyMode.Attempts);
            Metric("Голы в серии пенальти", c => c.PenaltyMode.Goals);
        }
        html.Append("<p>Владение рассчитано по общему времени с мячом за все матчи. Автоголы указаны у команды, забившей в свои ворота.</p></section>");

        html.Append("<section><h2>Ход серии</h2><div class=\"fixture labels\"><span>Матч</span><span>Сборные и счёт</span><span>Победы</span></div>");
        int winsA = 0, winsB = 0;
        for (int i = 0; i < games.Length; i++)
        {
            var a = sides[0][i];
            var b = sides[1][i];
            if (a.Score > b.Score) winsA++;
            if (b.Score > a.Score) winsB++;
            string result = a.Score == b.Score ? "draw" : Side(a.Score > b.Score ? 0 : 1);
            html.Append($"""
                <div class="fixture {result}"><span>№{games[i].Game}</span>
                <div><strong>{a.Score} : {b.Score}</strong><small>{H(a.Name)} — {H(b.Name)}</small></div>
                <b>{winsA} : {winsB}</b></div>
                """);
        }
        html.Append("<p>Команда 1 всегда слева, даже при смене сторон поля. Цвет отмечает победителя матча, серый — ничью. Победы подсчитаны по записанным результатам.</p>");
        if (complete)
            html.Append("<p>Лидеры вверху — футболисты сборных. В таблицах ниже у каждого участника суммируются действия всех футболистов, которыми он управлял. Для ИИ указаны отдельные футболисты.</p>");
        html.Append("</section></div>");
        for (int team = 0; team < 2; team++)
            SeriesPlayers(html, games, team, TeamName(team), penalties);
        return html.Append("</main></body></html>").ToString();
    }

    private static void Award(StringBuilder html, string title, string metric, MinibattleLeader[] leaders)
    {
        html.Append($"<section><h2>{title}</h2><small>{metric}</small>");
        if (leaders.Length == 0) html.Append("<p>Нет результативных действий</p>");
        foreach (var leader in leaders)
            html.Append($"""
                <div class="award {Side(leader.Team)}"><div><strong>{H(leader.Name)}</strong>
                <small>Команда {leader.Team + 1} · {H(leader.Club)}</small></div><b>{leader.Count}</b></div>
                """);
        html.Append("</section>");
    }

    private static void SeriesPlayers(StringBuilder html, MatchReport[] games, int team, string name, bool penalties)
    {
        // Count appearances once per game even if a controller played several positions.
        // An AI character slot has meaning only within its club.
        var players = games.SelectMany(g => g.Rows.Select(r => (g.Game, Club: g.Teams[r.Participant.Side], Who: r.Participant, r.Stats)))
            .Where(r => r.Club.Team == team)
            .GroupBy(r => (r.Who.Human, r.Who.Player, Club: r.Who.Human == 0 ? r.Club.TeamId : "",
                Character: r.Who.Human == 0 ? r.Who.Character : -1))
            .OrderByDescending(g => g.Sum(r => (long)r.Stats.Goals + r.Stats.Assists))
            .ThenByDescending(g => g.Sum(r => r.Stats.PossessionFrames));
        html.Append($"<section class=\"roster {Side(team)}\"><h2>{H(name)} <small>Вклад за серию</small></h2>");
        PlayerTable(html, false, penalties, series: true);
        foreach (var player in players)
        {
            var p = player.First();
            bool ai = p.Who.Human == 0;
            string label = H(ai ? p.Who.CharacterName : p.Who.Player);
            string clubs = string.Join(", ", player.Select(r => H(r.Club.Name)).Distinct());
            int appearances = player.Select(r => r.Game).Distinct().Count();
            string control = ai ? "ИИ" : $"P{p.Who.Human}";
            string detail = control == p.Who.Player ? clubs : $"{control} · {clubs}";
            html.Append($"<tr><th>{label}<small>{detail}</small></th><td>{appearances}</td>");
            PlayerCells(html, player.Select(r => r.Stats).ToArray(), false, penalties);
        }
        html.Append("</tbody></table></div></section>");
    }
}
