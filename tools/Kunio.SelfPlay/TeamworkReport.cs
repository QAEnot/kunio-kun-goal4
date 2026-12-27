using System.Text;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal static partial class TeamworkTrial
{
    private static string Name(string series) => series switch
    {
        "hard" => "Крутые · прежние старты",
        "control" => "Крутые · новые старты",
        "eight" => "Против ИИ 8",
        "practice" => "ИИ 9 против ИИ 9",
        _ => throw new ArgumentOutOfRangeException(nameof(series))
    };

    private record Clip(string Title, ushort Seed, int Side, int Candidate, long Steps, string Hash, int Seek);
    private record Attack(Result Game, TeamworkAudit.Play Play, string Outcome, bool ReturnGoal);

    private static IEnumerable<Attack> Attacks(IEnumerable<Result> games)
    {
        foreach (var g in games)
        {
            var shots = g.Game.Audit.Shots[g.Side];
            foreach (var p in g.Game.Teamwork!.Attacks[g.Side])
                yield return new Attack(g, p, shots.First(x => x.Step == p.Step).Outcome,
                    p.Return >= 0 && shots.First(x => x.Step == p.Return).Outcome == "goal");
        }
    }

    private static Clip[] Checkpoints(ResolvedContent content, Training training, string dir, List<Result> results,
        CoachPlan[] policies)
    {
        var before = results.Where(g => g.Candidate == 0).ToArray();
        var now = results.Where(g => g.Candidate == 1).ToArray();
        var clips = new List<(string Title, Fixture Game, Review[] Feedback)>();
        var manifest = new List<Clip>();
        var page = Overview(results);
        Fixture Capture(Result g)
        {
            var f = g.Game;
            bool cpu = g.Opponent is "hard" or "control";
            var plan = policies[g.Candidate];
            var rival = cpu ? CoachPlan.Initial : g.Opponent == "eight" ? policies[0] : policies[1];
            var game = new Fixture(content.Rom, f.Teams[0], f.Teams[1], f.Seed, f.Seconds) { Teamwork = new TeamworkAudit() };
            game.Play(g.Side == 0 ? plan : rival, g.Side == 1 ? plan : rival, capture: true,
                cpu: cpu ? 1 - g.Side : -1, level: cpu ? BotSpeed.Hard : BotSpeed.Normal);
            if (game.FinalHash != f.FinalHash || game.Steps != f.Steps) throw new InvalidOperationException("Checkpoint mismatch.");
            return game;
        }
        void Add(Result g, string title, Fixture game, int frame = -1)
        {
            string label = $"{title} · {Name(g.Opponent)} · {(g.Side == 0 ? "слева" : "справа")}";
            int seek = Math.Max(0, frame - 36);
            var reviews = Enumerable.Range(0, 2).Select(s => Review.Learn(policies[g.Candidate], game.Stats[s],
                game.Stats[1 - s], 0, game.Audit.Shots[s], game.Audit.Shots[1 - s])).ToArray();
            clips.Add((label, game, reviews));
            manifest.Add(new Clip(label, game.Seed, g.Side, g.Candidate, game.Steps, game.FinalHash.ToString("X16"), seek));
            if (frame >= 0) page.Append($"<a href='match-{clips.Count}.html#step={seek}'>{title} ↗</a>");
        }
        foreach (var g in now.Where(g => g.Game.Seed is 34002 or 21003))
            Add(g, "Смена сторон", Capture(g));
        var attacks = Attacks(now.Where(g => g.Opponent != "practice")).ToArray();
        void Example(string title, Func<Attack, bool> condition)
        {
            var a = attacks.FirstOrDefault(x => condition(x) && manifest.All(c => c.Seed != x.Game.Game.Seed));
            if (a == null) return;
            var game = Capture(a.Game);
            Add(a.Game, title, game, game.Teamwork!.Attacks[a.Game.Side].First(p => p.Step == a.Play.Step).Frame);
        }
        page.Append("<h2>Ключевые эпизоды</h2><nav>");
        Example("Нырок и гол с добивания", a => a.Play.Timed && a.Play.Trio && a.ReturnGoal);
        Example("Трое в атаке и гол", a => a.Play.Trio && a.ReturnGoal);
        Example("Прыжок под отскок и удар", a => a.Play.Aerial && a.Play.JumpPad >= 0 && a.Play.StrikePad >= 0);
        Example("Нырок и гол первым ударом", a => a.Play.Timed && a.Outcome == "goal");
        Example("Другой центровой забивает с лёта", a => a.Play.Aerial && a.ReturnGoal);
        Example("Нападающий делает нырок, вратарь ловит", a => a.Play.Timed && a.Outcome == "catch");
        Example("Прыжок без добивания", a => a.Play.JumpPad >= 0 && a.Play.Return < 0);
        Example("Добивание без гола", a => a.Play.Trio && !a.ReturnGoal);
        page.Append("</nav><h2>Одна расстановка, два решения</h2><p>Обе ссылки открывают момент перед первым отличием в нажатиях.</p><nav>");
        var changed = now.First(g => g.Opponent == "control" && manifest.All(c => c.Seed != g.Game.Seed)
            && before.Any(b => b.Game.Seed == g.Game.Seed && b.Side == g.Side && b.Game.FinalHash != g.Game.FinalHash));
        var prior = before.Single(b => b.Game.Seed == changed.Game.Seed && b.Side == changed.Side);
        var old = Capture(prior);
        var updated = Capture(changed);
        int frame = updated.FirstDifference(old).Frame;
        Add(prior, "ИИ 8", old, frame);
        Add(changed, "ИИ 9", updated, frame);
        page.Append("</nav>");
        foreach (var (key, sign, label) in new[] { ("practice", 1, "Тренировка"), ("control", 0, "Ничья"), ("control", -1, "Поражение") })
        {
            var g = now.FirstOrDefault(r => r.Opponent == key && Math.Sign(r.Diff) == sign && manifest.All(c => c.Seed != r.Game.Seed));
            if (g != null) Add(g, label, Capture(g));
        }
        page.Append("""
            <h2 id="watch">Полные матчи</h2><p>Откройте схему с перемоткой или запустите соответствующий match-N.cmd из папки отчёта.
            Play.cmd запускает игру с 11 ботами. Под названием каждой сборной можно раскрыть разбор её игры и состав по таймам.
            Рекомендации к следующей игре не меняют тактику посреди контрольной серии.</p>
            """);
        new Report(dir, content, training).WriteCheckpoints(page, clips.ToArray(), now, before, Name);
        return manifest.ToArray();
    }

    private static StringBuilder Overview(List<Result> results)
    {
        var page = Report.Heading().Append("""
            <small>ТРЕНЕР 09 &nbsp; / &nbsp; 6 × 6</small><h1>Удар, нырок и добивание</h1>
            <nav><a href="#attack">Игра в связке</a><a href="#watch">Повторы</a><a href="shots.html">Карты ударов</a>
            <a href="run.json">Протокол</a></nav>
            <p>Центровой готовит удар. Нападающий сближается с вратарём и ждёт вылета мяча для нырка.
            Второй центровой заходит сбоку и корректирует рывок по траектории отскока.</p>
            <p>Два тайма по 120 игровых секунд на сухом грунте. На каждом старте ИИ по очереди играет за обе сборные.
            Для отбора использованы отдельные 1 200 матчей. Ничья учитывается в общем числе игр.</p>
            <section><table><tr><th>Соперник</th><th>Тактика</th><th>Победы</th><th>Ничьи</th><th>Поражения</th><th>Голы</th><th>Доля побед</th></tr>
            """);
        foreach (var group in results.GroupBy(r => (r.Opponent, r.Candidate)))
        {
            var s = Summary.From(group);
            string rate = (100.0 * s.Wins / group.Count()).ToString("F2").Replace('.', ',');
            page.Append($"<tr><td>{Name(s.Opponent)}</td><td>ИИ {group.Key.Candidate + 8}</td><td>{s.Wins}</td><td>{s.Draws}</td><td>{s.Losses}</td>" +
                $"<td>{s.Scored}–{s.Conceded}</td><td><strong>{rate}%</strong></td></tr>");
        }
        page.Append("""
            </table></section><h2 id="attack">Как сыграли против «Крутых»</h2>
            <p>В каждой строке 960 игр на одних и тех же стартах. Для связки считаем только удары центровых.
            Нырок фиксируем по началу движения нападающего рядом с вратарём до завершения удара.
            Само движение ещё не доказывает, что вратарь потерял равновесие.</p>
            <section><table><tr><th>Тактика</th><th>Удары центровых</th><th>Нырки у вратаря</th><th>Отбито</th>
            <th>Добил партнёр в воздухе</th><th>Голы с этих добиваний</th></tr>
            """);
        var hard = results.Where(r => r.Opponent is "hard" or "control");
        foreach (var group in hard.GroupBy(g => g.Candidate))
        {
            var a = Attacks(group).ToArray();
            page.Append($"<tr><td>ИИ {group.Key + 8}</td><td>{a.Length}</td><td>{a.Count(x => x.Play.Dive >= 0)}</td>" +
                $"<td>{a.Count(x => x.Outcome == "parry")}</td><td>{a.Count(x => x.Play.Aerial)}</td>" +
                $"<td>{a.Count(x => x.Play.Aerial && x.ReturnGoal)}</td></tr>");
        }
        var plays = Attacks(hard.Where(g => g.Candidate == 1)).ToArray();
        return page.Append($"""
            </table></section><p>Добивание засчитано, если после отбития второй центровой первым коснулся мяча и пробил в воздухе
            за 40 шагов без промежуточной передачи или чужого касания.</p>
            <p>В ИИ 9 нападающий начал нырок в пределах шести шагов после специальной команды в {plays.Count(a => a.Play.Timed)} эпизодах.
            В {plays.Count(a => a.Play.Trio)} атаках второй центровой уже шёл на подбор в момент удара, а нападающий находился
            рядом с вратарём или начал силовой приём у ворот. В этих атаках центровой добил в воздухе и забил {plays.Count(a => a.Play.Trio && a.ReturnGoal)} раз.</p>
            """);
    }
}
