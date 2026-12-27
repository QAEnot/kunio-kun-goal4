using System.Net;
using System.Text;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal static partial class VarietyTrial
{
    private sealed record Clip(string Title, string Opponent, ushort Seed, int Side, int Candidate, long Steps,
        string Hash, int Seek, int? Second);

    private static string Name(string key) => key switch
    {
        "hard" => "Крутые · архив А", "control" => "Крутые · архив Б",
        "fresh" => "Крутые · новые старты", "rain" => "Крутые · мокрая трава",
        "sand" => "Крутые · песок и ветер", "mirror" => "Крутые · одинаковые составы",
        "twelve" => "Против Прайма 12", "prime" => "Прайм 13 с обеих сторон",
        _ => throw new ArgumentOutOfRangeException(nameof(key))
    };

    private static bool Dry(Result g) => g.Opponent is "hard" or "control" or "fresh";
    private static IEnumerable<ShotAudit.Attempt> Shots(Result g) => g.Game.Audit.Shots[g.Side];
    private static IEnumerable<ShotAudit.Attempt> Against(Result g) => g.Game.Audit.Shots[1 - g.Side];
    private static IEnumerable<VarietyAudit.Opening> Starts(Result g) => g.Game.Variety!.Openings.Where(o => o.Side == g.Side);
    private static bool Low(Result g, ShotAudit.Attempt shot, int[] high) =>
        (high[g.Game.Teams[g.Side]] & (1 << shot.Character)) == 0;
    private static string Rate(int n, int total) =>
        total == 0 ? "—" : (100.0 * n / total).ToString("F1").Replace('.', ',') + "%";

    private static void Tables(StringBuilder page, List<Result> results, Strings text, int[] high)
    {
        page.Append("""
            <small>ПРАЙМ 13 &nbsp; / &nbsp; 6 × 6</small><h1>Суперы, розыгрыш и игра на отскоке</h1>
            <nav><a href="#events">Эпизоды</a><a href="#games">Матчи</a><a href="shots.html">Карты ударов</a>
            <a href="run.json">Протокол</a></nav>
            <p>Обе версии играют одними и теми же составами на одинаковых стартах за обе стороны. Два тайма по 120 игровых секунд.
            В матчах двух новых команд считаем результат левой стороны.</p>
            <section><table><tr><th>Серия</th><th>Прайм</th><th>В</th><th>Н</th><th>П</th>
            <th>Голы</th><th>Победы</th><th>Суперы / удары</th><th>Доля</th><th>Голы с суперов</th></tr>
            """);
        foreach (var group in results.GroupBy(r => (r.Opponent, r.Candidate)))
        {
            var s = Summary.From(group);
            var shots = group.SelectMany(Shots).ToArray();
            int supers = shots.Count(a => a.Kind == "super");
            page.Append($"<tr><td>{Name(s.Opponent)}</td><td>{12 + group.Key.Candidate}</td>" +
                $"<td>{s.Wins}</td><td>{s.Draws}</td><td>{s.Losses}</td><td>{s.Scored}–{s.Conceded}</td>" +
                $"<td>{Rate(s.Wins, group.Count())}</td><td>{supers} / {shots.Length}</td><td>{Rate(supers, shots.Length)}</td>" +
                $"<td>{shots.Count(a => a.Kind == "super" && a.Outcome == "goal")}</td></tr>");
        }
        page.Append("""
            </table></section><h2>Что изменилось на сухом поле</h2>
            <p>Первые три серии против «Крутых». Отдельно считаем удары игроков без навыка «Высокий прыжок»,
            персональные суперы и два общих вида, зависящих от зоны удара. Один удар учитывается один раз в момент выпуска.</p>
            <section><table><tr><th>Прайм</th><th>Без высокого прыжка</th><th>Персональные</th>
            <th>Вблизи №1</th><th>Издали №2</th><th>Пас на нападающего</th><th>На второго центра</th></tr>
            """);
        var dry = results.Where(Dry).GroupBy(g => g.Candidate).ToArray();
        foreach (var group in dry)
        {
            var shots = group.SelectMany(Shots).ToArray();
            var low = group.SelectMany(g => Shots(g).Where(a => Low(g, a, high))).ToArray();
            var starts = group.SelectMany(Starts).ToArray();
            page.Append($"<tr><td>{12 + group.Key}</td><td>{low.Count(a => a.Kind == "super")} / {low.Length}</td>" +
                $"<td>{shots.Count(a => a.Super > 2)}</td><td>{shots.Count(a => a.Super == 1)}</td><td>{shots.Count(a => a.Super == 2)}</td>" +
                $"<td>{starts.Count(o => o.Receiver / 2 == 1)}</td><td>{starts.Count(o => o.Receiver / 2 == 2)}</td></tr>");
        }
        page.Append("""
            </table></section><p>Два последних столбца показывают, кто первым коснулся мяча после паса с центра.
            Ниже приведены исходы суперов по нашим воротам. Последний столбец учитывает голы со всех добиваний в течение 40 шагов,
            включая обычные удары.</p>
            <section><table><tr><th>Прайм</th><th>Ловля</th><th>Отбивание</th><th>Отскок</th><th>Гол с супера</th><th>Гол с добивания</th></tr>
            """);
        foreach (var group in dry)
        {
            var shots = group.SelectMany(Against).Where(a => a.Kind == "super").ToArray();
            page.Append($"<tr><td>{12 + group.Key}</td><td>{shots.Count(a => a.Outcome == "catch")}</td>" +
                $"<td>{shots.Count(a => a.Reason == "deflect")}</td><td>{shots.Count(a => a.Reason == "rebound")}</td>" +
                $"<td>{shots.Count(a => a.Outcome == "goal")}</td><td>{group.SelectMany(Against).Count(a => a.FollowUp && a.Outcome == "goal")}</td></tr>");
        }
        page.Append("""
            </table></section><h2>Все сборные</h2><p>По 12 матчей каждой версии за сборную против такого же состава на уровне «Крутые».
            В столбцах показаны суперы и общее число ударов. Выборка по одной команде небольшая.</p>
            <section><table><tr><th>Команда</th><th>Прайм 12</th><th>Прайм 13</th></tr>
            """);
        for (int i = 0; i < high.Length; i++)
        {
            page.Append($"<tr><td>{WebUtility.HtmlEncode(text[$"team.{i}"])}</td>");
            for (int v = 0; v < 2; v++)
            {
                var shots = results.Where(g => g.Opponent == "mirror" && g.Game.Teams[g.Side] == i && g.Candidate == v)
                    .SelectMany(Shots).ToArray();
                page.Append($"<td>{shots.Count(a => a.Kind == "super")} / {shots.Length}</td>");
            }
            page.Append("</tr>");
        }
        page.Append("</table></section>");
    }

    private static Result Capture(ResolvedContent content, Result g)
    {
        var f = g.Game;
        var rival = g.Opponent switch { "twelve" => Plans[0], "prime" => Plans[1], _ => null };
        int cpu = rival == null ? 1 - g.Side : -1;
        rival ??= CoachPlan.Initial;
        var game = new Fixture(content.Rom, f.Teams[0], f.Teams[1], f.Seed, f.Seconds, f.Weather) { Variety = new VarietyAudit() };
        game.Play(g.Side == 0 ? Plans[1] : rival, g.Side == 1 ? Plans[1] : rival, true, cpu,
            cpu >= 0 ? BotSpeed.Hard : BotSpeed.Normal);
        if (game.FinalHash != f.FinalHash || game.Steps != f.Steps)
            throw new InvalidOperationException("Checkpoint mismatch.");
        return g with { Game = game };
    }

    private static Clip[] Checkpoints(ResolvedContent content, Training training, string dir, List<Result> results, int[] high)
    {
        var now = results.Where(g => g.Candidate == 1).ToArray();
        var games = new List<(string Title, Fixture Game, Review[] Feedback)>();
        var clips = new List<Clip>();
        var page = Report.Heading();
        Tables(page, results, Strings.Create("ru", content.Text), high);
        page.Append("<h2 id='events'>Эпизоды</h2><nav>");

        void Add(string title, Func<Result, int?> frame, Func<Result, int?>? other = null)
        {
            var found = now.FirstOrDefault(g => clips.All(c => c.Seed != g.Game.Seed) && frame(g) != null &&
                (other == null || other(g) != null));
            if (found == null) return;
            var g = Capture(content, found);
            var f = g.Game;
            int seek = Math.Max(0, frame(g)!.Value - 32);
            int? second = other == null ? null : Math.Max(0, other(g)!.Value - 32);
            string label = $"{title} · Прайм 13 {(g.Side == 0 ? "слева" : "справа")}";
            if (title != Name(g.Opponent)) label += $" · {Name(g.Opponent)}";
            var reviews = Enumerable.Range(0, 2).Select(s => Review.Learn(s == g.Side || g.Opponent == "prime" ? Plans[1] : Plans[0],
                f.Stats[s], f.Stats[1 - s], 0, f.Audit.Shots[s], f.Audit.Shots[1 - s])).ToArray();
            games.Add((label, f, reviews));
            clips.Add(new Clip(label, g.Opponent, f.Seed, g.Side, 1, f.Steps, f.FinalHash.ToString("X16"), seek, second));
            page.Append($"<a href='match-{clips.Count}.html#step={seek}'>{title} ↗</a>");
            if (second != null) page.Append($"<a href='match-{clips.Count}.html#step={second}'>Второй розыгрыш ↗</a>");
        }

        Add("Обычный прыжок · персональный супер", g => Shots(g).FirstOrDefault(a =>
            a.Super > 2 && a.Move == 0x37 && Low(g, a, high) && a.Outcome == "goal")?.Frame);
        Add("Высокий прыжок", g => Shots(g).FirstOrDefault(a => a.Super > 2 && !Low(g, a, high) && a.Outcome == "goal")?.Frame);
        Add("Ближний супер", g => Shots(g).FirstOrDefault(a => a.Super == 1 && a.Outcome == "goal")?.Frame);
        Add("Дальний супер", g => Shots(g).FirstOrDefault(a => a.Super == 2 && a.Outcome == "goal")?.Frame);
        Add("Два выхода с центра", g => Starts(g).FirstOrDefault(o => o.Receiver / 2 == 1 && o.Next == "Super")?.Frame,
            g => Starts(g).FirstOrDefault(o => o.Receiver / 2 == 2 && o.Next == "Pass")?.Frame);
        Add("Отбивание супера", g => Against(g).FirstOrDefault(a => a.Kind == "super" && a.Reason == "deflect")?.EndFrame);
        Add("Опасное добивание", g => Against(g).FirstOrDefault(a => a.FollowUp && a.Outcome == "goal")?.Frame);
        Add("Подбор нападающего", g => g.Game.Variety!.Pickups.FirstOrDefault(p => (p.Player & 1) == g.Side &&
            Shots(g).Any(a => a.Player == p.Player && a.Step >= p.Step && a.Step < p.Step + 36 && a.Outcome == "goal"))?.Frame);
        foreach (string key in new[] { "rain", "sand", "prime", "twelve" })
            Add(Name(key), g => g.Opponent == key ? Shots(g).FirstOrDefault(a =>
                a.Kind == "super" && a.Outcome == "goal" && (key != "sand" || a.Super == 1))?.Frame : null);
        Add("Поражение", g => Dry(g) && g.Diff < 0 ? 0 : null);
        page.Append("</nav><h2 id='games'>Полные матчи</h2><p>Откройте схему для перемотки или запустите соответствующий match-N.cmd в папке отчёта.</p>");
        new Report(dir, content, training).WriteCheckpoints(page, games.ToArray(), now, results.Where(g => g.Candidate == 0).ToArray(), Name);
        return clips.ToArray();
    }
}
