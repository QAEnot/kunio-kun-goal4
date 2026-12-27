using System.Text;
using Kunio.Game.Content.Packs;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal static partial class CombinationTrial
{
    private static string Name(string series) => series switch
    {
        "hard" => "Крутые · прежние старты",
        "control" => "Крутые · новые старты",
        "seven" => "Против ИИ 7",
        "practice" => "ИИ 8 против ИИ 8",
        _ => throw new ArgumentOutOfRangeException(nameof(series))
    };

    private record Clip(string Title, ushort Seed, int Side, int Candidate, long Steps, string Hash, int Seek, int? Split);
    private static Clip[] Checkpoints(ResolvedContent content, Training training, string dir, List<Result> results,
        CoachPlan[] policies, KeeperStudy.Pair[] study)
    {
        var before = results.Where(g => g.Candidate == 0).ToArray();
        var now = results.Where(g => g.Candidate == 1).ToArray();
        var alternatives = results.Where(g => g.Candidate == 2).ToDictionary(g => (g.Game.Seed, g.Side));
        var clips = new List<(string Title, Fixture Game, Review[] Feedback)>();
        var manifest = new List<Clip>();
        var page = Overview(results, study);
        Fixture Capture(Result g)
        {
            var f = g.Game;
            var plan = policies[g.Candidate];
            if (g.Opponent is "hard" or "control") return training.CaptureHard(g, plan);
            var rival = g.Opponent == "seven" ? policies[0] : policies[1];
            var game = new Fixture(content.Rom, f.Teams[0], f.Teams[1], f.Seed, f.Seconds);
            game.Play(g.Side == 0 ? plan : rival, g.Side == 1 ? plan : rival, capture: true);
            if (game.FinalHash != f.FinalHash || game.Steps != f.Steps) throw new InvalidOperationException("Checkpoint mismatch.");
            return game;
        }
        void Add(Result g, string title, Fixture game, int frame = -1, int? split = null)
        {
            string label = $"{title} · {Name(g.Opponent)} · {(g.Side == 0 ? "слева" : "справа")}";
            int seek = Math.Max(0, frame - 36);
            clips.Add((label, game, []));
            manifest.Add(new Clip(label, game.Seed, g.Side, g.Candidate, game.Steps, game.FinalHash.ToString("X16"), seek, split));
            if (frame >= 0) page.Append($"<a href='match-{clips.Count}.html#step={seek}'>{title} ↗</a>");
        }
        foreach (var g in now.Where(g => g.Game.Seed is 27002 or 19003))
            Add(g, "Смена сторон", Capture(g));
        // Compare two normal games, aligned on their first different input.
        var games = now.Where(g => g.Opponent != "practice").ToArray();
        var changed = games.Where(g => g.Game.FinalHash != alternatives[(g.Game.Seed, g.Side)].Game.FinalHash)
            .OrderByDescending(g => g.Game.Skills.Teams[g.Side].TestsCost).ThenByDescending(g => g.Game.Skills.Teams[g.Side].TestsScored).First();
        var plain = alternatives[(changed.Game.Seed, changed.Side)];
        var with = Capture(changed);
        var without = Capture(plain);
        var diff = with.FirstDifference(without);
        page.Append($"<h2>Одно начало, два решения</h2><p>В обоих матчах совпали все нажатия за первые {diff.Step} шагов. Ссылки открывают один и тот же момент перед первым отличием в нажатиях. В обоих матчах действуют обычные правила.</p><nav>");
        Add(changed, "С целевыми ударами", with, diff.Frame, diff.Step);
        Add(plain, "Без целевых ударов", without, diff.Frame, diff.Step);
        page.Append("</nav><h2>Эпизоды в матчах</h2><nav>");
        foreach (string key in new[] { "Высокий прыжок и удар", "Сближение и удар в прыжке" })
        {
            var example = (from g in now
                           from item in g.Game.Skills.Links
                           where item.Name == key && (item.Player & 1) == g.Side
                           let shot = g.Game.Audit.Shots[g.Side].First(s => s.Step == item.Step && s.Player == item.Player)
                           orderby shot.Outcome == "goal" descending, shot.HighGoal descending
                           select (g, item)).FirstOrDefault();
            if (example.g == null) continue;
            var f = Capture(example.g);
            Add(example.g, key, f, f.Skills.Links.First(l => l.Step == example.item.Step && l.Name == key).Frame);
        }
        void Cost(string title, Func<KeeperStudy.Pair, bool> predicate)
        {
            var row = study.FirstOrDefault(p => predicate(p) && !manifest.Any(c => c.Seed == p.Seed));
            if (row == null) return;
            var g = games.Single(g => g.Game.Seed == row.Seed && g.Side == row.Side);
            var f = Capture(g);
            Add(g, title, f, f.Skills.Costs.First(c => c.Step == row.Contact.Step && c.Side == g.Side).Frame);
        }
        Cost("Гол после ловли обычного удара", p => p.Contact.Targeted && p.Contact.Kind == "normal" && p.Scored && !p.WithoutCost);
        Cost("Гол после ловли супера", p => p.Contact.Targeted && p.Contact.Kind == "super" && p.Scored && !p.WithoutCost);
        Cost("Гол только в лабораторной копии", p => !p.Scored && p.WithoutCost);
        page.Append("</nav><p>Здесь показаны только исходные матчи. Ссылки на эпизоды с потерей сил открываются перед ловлей. Лабораторные копии исключены из зачёта и повторов.</p>");
        foreach (var (key, sign, label) in new[] { ("practice", 1, "Тренировка"), ("control", 0, "Ничья"), ("control", -1, "Поражение") })
        {
            var g = now.FirstOrDefault(r => r.Opponent == key && Math.Sign(r.Diff) == sign && !manifest.Any(c => c.Seed == r.Game.Seed));
            if (g != null) Add(g, label, Capture(g));
        }
        page.Append("<h2 id='watch'>Полные матчи</h2><p>Откройте схему с перемоткой или запустите соответствующий match-N.cmd из папки отчёта. Play.cmd запускает игру с 11 ботами.</p>");
        new Report(dir, content, training).WriteCheckpoints(page, clips.ToArray(), now, before, Name);
        return manifest.ToArray();
    }

    private static StringBuilder Overview(List<Result> results, KeeperStudy.Pair[] study)
    {
        var page = Report.Heading().Append("""
            <small>ТРЕНЕР 08 &nbsp; / &nbsp; 6 × 6</small><h1>Прыжок, удар и следующая атака</h1>
            <nav><a href="#cost">Цена ловли</a><a href="#watch">Повторы</a><a href="shots.html">Карты ударов</a>
            <a href="study.json">Данные о ловле</a><a href="run.json">Протокол</a></nav>
            <p>Два тайма по 120 игровых секунд на сухом грунте. Сборные меняются сторонами при одинаковых стартах.
            Восьмая версия после ухода от соперника переходит к прыжку, подводит мяч ближе и раньше начинает замах у игроков с высоким прыжком.</p>
            <section><table><tr><th>Соперник</th><th>Тактика</th><th>Победы</th><th>Ничьи</th><th>Поражения</th><th>Голы</th><th>Доля побед</th></tr>
            """);
        foreach (var group in results.GroupBy(r => (r.Opponent, r.Candidate)))
        {
            var s = Summary.From(group);
            string label = group.Key.Candidate switch { 0 => "ИИ 7", 1 => "ИИ 8", _ => "ИИ 8 без целевых ударов" };
            string rate = (100.0 * s.Wins / group.Count()).ToString("F2").Replace('.', ',');
            page.Append($"<tr><td>{Name(s.Opponent)}</td><td>{label}</td><td>{s.Wins}</td><td>{s.Draws}</td><td>{s.Losses}</td>" +
                $"<td>{s.Scored}–{s.Conceded}</td><td><strong>{rate}%</strong></td></tr>");
        }
        var games = results.Where(r => r.Candidate == 1 && r.Opponent != "practice").ToArray();
        var records = games.Select(r => r.Game.Skills.Teams[r.Side]).ToArray();
        var plain = results.Where(g => g.Candidate == 2).ToDictionary(g => (g.Game.Seed, g.Side));
        Result Alternative(Result r) => plain[(r.Game.Seed, r.Side)];
        var onlyWith = games.Count(g => g.Diff > 0 && Alternative(g).Diff <= 0);
        var onlyWithout = games.Count(g => g.Diff <= 0 && Alternative(g).Diff > 0);
        page.Append("""
            </table></section><h2>Завершение атак</h2>
            <p>Только выпущенные мячи после команды на удар в воздухе. В последнем столбце учтены прямые голы с этого удара.</p>
            <section><table><tr><th>Связка</th><th>Удары</th><th>Голы</th></tr>
            """);
        var combinations = from game in games
                           from link in game.Game.Skills.Links
                           where (link.Player & 1) == game.Side
                           let shot = game.Game.Audit.Shots[game.Side].First(s => s.Player == link.Player && s.Step == link.Step)
                           group shot by link.Name;
        foreach (var group in combinations)
            page.Append($"<tr><td>{group.Key}</td><td>{group.Count()}</td><td>{group.Count(s => s.Outcome == "goal")}</td></tr>");
        page.Append($"""
            </table></section><h2 id="cost">Мешает ли потеря сил следующему сейву?</h2>
            <p>На {games.Length} одинаковых стартах только с целевыми ударами удалось выиграть {onlyWith} матчей, только без них — {onlyWithout}.
            При отключении тактики игроки по-прежнему бьют по воротам и могут выбрать тот же удар.</p>
            <p>В {games.Length} матчах ИИ 8 нанёс {records.Sum(t => t.TestsReleased)} целевых ударов. Из них {records.Sum(t => t.TestsScored)} завершились голом сразу,
            {records.Sum(t => t.TestsCaught)} вратарь взял в руки, в {records.Sum(t => t.TestsCost)} случаях у него уменьшился запас сил.</p>
            <p>По каждой выбранной ловле проследили две копии одного матча. Во второй вернули вратарю только потерю сил за шаг ловли.
            Сравниваем, забила ли атакующая команда первой за следующие 600 шагов (30 секунд при 20 шагах в секунду) до конца тайма.
            Одновременный контакт с игроком тоже может стоить сил. Целевые удары могут входить и в первую строку.</p>
            <section><table><tr><th>Ловли с потерей сил</th><th>Пар</th><th>Гол в игре</th><th>С возвратом сил</th><th>Только в игре</th><th>Только в копии</th></tr>
            """);
        void Row(string label, IEnumerable<KeeperStudy.Pair> subset)
        {
            var s = subset.ToArray();
            page.Append($"<tr><td>{label}</td><td>{s.Length}</td><td>{s.Count(p => p.Scored)}</td><td>{s.Count(p => p.WithoutCost)}</td>" +
                $"<td>{s.Count(p => p.Scored && !p.WithoutCost)}</td><td>{s.Count(p => !p.Scored && p.WithoutCost)}</td></tr>");
        }
        Row("Первая за матч у соперника", study.Where(p => p.First));
        Row("Из них обычные удары", study.Where(p => p.First && p.Contact.Kind == "normal"));
        Row("Из них суперы", study.Where(p => p.First && p.Contact.Kind == "super"));
        Row("Все целевые", study.Where(p => p.Contact.Targeted));
        return page.Append("</table></section><p>Потеря сил при ловле и выбор удара — разные вопросы. Для оценки самой тактики сравните ИИ 8 с той же версией без целевых ударов в верхней таблице.</p>");
    }
}
