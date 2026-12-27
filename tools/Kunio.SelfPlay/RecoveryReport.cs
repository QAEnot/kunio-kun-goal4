using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal static partial class RecoveryTrial
{
    private record Clip(string Title, ushort Seed, int Side, int Candidate, long Steps, string Hash, int Seek);

    private static string Name(string series) => series switch
    {
        "hard" => "Крутые · прежние старты",
        "control" => "Крутые · новые старты",
        "nine" => "Прежний Прайм",
        _ => throw new ArgumentOutOfRangeException(nameof(series))
    };

    private static Clip[] Checkpoints(ResolvedContent content, Training training, string dir, List<Result> results,
        Fixture[] drills)
    {
        var before = results.Where(g => g.Candidate == 0).ToArray();
        var now = results.Where(g => g.Candidate == 1).ToArray();
        var clips = new List<(string Title, Fixture Game, Review[] Feedback)>();
        var manifest = new List<Clip>();
        var page = Report.Heading().Append("""
            <small>ПРАЙМ 10 &nbsp; / &nbsp; 6 × 6</small><h1>Игра на выходе и подъём после нырка</h1>
            <nav><a href="#examples">Эпизоды</a><a href="#watch">Полные матчи</a><a href="shots.html">Карты ударов</a>
            <a href="run.json">Протокол</a></nav>
            <p>Обе версии играют за каждую из двух сборных на одинаковых стартах против «Крутых».
            Разница в силе составов до 10%. Два тайма по 120 игровых секунд на сухом поле. Ничья входит в общее число игр.</p>
            <section><table><tr><th>Соперник</th><th>Прайм</th><th>Победы</th><th>Ничьи</th><th>Поражения</th><th>Голы</th><th>Доля побед</th></tr>
            """);
        foreach (var group in results.GroupBy(r => (r.Opponent, r.Candidate)))
        {
            var s = Summary.From(group);
            string rate = (100.0 * s.Wins / group.Count()).ToString("F2").Replace('.', ',');
            page.Append($"<tr><td>{Name(s.Opponent)}</td><td>{group.Key.Candidate + 9}</td><td>{s.Wins}</td><td>{s.Draws}</td>" +
                $"<td>{s.Losses}</td><td>{s.Scored}–{s.Conceded}</td><td><strong>{rate}%</strong></td></tr>");
        }
        page.Append("""
            </table></section><h2>Что изменилось в игре против «Крутых»</h2>
            <p>Выход засчитан при пересечении линии штрафной в открытой игре. Отдельно показаны выходы с мячом.
            Долгий подъём означает больше 12 шагов лёжа или в ползании после приземления. Отсчёт прерывается при остановке игры.</p>
            <section><table><tr><th>Прайм</th><th>Выходы</th><th>С мячом</th><th>Шагов снаружи с мячом</th>
            <th>Приземления</th><th>Долгие подъёмы</th><th>Среднее число шагов лёжа</th><th>Повторные нырки</th></tr>
            """);
        foreach (var group in results.Where(g => g.Opponent != "nine").GroupBy(g => g.Candidate))
        {
            var t = group.Select(Stats).ToArray();
            int landings = t.Sum(x => x.Landings);
            double mean = (double)t.Sum(x => x.ProneSteps) / Math.Max(1, landings);
            page.Append($"<tr><td>{group.Key + 9}</td><td>{t.Sum(x => x.Exits)}</td><td>{t.Sum(x => x.CarryExits)}</td>" +
                $"<td>{t.Sum(x => x.OutsideWithBall)}</td><td>{landings}</td><td>{t.Sum(x => x.Long)}</td>" +
                $"<td>{mean:F1}</td><td>{t.Sum(x => x.Repeats)}</td></tr>");
        }
        page.Append("</table></section><h2 id='examples'>Эпизоды</h2><nav>");

        void Add(Result g, string title, string? key = null)
        {
            var f = g.Game;
            bool cpu = g.Opponent != "nine";
            var plan = Plans[g.Candidate];
            var rival = cpu ? CoachPlan.Initial : Plans[0];
            var game = new Fixture(content.Rom, f.Teams[0], f.Teams[1], f.Seed, f.Seconds) { Recovery = new RecoveryAudit() };
            game.Play(g.Side == 0 ? plan : rival, g.Side == 1 ? plan : rival, capture: true,
                cpu: cpu ? 1 - g.Side : -1, level: cpu ? BotSpeed.Hard : BotSpeed.Normal);
            if (game.FinalHash != f.FinalHash || game.Steps != f.Steps) throw new InvalidOperationException("Checkpoint mismatch.");
            string label = $"{title} · Прайм {g.Candidate + 9} {(g.Side == 0 ? "слева" : "справа")} · {Name(g.Opponent)}";
            int seek = key == null ? 0 : Math.Max(0, game.Recovery.Frames[(g.Side, key)] - 32);
            var reviews = Enumerable.Range(0, 2).Select(s => Review.Learn(s == g.Side ? plan : rival, game.Stats[s],
                game.Stats[1 - s], 0, game.Audit.Shots[s], game.Audit.Shots[1 - s])).ToArray();
            clips.Add((label, game, reviews));
            manifest.Add(new Clip(label, game.Seed, g.Side, g.Candidate, game.Steps, game.FinalHash.ToString("X16"), seek));
            if (key != null) page.Append($"<a href='match-{clips.Count}.html#step={seek}'>{title} ↗</a>");
        }

        bool Unused(Result g) => manifest.All(c => c.Seed != g.Game.Seed);
        void Example(IEnumerable<Result> games, string key, string title, Func<RecoveryAudit.Side, bool> condition)
        {
            var example = games.FirstOrDefault(g => Unused(g) && condition(Stats(g)));
            if (example != null) Add(example, title, key);
        }
        Example(before, "exit", "Раньше · выход с мячом", t => t.CarryExits > 0);
        Example(now, "release", "Теперь · ввод мяча", t => t.Releases > 0);
        Example(before, "crawl", "Раньше · ползание", t => t.Long > 0);
        Example(now, "rise", "Теперь · быстрый подъём", t => t.PromptRises > 0 && t.Long == 0);
        Example(now, "run", "Бег вратаря", t => t.Runs > 0);
        Example(now, "repeat", "Повторный нырок", t => t.Repeats > 0);
        Example(now, "jump", "Уход от отбора", t => t.JumpsAway > 0);
        page.Append("</nav>");
        foreach (var (key, sign, label) in new[] { ("nine", 1, "Две версии"), ("control", 0, "Ничья"), ("control", -1, "Поражение") })
        {
            var g = now.FirstOrDefault(r => r.Opponent == key && Math.Sign(r.Diff) == sign && Unused(r));
            if (g != null) Add(g, label);
        }
        var danger = drills.Where(f => f.Drill!.Frame >= 0).ToArray();
        page.Append($"""
            <h2>Под давлением у линии</h2><p>Отдельное упражнение вне зачёта. В {drills.Length} матчах двух прежних команд
            новый Прайм может один раз принять управление вратарём у линии до потери владения или на 40 шагов.
            Таких эпизодов — {danger.Length}. Прыжков с мячом — {danger.Count(f => f.Drill!.Jumped)},
            из них высоких — {danger.Count(f => f.Drill!.High)}. После прыжка выполнено передач или ударов — {danger.Count(f => f.Drill!.Released)}.</p><nav>
            """);
        foreach (var group in danger.Where(f => f.Drill!.Released).GroupBy(f => f.Drill!.High))
        {
            var game = group.First();
            var drill = game.Drill!;
            string label = "Упражнение · " + (drill.High ? "высокий прыжок" : "прыжок") +
                (drill.Side == 0 ? " слева" : " справа");
            int seek = Math.Max(0, drill.Frame - 32);
            clips.Add((label, game, []));
            manifest.Add(new Clip(label, game.Seed, drill.Side, -1, game.Steps, game.FinalHash.ToString("X16"), seek));
            page.Append($"<a href='match-{clips.Count}.html#step={seek}'>{label} ↗</a>");
        }
        page.Append("""
            </nav><h2 id="watch">Полные матчи</h2><p>Откройте схему с перемоткой или запустите соответствующий match-N.cmd из папки отчёта.
            Play.cmd запускает игру с 11 ботами. Под названием сборной открываются разбор игры и составы по таймам.</p>
            """);
        new Report(dir, content, training).WriteCheckpoints(page, clips.ToArray(), now, before, Name);
        return manifest.ToArray();
    }
}
