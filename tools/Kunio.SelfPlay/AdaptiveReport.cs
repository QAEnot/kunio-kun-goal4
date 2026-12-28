using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal static partial class AdaptiveTrial
{
    private static string Name(string key) => key switch
    {
        "old" => "Прайм 13", "hard" => "Крутые · сухое поле", "rain" => "Крутые · дождь",
        "sand" => "Крутые · песок и ветер", _ => throw new ArgumentOutOfRangeException(nameof(key))
    };

    private static IEnumerable<ShotAudit.Attempt> Shots(Result g) => g.Game.Audit.Shots[g.Side];
    private static IEnumerable<VarietyAudit.Opening> Starts(Result g) =>
        g.Game.Variety!.Openings.Where(o => o.Side == g.Side);

    private static void Checkpoints(ResolvedContent content, Training training, string dir, List<Result> results)
    {
        var before = results.Where(g => g.Candidate == 0).ToArray();
        var now = results.Where(g => g.Candidate == 1).ToArray();
        var page = Report.Heading();
        page.Append("""
            <small>ПРАЙМ 14 &nbsp; / &nbsp; ПРОВЕРКА 6 × 6</small><h1>От первого паса до добивания</h1>
            <nav><a href="#clips">Смотреть эпизоды</a><a href="shots.html">Карты ударов</a>
            <a href="run.json">Протокол</a></nav>
            <p>Пары близких по силе составов отличаются от тренировочных. Играем за обе стороны, по два тайма
            по 120 игровых секунд. В первой строке Прайм 13 играет сам с собой. Для каждого старта там один
            матч с точки зрения обеих команд. Серия Прайм 14 против Прайма 13 идёт отдельно.</p>
            <section><table><tr><th>Соперник</th><th>Прайм</th><th>В</th><th>Н</th><th>П</th>
            <th>Голы</th><th>Победы</th><th>Добили</th><th>Пропустили с добивания</th></tr>
            """);
        foreach (var group in results.GroupBy(r => (r.Opponent, r.Candidate)))
        {
            var s = Summary.From(group);
            string Follow(int side)
            {
                var shots = group.SelectMany(g => g.Game.Audit.Shots[g.Side ^ side]).Where(a => a.FollowUp).ToArray();
                return $"{shots.Count(a => a.Outcome == "goal")} из {shots.Length}";
            }
            page.Append($"<tr><td>{Name(s.Opponent)}</td><td>{13 + group.Key.Candidate}</td>" +
                $"<td>{s.Wins}</td><td>{s.Draws}</td><td>{s.Losses}</td><td>{s.Scored}–{s.Conceded}</td>" +
                $"<td>{100.0 * s.Wins / group.Count():F1}%</td><td>{Follow(0)}</td><td>{Follow(1)}</td></tr>");
        }
        page.Append("""
            </table></section>
            <p>Добивание здесь означает удар в течение 40 шагов после отбивания по журналу симулятора.
            Для каждой стороны показаны голы и число таких ударов. Ничья входит в общее число игр.</p>
            <h2>Как меняется решение</h2>
            <p>В трёх записях игроки занимали место под отскок ещё до удара. Например, 12 декабря на 22:22
            партнёр уже в штрафной в момент спасения вратаря. На 1:38:36 место под мячом первым занимает защитник.
            Просто бежать вдвоём в одну точку рискованно.</p>
            <p>Когда мяч у нападающего, один центр начинает движение по соседней полосе, второй остаётся на подстраховке.
            По 17 эпизодам с читаемой мини-картой получен ориентир для второго игрока в атаке. Это около 68% длины поля.
            После отбивания приоритет у фактической траектории. При потере мяча забег отменяется.</p>
            <p>При первом касании бот оценивает дистанцию до соперника. Когда места мало, может сразу перейти к удару.
            Гол повышает оценку комбинации, ранняя потеря снижает её сильнее, чем отражённый удар.
            Память об этих розыгрышах действует до перерыва. Параметры на время контрольной серии зафиксированы.</p>
            """);
        if (File.Exists(Path.Combine(dir, "..", "player-reviews", "index.html")))
        {
            page.Append("""
                <h2>Что посмотреть в записях игроков</h2>
                <p>Время ниже относится к исходному видео. Ссылки открывают короткие отрывки без звука.</p>
                <article><h3>Один бьёт, другой встречает отскок</h3>
                <p>В №292 после супера с центра соперник отбивает мяч вверх. Поддержка добегает к месту падения.
                На записях 12 и 19 декабря партнёр уже под ударом в момент первого спасения.
                В контрольном матче №3 центр успевает добить сразу после дальнего супера.</p>
                <nav><a href="../player-reviews/goals-vk292.mp4#t=180,192">№292 · 39:27</a>
                <a href="../player-reviews/goals-20261212.mp4#t=0,12">12 декабря · 22:22</a>
                <a href="../player-reviews/goals-20261219.mp4#t=360,372">19 декабря · 1:00:29</a></nav></article>
                <article><h3>Когда добивание срывается</h3>
                <p>В первом эпизоде защитник успевает занять позицию перед нападающим, пока вратарь возвращается в створ.
                Во втором вратарь переводит мяч за пределы поля. Ранний отход полузащитника в штрафную
                и изменение времени прыжка вратаря в тренировках не дали устойчивого выигрыша. Оставили прежнюю защиту.</p>
                <nav><a href="../player-reviews/defense-20261212.mp4#t=48,60">12 декабря · 1:38:36</a>
                <a href="../player-reviews/defense-20261212.mp4#t=36,48">12 декабря · 1:35:12</a></nav></article>
                <article><h3>Повторить успешный розыгрыш или сменить направление</h3>
                <p>Дважды короткий пас с центра и быстрый супер позволяют сравнять счёт.
                В контрольном матче №1 видно обратное. После первого спасения бот меняет розыгрыш,
                но и второй удар вратарь забирает. Перестройка сама по себе гола не гарантирует.</p>
                <nav><a href="../player-reviews/goals-20261212.mp4#t=216,228">12 декабря · 47:02</a>
                <a href="../player-reviews/goals-20261212.mp4#t=240,252">12 декабря · 48:51</a></nav></article>
                """);
        }
        page.Append("""
            <h2>Быстрые атаки с центра</h2>
            <p>Считаем розыгрыши, после которых в том же тайме в течение 100 шагов был нанесён результативный удар.
            В этот отрезок может попасть повторная атака после потери. Последняя колонка показывает часть этих голов.</p>
            <section><table><tr><th>Соперник</th><th>Прайм</th><th>Розыгрыши</th><th>С голом</th>
            <th>Из них с добивания</th></tr>
            """);
        foreach (var group in results.GroupBy(r => (r.Candidate, Old: r.Opponent == "old")))
        {
            int total = 0, goals = 0, rebounds = 0;
            foreach (var g in group)
                foreach (var opening in Starts(g))
                {
                    total++;
                    var shot = Shots(g).FirstOrDefault(a => a.Half == opening.Half && a.Step > opening.Step &&
                        a.Step - opening.Step <= 100 && a.Outcome == "goal");
                    if (shot == null) continue;
                    goals++;
                    if (shot.FollowUp) rebounds++;
                }
            string name = group.Key.Old ? Name("old") : "Крутые · все поля";
            page.Append($"<tr><td>{name}</td><td>{13 + group.Key.Candidate}</td><td>{total}</td><td>{goals}</td><td>{rebounds}</td></tr>");
        }
        page.Append("</table></section><h2 id='clips'>Контрольные эпизоды</h2>");
        var games = new List<(string Title, Fixture Game, Review[] Feedback)>();
        var used = new HashSet<int>();
        void Add(string title, Func<Result, int?> frame, Func<Result, int?>? next = null)
        {
            var found = now.FirstOrDefault(g => !used.Contains(g.Game.Seed) && frame(g) != null &&
                (next == null || next(g) != null));
            if (found == null) return;
            var f = found.Game;
            used.Add(f.Seed);
            var game = new Fixture(content.Rom, f.Teams[0], f.Teams[1], f.Seed, f.Seconds, f.Weather) { Variety = new VarietyAudit() };
            int cpu = found.Opponent == "old" ? -1 : 1 - found.Side;
            var other = cpu < 0 ? CoachPlan.Variety : CoachPlan.Initial;
            game.Play(found.Side == 0 ? CoachPlan.Adaptive : other, found.Side == 1 ? CoachPlan.Adaptive : other,
                true, cpu, cpu >= 0 ? BotSpeed.Hard : BotSpeed.Normal);
            if (game.FinalHash != f.FinalHash || game.Steps != f.Steps)
                throw new InvalidOperationException("Checkpoint mismatch.");
            var g = found with { Game = game };
            string label = $"{title} · Прайм 14 {(g.Side == 0 ? "слева" : "справа")} · {Name(g.Opponent)}";
            games.Add((label, game, []));
            string Link(int index, string caption) =>
                $"<a href='match-{games.Count}.html#step={Math.Max(index - 32, 0)}'>{caption} ↗</a>";
            page.Append($"<nav>{Link(frame(g)!.Value, label)}");
            if (next != null) page.Append(Link(next(g)!.Value, "Следующий розыгрыш"));
            page.Append("</nav>");
        }

        static int? Change(Result g, int offset)
        {
            var starts = Starts(g).ToArray();
            for (int i = 1; i < starts.Length; i++)
                if (starts[i].Half == starts[i - 1].Half && starts[i].Choice != starts[i - 1].Choice &&
                    starts[i].Step - starts[i - 1].Step > 100 &&
                    Shots(g).Any(s => s.Step > starts[i - 1].Step && s.Step <= starts[i - 1].Step + 60 &&
                        s.Outcome is "parry" or "catch" or "block") &&
                    !Shots(g).Any(s => s.Step > starts[i - 1].Step && s.Step <= starts[i - 1].Step + 100 && s.Outcome == "goal"))
                    return starts[i - 1 + offset].Frame;
            return null;
        }
        Add("Остановленная атака и смена варианта", g => Change(g, 0), g => Change(g, 1));
        Add("Под давлением без разбега", g => Starts(g).FirstOrDefault(o =>
            o.Choice == 0 && o.Finish == 1 && o.Next == "Super")?.Frame);
        Add("Второй удар после розыгрыша", g => Shots(g).FirstOrDefault(a => a.FollowUp &&
            a.Outcome == "goal" && Starts(g).Any(o => o.Step < a.Step && a.Step - o.Step <= 100))?.Frame);
        Add("Защита успела к отскоку", g => Shots(g).FirstOrDefault(a => a.AerialRecovery)?.EndFrame);
        Add("Проигранный подбор у своих ворот", g => g.Game.Audit.Shots[1 - g.Side]
            .FirstOrDefault(a => a.FollowUp && a.Outcome == "goal")?.Frame);
        Add("Поражение от Крутых", g => g.Opponent == "hard" && g.Diff < 0 ? 0 : null);
        foreach (string key in new[] { "rain", "sand" })
            Add("Удар в непогоду", g => g.Opponent == key ? Shots(g).FirstOrDefault(a => a.Outcome == "goal")?.Frame : null);
        page.Append("<h2>Матчи целиком</h2><p>Ниже есть схемы и статистика обеих команд. Файлы match-N.cmd рядом с отчётом запускают повторы в клиенте.</p>");
        new Report(dir, content, training).WriteCheckpoints(page, games.ToArray(), now, before, Name);
        Report.Launchers(dir, games.Count);
    }
}
