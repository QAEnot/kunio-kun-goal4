using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace Kunio.Game.Content.Statistics;

/// <summary>One offline page per match. Only local templates supply markup, styles and file names.</summary>
public static partial class MatchHtml
{
    private static string Mode(string mode) => mode switch
    {
        "career" => "Карьера", "penaltyTournament" => "Пенальти", _ => "Минибаттл"
    };

    public static string Save(string root, MatchReview review, DateTime localTime)
    {
        var match = review.Report;
        if (!MatchReview.Valid(match)) throw new ArgumentException("Expected a finished match.", nameof(review));
        string stamp = localTime.ToString("dd_MM_yyyy_HH_mm_ss", CultureInfo.InvariantCulture);
        string name = $"{Mode(match.Mode).ToLowerInvariant()}_{stamp}_{match.MatchId[..8]}";
        return WritePage(root, name, Render(review, localTime));
    }

    private static string WritePage(string root, string name, string html)
    {
        string directory = Path.Combine(root, "reports");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, name + ".html");
        string temp = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temp, html);
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
        return path;
    }

    private static string H(string text) => WebUtility.HtmlEncode(text);
    private static string Clock(long seconds) => $"{seconds / 60}:{seconds % 60:00}";
    private static long Percent(long n, long total) => (100 * n + total / 2) / total;
    private static string Side(int side) => side == 0 ? "home" : "away";
    private static string Name(Participant p, bool includePlayer = true)
    {
        int number = p.MatchNumber ?? p.Shirt;
        string character = p.CharacterName == $"#{number}" ? "" : " " + H(p.CharacterName);
        return (!includePlayer || p.Human == 0 ? "" : H(p.Player) + " · ") + $"№{number}{character}";
    }

    private static StringBuilder Header(string left, string right, int a, int b, string title, string caption, DateTime time) =>
        new($"""
            <!doctype html>
            <html lang="ru"><head><meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'">
            <title>{H(left)} {a} : {b} {H(right)} · {title}</title><style>{Styles}</style></head>
            <body><main>
            <header><div class="meta"><strong>КУНИО / ФУТБОЛ</strong><span>{caption}</span>
            <time>{time:dd.MM.yyyy · HH:mm}</time></div>
            <h1><span class="home">{H(left)}</span><b>{a} : {b}</b><span class="away">{H(right)}</span></h1>
            """);

    private static string Render(MatchReview review, DateTime time)
    {
        var match = review.Report;
        var left = match.Teams[0];
        var right = match.Teams[1];
        bool tournament = match.Mode == "penaltyTournament";
        bool penalties = tournament || match.Shootout || match.Teams.Any(t => t.Stats.PenaltyMode.Attempts > 0);
        var html = Header(left.Name, right.Name, left.Score, right.Score, Mode(match.Mode),
            $"{Mode(match.Mode)} · Матч №{match.Game}", time);
        html.Append("</header><div class=\"grid\">");

        if (!tournament)
        {
            var a = left.Stats;
            var b = right.Stats;
            html.Append("<section><h2>Сравнение команд</h2>");
            Possession(html, a.PossessionFrames, b.PossessionFrames);
            Bar(html, "Удары", a.Shots, b.Shots);
            if (!review.Truncated)
            {
                int Scored(int side) => review.Events.Count(e => e.Event == "goal" && e.Shot != null && e.Detail == side);
                Conversion(html, "Реализация ударов", Scored(0), a.Shots, Scored(1), b.Shots);
            }
            Bar(html, "Промахи", a.Missed, b.Missed);
            Bar(html, "Пасы", a.Passes, b.Passes);
            Bar(html, "Голевые пасы", a.Assists, b.Assists);
            Bar(html, "Блоки", a.Blocks, b.Blocks);
            Bar(html, "Сейвы вратаря", a.Caught.Total + a.Deflected.Total, b.Caught.Total + b.Deflected.Total);
            Bar(html, "Угловые", a.Corners, b.Corners);
            Bar(html, "Фолы", a.Fouls, b.Fouls);
            html.Append($"<p>Время с мячом — {Clock(a.PossessionMs / 1000)} и {Clock(b.PossessionMs / 1000)}. Доли рассчитаны только за время контроля мяча.</p>");
            if (!review.Truncated)
                html.Append("<p>В реализацию входят только голы с зарегистрированных ударов. Автоголы исключены.</p>");
            html.Append("<details><summary>Защита и стандарты</summary>");
            Bar(html, "Удары в блок", a.BlockedByOpponent, b.BlockedByOpponent);
            Bar(html, "Поймано", a.Caught.Total, b.Caught.Total);
            Bar(html, "Отбито", a.Deflected.Total, b.Deflected.Total);
            Bar(html, "Автоголы", a.OwnGoals, b.OwnGoals);
            Bar(html, "Фолы в штрафной", a.PenaltyFouls, b.PenaltyFouls);
            Bar(html, "Ауты", a.ThrowIns, b.ThrowIns);
            Bar(html, "От ворот", a.GoalKicks, b.GoalKicks);
            html.Append("</details></section>");
            Timeline(html, review, false);
        }
        if (penalties)
        {
            var a = left.Stats.PenaltyMode;
            var b = right.Stats.PenaltyMode;
            html.Append("<section><h2>Пенальти</h2>");
            Bar(html, "Попытки", a.Attempts, b.Attempts);
            Bar(html, "Голы", a.Goals, b.Goals);
            Conversion(html, "Реализация", a.Goals, a.Attempts, b.Goals, b.Attempts);
            Bar(html, "Промахи", a.Missed, b.Missed);
            Bar(html, "Попытки отбиты", a.AttemptsSaved, b.AttemptsSaved);
            Bar(html, "Удары", a.Shots, b.Shots);
            Bar(html, "Поймано", a.Caught, b.Caught);
            Bar(html, "Отбито", a.Deflected, b.Deflected);
            html.Append("<p>В одной попытке может быть несколько ударов и сейвов. Реализация считается по попыткам.</p></section>");
            Timeline(html, review, true);
        }
        html.Append("</div>");
        foreach (var team in match.Teams)
            Players(html, team, match.Rows.Where(r => r.Participant.Side == team.Side).ToArray(), tournament, penalties);
        return html.Append("</main></body></html>").ToString();
    }

    private static void Possession(StringBuilder html, long a, long b)
    {
        long total = a + b;
        long share = total > 0 ? Percent(a, total) : 0;
        Bar(html, "Владение", a, b, total == 0 ? "—" : $"{share}%", total == 0 ? "—" : $"{100 - share}%");
    }

    private static void Conversion(StringBuilder html, string label, int goalsA, int attemptsA, int goalsB, int attemptsB)
    {
        static string Rate(int goals, int attempts) => attempts > 0 ? $"{Percent(goals, attempts)}%" : "—";
        html.Append($"<div class=\"metric rate\"><b>{Rate(goalsA, attemptsA)}</b>{label}<b>{Rate(goalsB, attemptsB)}</b></div>");
    }

    private static void Bar(StringBuilder html, string label, long a, long b, string? left = null, string? right = null)
    {
        html.Append($"<div class=\"metric\"><b>{left ?? a.ToString()}</b>{label}<b>{right ?? b.ToString()}</b></div>");
        html.Append("<div class=\"bar\">");
        if (a + b > 0) html.Append($"<i style=\"flex:{a}\"></i><i style=\"flex:{b}\"></i>");
        html.Append("</div>");
    }

    private static void Timeline(StringBuilder html, MatchReview review, bool shootout)
    {
        var players = review.Report.Rows.ToDictionary(r => r.Participant.Id, r => r.Participant);
        string Actor(int? id) => id.HasValue && players.TryGetValue(id.Value, out var p) ? Name(p) : "—";
        var score = new int[2];
        int count = 0;
        html.Append(shootout ? "<section><h2>Ход серии</h2>" : "<section><h2>Как менялся счёт</h2>");
        if (review.Truncated) html.Append("<p>Журнал неполный. Промежуточный счёт скрыт.</p>");
        foreach (var e in review.Events)
        {
            if (shootout ? e.Event is not ("shootoutGoal" or "shootoutSaved" or "shootoutMiss")
                         : e.Event is not ("goal" or "ownGoal")) continue;
            bool goal = e.Event is "goal" or "ownGoal" or "shootoutGoal";
            int side = goal && e.Detail is 0 or 1 ? e.Detail.Value :
                players.TryGetValue(e.Actor ?? -1, out var actor) ? actor.Side ^ (e.Event == "ownGoal" ? 1 : 0) : 0;
            if (goal) score[side]++;
            count++;
            string when = shootout ? "Пен." : $"Т{e.Half} · {Clock(e.ClockSeconds)}";
            string result = e.Event switch
            {
                "ownGoal" => "Автогол", "shootoutMiss" => "Мимо", "shootoutSaved" => "Сейв",
                _ => e.Shot switch { "super" => "Суперудар", "passShot" => "Пас-удар", _ => "Гол" }
            };
            string assist = e.Event == "goal" && e.Other.HasValue ? " · Пас от " + Actor(e.Other) : "";
            string current = review.Truncated ? "—" : $"{score[0]} : {score[1]}";
            html.Append($"<div class=\"event {Side(side)}\"><time>{when}</time><div><strong>{Actor(e.Actor)}</strong><small>{result}{assist}</small></div><b>{current}</b></div>");
        }
        if (count == 0) html.Append("<p>В журнале нет " + (shootout ? "завершённых попыток." : "голов.") + "</p>");
        if (!shootout && count > 0) html.Append("<p>Указано время до конца тайма. Цвет отмечает команду, которой засчитан гол.</p>");
        html.Append("</section>");
    }

    private static void Players(StringBuilder html, SideReport team, Row[] rows, bool tournament, bool penalties)
    {
        html.Append($"<section class=\"roster {Side(team.Side)}\"><h2>{H(team.Name)} <small>Вклад игроков</small></h2>");
        // Keep each controller's total across substitutions. Split AI players by character.
        var players = rows.GroupBy(r => (r.Participant.Human, r.Participant.Player,
                Character: r.Participant.Human == 0 ? r.Participant.Character : -1))
            .OrderByDescending(g => g.Sum(r => (long)r.Stats.Goals + r.Stats.Assists + r.Stats.PenaltyMode.Goals))
            .ThenByDescending(g => g.Sum(r => r.Stats.PossessionFrames));
        PlayerTable(html, tournament, penalties);
        foreach (var group in players)
        {
            var p = group.First().Participant;
            var positions = group.Select(r => r.Participant).Select(who =>
            {
                string role = who.Role switch { "GK" => "ВР", "DF" => "ЗАЩ", "MF" => "ПЗ", "FW" => "НАП", _ => "" };
                return (p.Human == 0 ? "" : Name(who, false) + " ") + role;
            }).Distinct();
            html.Append($"<tr><th>{(p.Human == 0 ? Name(p) : H(p.Player))}<small>{(p.Human == 0 ? "ИИ · " : "")}{string.Join(" · ", positions)}</small></th>");
            PlayerCells(html, group.Select(r => r.Stats).ToArray(), tournament, penalties);
        }
        html.Append("</tbody></table></div></section>");
    }

    private static void PlayerTable(StringBuilder html, bool tournament, bool penalties, bool series = false)
    {
        html.Append("<div class=\"scroll\"><table><thead><tr><th>Игрок</th>");
        if (series) html.Append("<th>Игры</th>");
        if (!tournament)
            html.Append("<th>Голы</th><th>Голевые пасы</th><th>Удары</th><th>Пасы</th><th>С мячом</th><th>Блоки</th><th>Сейвы</th><th>Фолы</th>");
        if (penalties) html.Append("<th>Пенальти<br>голы / попытки</th><th>Сейвы<br>в серии</th>");
        html.Append("</tr></thead><tbody>");
    }

    private static void PlayerCells(StringBuilder html, Counters[] stats, bool tournament, bool penalties)
    {
        void Cell(long n) => html.Append(n == 0 ? "<td class=\"zero\">0</td>" : $"<td>{n}</td>");
        if (!tournament)
        {
            Cell(stats.Sum(s => (long)s.Goals));
            Cell(stats.Sum(s => (long)s.Assists));
            Cell(stats.Sum(s => (long)s.Shots));
            Cell(stats.Sum(s => (long)s.Passes));
            html.Append($"<td>{Clock(stats.Sum(s => s.PossessionMs) / 1000)}</td>");
            Cell(stats.Sum(s => (long)s.Blocks));
            Cell(stats.Sum(s => (long)s.Caught.Total + s.Deflected.Total));
            Cell(stats.Sum(s => (long)s.Fouls));
        }
        if (penalties)
        {
            html.Append($"<td>{stats.Sum(s => (long)s.PenaltyMode.Goals)} / {stats.Sum(s => (long)s.PenaltyMode.Attempts)}</td>");
            Cell(stats.Sum(s => (long)s.PenaltyMode.Caught + s.PenaltyMode.Deflected));
        }
        html.Append("</tr>");
    }

    private const string Styles = """
        *{box-sizing:border-box}
        body{margin:0;background:#eef2f6;color:#12233e;font:16px/1.45 "Segoe UI",Arial,sans-serif;font-variant-numeric:tabular-nums}
        main{max-width:1080px;padding:24px;margin:auto}
        .home{--team:#007a71;--light:#63f1c7}
        .away{--team:#bf491c;--light:#ffab70}
        header,section{border-radius:16px;padding:24px;background:white;box-shadow:0 2px 6px #1027460c;min-width:0}
        header{background:#10233f;color:white}
        .meta,h2,.metric{display:flex;align-items:center;justify-content:space-between;gap:8px}
        .meta{flex-wrap:wrap;font-size:14px;color:#d4deed}
        .meta strong{letter-spacing:2px;color:white}
        h1{display:grid;grid-template-columns:1fr auto 1fr;align-items:center;text-align:center;gap:12px;margin:18px 0 6px;font-size:clamp(18px,3vw,34px);line-height:1.15}
        h1 span{overflow-wrap:anywhere;color:var(--light)}
        h1 b{font-size:clamp(32px,6vw,68px);white-space:nowrap}
        .grid{display:grid;grid-template-columns:1fr 1fr;gap:16px;margin-top:16px;align-items:start}
        .record{text-align:center;color:#d4deed;margin-top:12px}
        .warning{margin-top:16px;background:#fff3dd}
        .awards{display:grid;grid-template-columns:repeat(3,1fr);gap:16px;margin-top:16px}
        .awards h2{margin-bottom:4px}
        .award,.fixture{display:grid;align-items:center;gap:10px;border-left:4px solid var(--team);padding:4px 0 4px 12px;margin-top:14px;break-inside:avoid}
        .award{grid-template-columns:1fr auto}
        .award b,.fixture b{color:var(--team);white-space:nowrap;font-size:19px}
        .award div,.fixture div{overflow-wrap:anywhere;min-width:0}
        .fixture{grid-template-columns:50px 1fr auto}
        .draw{--team:#697a8e}
        .labels{color:#52637b;font-size:14px;border-color:transparent}
        h2{margin:0 0 20px;font-size:22px;line-height:1.2;overflow-wrap:anywhere}
        .metric{font-size:15px}
        .metric b{font-size:17px}
        .rate{background:#edf3f7;border-radius:6px;padding:7px;margin-bottom:12px}
        .bar{display:flex;border-radius:4px;overflow:hidden;height:7px;margin:5px 0 13px;background:#edf1f5;gap:2px}
        i:first-child{background:#008378}
        i:last-child{background:#dc602d}
        p,small,time,thead{font-size:14px;color:#52637b;font-weight:400}
        p{margin:18px 0 0}
        .meta time{color:inherit}
        summary{cursor:pointer;color:#1c537c;font-weight:600;margin-top:16px}
        details[open] summary{margin-bottom:14px}
        .event{display:grid;grid-template-columns:auto 1fr auto;align-items:center;gap:14px;padding:5px 0 5px 12px;border-left:4px solid var(--team);margin-bottom:12px;break-inside:avoid}
        .event strong{overflow-wrap:anywhere}
        small{display:block}
        .event b{font-size:18px;color:var(--team);white-space:nowrap}
        .roster{margin-top:16px}
        .roster h2{color:var(--team)}
        .scroll{overflow-x:auto}
        table{width:100%;border-collapse:collapse;text-align:center}
        th,td{padding:10px 8px}
        thead{background:#f2f5f9}
        tbody tr{border-bottom:1px solid #e6ebf0;break-inside:avoid}
        th:first-child{text-align:left;min-width:150px;max-width:265px;overflow-wrap:anywhere}
        .zero{color:#697a8e}
        tbody tr:hover{background:#f5f9fc}
        @media screen and (max-width:780px){
          main{padding:10px}
          header,section{padding:16px}
          .grid,.awards{grid-template-columns:1fr}
          h1{gap:6px}
          .meta strong{width:100%}
          .event{gap:8px}
          th:first-child{position:sticky;left:0;background:white;min-width:110px;max-width:130px}
        }
        @media print{
          body{background:white;font-size:12px}
          main{padding:0}
          header,section{padding:12px;box-shadow:none;border:1px solid #ccc}
          header,h1 span,.meta,.meta strong,.meta time,.record{background:white;color:#10233f}
          .grid{grid-template-columns:1fr 1fr}
          .bar,.event{print-color-adjust:exact}
          th,td{padding:5px 3px}
          .scroll{overflow:visible}
          th:first-child{min-width:80px}
          h2{break-after:avoid}
        }
        @media screen and (max-width:380px){h1 span{font-size:16px}}
        """;
}
