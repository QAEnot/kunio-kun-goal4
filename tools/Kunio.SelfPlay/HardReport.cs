using System.Text;

namespace Kunio.SelfPlay;

internal sealed partial class Report
{
    internal StringBuilder HardPage(Result[] test, Result[] before, Summary[] candidates, int winner, int count, int target)
    {
        static string Pct(int won, int total) => (100.0 * won / total).ToString("F2",
            System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + "%";
        var fresh = test.Where(g => g.Opponent == "fresh").ToArray();
        int wins = fresh.Count(g => g.Diff > 0);
        var page = Heading().Append($$"""
            <small>ТРЕНЕР 06 &nbsp; / &nbsp; 6 × 6</small>
            <h1>{{Pct(wins, fresh.Length)}} побед на новых стартах</h1>
            <p>Против «Крутых» выиграно <strong>{{wins}} из {{fresh.Length}}</strong> матчей.
            Для цели 90% нужно не менее {{target}} побед в каждой из двух серий. Ничья остаётся в числе сыгранных матчей.</p>
            <br><nav><a href="#watch">Смотреть повторы ↓</a><a href="shots.html">Карта ударов ↗</a>
            <a href="#teams">По сборным</a><a href="#practice">Отбор тактики</a><a href="run.json">Протокол</a></nav>
            <h2>Проверка против «Крутых»</h2>
            <p>Два тайма по 120 игровых секунд на сухом грунте. Сборные с разницей рейтинга до 10%.
            Каждая пара играет дважды с одного старта, меняясь управлением. Состав и тактику соперника определяет сама игра.
            В зачёт идут все матчи. Настройки тренера зафиксированы до проверки.</p>
            """);
        void Start(string label) => page.Append($"<section><table><tr><th>{label}</th><th>Матчи</th><th>Победы</th><th>Ничьи</th><th>Поражения</th><th>Мячи</th><th>Победы, %</th></tr>");
        void Row(string label, Summary t)
        {
            int n = t.Wins + t.Draws + t.Losses;
            page.Append($"<tr><td>{label}</td><td>{n}</td><td>{t.Wins}</td><td>{t.Draws}</td><td>{t.Losses}</td>" +
                $"<td>{t.Scored}–{t.Conceded}</td><td><strong>{Pct(t.Wins, n)}</strong></td></tr>");
        }
        void End() => page.Append("</table></section>");
        Start("Серия");
        foreach (var g in test.GroupBy(g => g.Opponent))
        {
            string label = HardTrial.HardName(g.Key);
            var baseline = before.Where(b => b.Opponent == g.Key).ToArray();
            if (baseline.Length > 0) Row(label + " · ИИ 5", Summary.From(baseline));
            Row(label + " · ИИ 6", Summary.From(g));
        }
        End();
        page.Append("""
            <p>В двух последних строках дополнительные проверки. В первой обе стороны играют одной сборной.
            Во второй все 12 позиций управляются двумя версиями тренера.</p>
            <h2>Новые старты по сериям и сторонам</h2>
            """);
        Start("Старт");
        foreach (var group in fresh.GroupBy(g => g.Game.Seed / 1000))
            Row($"{group.Key}000–{group.Key}059", Summary.From(group));
        for (int s = 0; s < 2; s++)
            Row(s == 0 ? "ИИ слева" : "ИИ справа", Summary.From(fresh.Where(g => g.Side == s)));
        End();
        page.Append("""
            <h2>Как изменилась игра</h2>
            <p>Полевые игроки снова набирают скорость двойным нажатием направления. Нападающий открывается перед вратарём.
            Когда партнёр отпускает мяч, нападающий может пойти в нырок. В таблице показаны все начатые нырки команды, включая неудачные.</p>
            <p>Добивание здесь означает следующий удар соперника в течение двух игровых секунд после отбивания.
            Учитываются прямые голы с таких ударов. Обе версии прошли те же 480 новых стартов.</p>
            <section><table><tr><th>Тренер</th><th>Нырки</th><th>Мячи</th><th>Удары соперника</th><th>Дали добить</th><th>Голы с добиваний в наши ворота</th></tr>
            """);
        void Actions(string label, Result[] games)
        {
            var attempts = games.SelectMany(g => g.Game.Audit.Shots[1 - g.Side]).ToArray();
            var follow = attempts.Where(a => a.FollowUp).ToArray();
            page.Append($"<tr><td>{label}</td><td>{games.Sum(g => g.Us.Players.Sum(p => p.Dives))}</td>" +
                $"<td>{games.Sum(g => g.Us.Goals)}–{games.Sum(g => g.Them.Goals)}</td>" +
                $"<td>{attempts.Length}</td><td>{follow.Length}</td><td>{follow.Count(a => a.Outcome == "goal")}</td></tr>");
        }
        Actions("Версия 5", before.Where(g => g.Opponent == "fresh").ToArray());
        Actions("Версия 6", fresh);
        End();
        page.Append("<h2 id='teams'>Результаты по сборным</h2>");
        foreach (string id in new[] { "fresh", "mirrorHard" })
        {
            var games = test.Where(g => g.Opponent == id);
            page.Append($"<h3>{HardTrial.HardName(id)}</h3>");
            Start("Сборная ИИ 6");
            foreach (var group in games.GroupBy(g => g.Game.Teams[g.Side]).OrderBy(g => g.Key))
                Row(Html(Name(group.Key)), Summary.From(group));
            End();
        }
        page.Append($$"""
            <h2 id="practice">Отбор тактики</h2>
            <p>На соседних по рейтингу составах проверены пять вариантов. Сначала сравнивается число побед, затем число поражений и разность мячей.
            Для основных проверок выбраны другие пары. Всего в отчёте {{count}} матчей. Повторы не добавляют очков.</p>
            """);
        string[] labels = ["Версия 5", "Повторный разгон", "Разгон и перекрытие передачи",
            "Разгон и давление на вратаря", "Разгон и давление с учётом силы"];
        Start("Вариант");
        for (int i = 0; i < candidates.Length; i++) Row(labels[i] + (i == winner ? " ✓" : ""), candidates[i]);
        End();
        page.Append("""
            <p><a href="selection.jsonl">Отбор</a> · <a href="paired.jsonl">Основные проверки</a> · <a href="extra.jsonl">Другие матчи</a></p>
            <h2 id="watch">Контрольные точки</h2>
            <p>Откройте название матча для просмотра на схеме поля. Для просмотра в Godot запустите в этой папке
            <code>match-N.cmd</code> с нужным номером. Чтобы сыграть самому, запустите <code>Play.cmd</code>.</p>
            <p>Сначала показан первый матч отбора двух версий, затем обе стороны разных пар сборных из каждой новой серии.
            Отдельно можно сравнить обе версии на старте 60034, разобрать неудачные матчи и посмотреть очные встречи.</p>
            """);
        return page;
    }
}
