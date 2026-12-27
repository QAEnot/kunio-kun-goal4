using System.Text;
using Kunio.Game.Content.Packs;

namespace Kunio.SelfPlay;

internal static partial class DefenceTrial
{
    private sealed record Clip(string Title, string Opponent, ushort Seed, int Side, int Candidate, long Steps, string Hash, int Seek);

    private static string Label(int v) => v switch { 0 => "Прайм 11", 1 => "Прайм 12", _ => "11 + новый прыжок" };

    private static string Rate(int n, int total) =>
        total == 0 ? "—" : (100.0 * n / total).ToString("F2").Replace('.', ',') + "%";

    private static void Tables(StringBuilder page, List<Result> results)
    {
        page.Append("""
            <small>ПРАЙМ 12 &nbsp; / &nbsp; 6 × 6</small><h1>Выход из обороны и защита от суперов</h1>
            <nav><a href="#events">Эпизоды</a><a href="#games">Матчи</a><a href="shots.html">Карты ударов</a>
            <a href="run.json">Протокол</a></nav>
            <p>Прайм 12 учитывает, успеет ли соперник сблизиться с получателем длинного паса, страхует по центру
            и меняет момент прыжка при супере прямо на вратаря. Вариант «11 + новый прыжок» меняет только решение вратаря.</p>
            <p>Команды с разницей в силе до 10% играют с обеих сторон по два тайма по 120 игровых секунд.
            Первые две серии повторяют старты Прайма 11. Третья серия использует другие стартовые числа.
            Мокрая трава, песок и очные матчи идут отдельно.</p>
            <section><table><tr><th>Серия</th><th>Вариант</th><th>Победы</th><th>Ничьи</th><th>Поражения</th>
            <th>Голы</th><th>Доля побед</th><th>Суперы соперника</th><th>Голы с них</th></tr>
            """);
        foreach (var group in results.GroupBy(r => (r.Opponent, r.Candidate)))
        {
            var s = Summary.From(group);
            var shots = group.SelectMany(Against).Where(a => a.Kind == "super").ToArray();
            page.Append($"<tr><td>{Name(s.Opponent)}</td><td>{Label(group.Key.Candidate)}</td>" +
                $"<td>{s.Wins}</td><td>{s.Draws}</td><td>{s.Losses}</td><td>{s.Scored}–{s.Conceded}</td>" +
                $"<td>{Rate(s.Wins, group.Count())}</td><td>{shots.Length}</td><td>{shots.Count(a => a.Outcome == "goal")}</td></tr>");
        }
        page.Append("""
            </table></section><h2>Передачи со своей половины</h2>
            <p>Все три сухие серии против «Крутых». Считаем каждый пас из своей половины по роли в момент передачи.
            Перехват означает первое касание соперника. Давление при выпуске — соперник в пределах 45 пикселей по игровой оценке расстояния.
            Гол после потери учитываем в пределах 75 шагов после последнего перехвата до возврата владения или остановки игры.</p>
            <section><table><tr><th>Позиция</th><th>Версия</th><th>Пасы</th><th>Точные</th><th>Под давлением</th>
            <th>Перехваты</th><th>Голы после потери</th></tr>
            """);
        string[] roles = ["Полузащитник", "Защитник", "Вратарь"];
        var dry = results.Where(g => DryHard(g) && g.Candidate < 2).GroupBy(g => g.Candidate).ToArray();
        for (int p = 3; p < 6; p++)
            foreach (var group in dry)
            {
                var passes = group.SelectMany(Exits).Where(e => e.Player / 2 == p).ToArray();
                page.Append($"<tr><td>{roles[p - 3]}</td><td>{Label(group.Key)}</td><td>{passes.Length}</td>" +
                    $"<td>{Rate(passes.Count(Received), passes.Length)}</td><td>{passes.Count(e => e.Pressure <= 45)}</td>" +
                    $"<td>{passes.Count(Cut)}</td><td>{passes.Count(e => e.Goal >= 0)}</td></tr>");
            }
        page.Append("""
            </table></section><h2>Защита команды</h2>
            <p>На сухом поле считаем все прямые голы с суперов, в том числе с добиваний. Доля реализации включает блоки и промахи.
            Для расстановки считаем долю шагов открытой игры, когда двое партнёров ближе 24 пикселей по горизонтали
            и 16 по вертикали к третьему полевому или все пять полевых на одной половине.</p>
            <section><table><tr><th>Версия</th><th>Пропущено</th><th>Голы с суперов</th><th>Реализация суперов</th>
            <th>Трое рядом</th><th>Пятеро на одной половине</th></tr>
            """);
        foreach (var group in dry)
        {
            var t = group.Select(g => g.Game.Zones!.Teams[g.Side]).ToArray();
            var shots = group.SelectMany(Against).Where(a => a.Kind == "super").ToArray();
            int goals = shots.Count(a => a.Outcome == "goal"), open = t.Sum(x => x.Open);
            page.Append($"<tr><td>{Label(group.Key)}</td><td>{group.Sum(g => g.Them.Goals)}</td>" +
                $"<td>{goals} / {shots.Length}</td><td>{Rate(goals, shots.Length)}</td>" +
                $"<td>{Rate(t.Sum(x => x.Three), open)}</td><td>{Rate(t.Sum(x => x.SameHalf), open)}</td></tr>");
        }
        page.Append("</table></section>");
    }

    private static Clip[] Checkpoints(ResolvedContent content, Training training, string dir, List<Result> results)
    {
        var before = results.Where(g => g.Candidate == 0).ToArray();
        var now = results.Where(g => g.Candidate == 1).ToArray();
        var controls = before.ToDictionary(g => (g.Opponent, g.Game.Seed, g.Side));
        var games = new List<(string Title, Fixture Game, Review[] Feedback)>();
        var clips = new List<Clip>();
        var page = Report.Heading();
        Tables(page, results);
        page.Append("""
            <h2 id="events">Эпизоды</h2>
            <p>Пары начинаются с одинаковых составов и стартового числа. Для проверки прыжка у Прайма 11 меняется только
            решение вратаря. Первый отличающийся ввод в такой паре приходится на полёт супера.
            Для пары выходов из обороны совпадают игрок, шаг передачи и расстояние до ближайшего соперника.
            Расстановка других игроков к этому моменту уже может различаться.</p><nav>
            """);

        void Add(Result g, Fixture f, string title, int frame)
        {
            string label = $"{title} · {Label(g.Candidate)} {(g.Side == 0 ? "слева" : "справа")} · {Name(g.Opponent)}";
            int seek = Math.Max(0, frame - 36);
            var reviews = Enumerable.Range(0, 2).Select(s => Review.Learn(s == g.Side ? Plans[g.Candidate] : Plans[0],
                f.Stats[s], f.Stats[1 - s], 0, f.Audit.Shots[s], f.Audit.Shots[1 - s])).ToArray();
            games.Add((label, f, reviews));
            clips.Add(new Clip(label, g.Opponent, f.Seed, g.Side, g.Candidate, f.Steps, f.FinalHash.ToString("X16"), seek));
            if (frame > 0) page.Append($"<a href='match-{clips.Count}.html#step={seek}'>{title} ↗</a>");
        }

        bool Unused(Result g) => clips.All(c => c.Seed != g.Game.Seed);
        void SuperPair(bool saved)
        {
            foreach (var g in results.Where(g => g.Candidate == 2 && Unused(g)))
            {
                var old = controls[(g.Opponent, g.Game.Seed, g.Side)];
                foreach (var shot in Against(old).Where(a => a.Kind == "super" &&
                    (saved ? a.Outcome == "goal" : a.Outcome is "catch" or "parry")))
                {
                    if (!Against(g).Any(a => a.Step == shot.Step && a.Super == shot.Super &&
                        (saved ? a.Outcome is "catch" or "parry" : a.Outcome == "goal"))) continue;
                    var left = Capture(content, old);
                    var right = Capture(content, g);
                    var (step, frame) = left.FirstDifference(right);
                    if (step <= shot.Step || step > shot.EndStep) continue;
                    Add(old, left, saved ? "Супер · был гол" : "Обратный пример · сейв", frame);
                    Add(g, right, saved ? "Тот же супер · сейв" : "Обратный пример · гол", frame);
                    return;
                }
            }
        }
        SuperPair(true);
        SuperPair(false);

        // Compare equal release times and nearest-opponent distances. Unlike
        // the isolated keeper tests, outfield movement can already differ.
        foreach (var g in now.Where(g => DryHard(g) && Unused(g)))
        {
            var old = controls[(g.Opponent, g.Game.Seed, g.Side)];
            var lost = Exits(old).FirstOrDefault(e => e.Goal >= 0 && Exits(g).Any(x =>
                x.Step == e.Step && x.Player == e.Player && x.Pressure == e.Pressure && Received(x)));
            if (lost == null) continue;
            var left = Capture(content, old);
            var right = Capture(content, g);
            int Release(Fixture f) => f.Zones!.Exits.First(e => e.Step == lost.Step && e.Player == lost.Player).Frame;
            Add(old, left, "Выход · перехват и гол", Release(left));
            Add(g, right, "Выход · мяч у партнёра", Release(right));
            break;
        }
        bool ShortExit(ZoneAudit.Exit e) => e.Player / 2 == 4 && e.Pressure <= 45 && Received(e);
        var defender = now.FirstOrDefault(g => DryHard(g) && Unused(g) && Exits(g).Any(ShortExit));
        if (defender != null)
        {
            var f = Capture(content, defender);
            var pass = f.Zones!.Exits.First(e => (e.Player & 1) == defender.Side && ShortExit(e));
            Add(defender, f, "Пас защитника под давлением", pass.Frame);
        }
        foreach (var (key, label) in new[] { ("fresh", "Сейв на новом старте"), ("rain", "Сейв на траве"),
                     ("sand", "Сейв на песке"), ("eleven", "Сейв против Прайма 11") })
        {
            var g = now.FirstOrDefault(g => g.Opponent == key && Unused(g) &&
                Against(g).Any(a => a.Kind == "super" && a.Outcome == "catch"));
            if (g == null) continue;
            var game = Capture(content, g);
            Add(g, game, label, game.Audit.Shots[1 - g.Side].First(a => a.Kind == "super" && a.Outcome == "catch").Frame);
        }
        foreach (var (diff, label) in new[] { (0, "Ничья"), (-1, "Поражение") })
        {
            var g = now.FirstOrDefault(g => DryHard(g) && Unused(g) && Math.Sign(g.Diff) == diff);
            if (g != null) Add(g, Capture(content, g), label, 0);
        }
        page.Append("""
            </nav><h2 id="games">Полные матчи</h2>
            <p>Схема позволяет перемотать матч. Для просмотра в клиенте запустите соответствующий match-N.cmd из папки отчёта.
            Внутри карточек команд находятся составы и статистика игроков.</p>
            """);
        new Report(dir, content, training).WriteCheckpoints(page, games.ToArray(), now, before, Name);
        return clips.ToArray();
    }
}
