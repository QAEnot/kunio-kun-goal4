using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;

namespace Kunio.SelfPlay;

internal static partial class ZoneTrial
{
    private record Clip(string Title, ushort Seed, int Side, int Candidate, long Steps, string Hash, int Seek);

    private static string Name(string series) => series switch
    {
        "hard" => "Крутые · прежние старты",
        "control" => "Крутые · новые старты",
        "ten" => "Прежний Прайм",
        "corner" => "Корея · разбор угловых",
        "regular" => "Корея · обычная скорость",
        _ => throw new ArgumentOutOfRangeException(nameof(series))
    };

    private static Clip[] Checkpoints(ResolvedContent content, Training training, string dir, List<Result> results)
    {
        var before = results.Where(g => g.Candidate == 0).ToArray();
        var now = results.Where(g => g.Candidate == 1).ToArray();
        var clips = new List<(string Title, Fixture Game, Review[] Feedback)>();
        var manifest = new List<Clip>();
        var page = Report.Heading().Append("""
            <small>ПРАЙМ 11 &nbsp; / &nbsp; 6 × 6</small><h1>Расстановка, подбор и подкрутка</h1>
            <nav><a href="#examples">Эпизоды</a><a href="#watch">Полные матчи</a><a href="shots.html">Карты ударов</a>
            <a href="run.json">Протокол</a></nav>
            <p>Прайм 10 — предыдущая версия. Прайм 11 выбирает, кто первым встретит мяч, кто подстрахует и кто останется в своей зоне.
            Подкрутку обычных ударов и пасов-ударов бот уточняет в полёте. Два тайма по 120 игровых секунд на сухом поле.
            При сравнении против «Крутых» обе версии играют за обе сборные на одинаковых стартах. Разница в силе составов до 10%.</p>
            <section><table><tr><th>Соперник</th><th>Прайм</th><th>Победы</th><th>Ничьи</th><th>Поражения</th><th>Голы</th><th>Доля побед</th></tr>
            """);
        foreach (var group in results.Where(g => g.Opponent is "hard" or "control" or "ten").GroupBy(r => (r.Opponent, r.Candidate)))
        {
            var s = Summary.From(group);
            string rate = (100.0 * s.Wins / group.Count()).ToString("F2").Replace('.', ',');
            page.Append($"<tr><td>{Name(s.Opponent)}</td><td>{group.Key.Candidate + 10}</td><td>{s.Wins}</td><td>{s.Draws}</td>" +
                $"<td>{s.Losses}</td><td>{s.Scored}–{s.Conceded}</td><td><strong>{rate}%</strong></td></tr>");
        }
        page.Append("""
            </table></section><h2>Против «Крутых»</h2>
            <p>Считаем долю шагов открытой игры. Тесная группа — один полевой и два партнёра на расстоянии меньше 24 пикселей
            по горизонтали и 16 по вертикали. Удары после розыгрыша — первый удар в течение 90 шагов после возобновления игры.
            Промахи в сторону включают уход за боковую. Для оценки подкрутки отмечаем обычные удары и пасы-удары,
            во время которых бьющий нажимал только вверх или вниз. Это наблюдение за кнопками.</p>
            <section><table><tr><th>Прайм</th><th>Тесная группа</th><th>Пятеро на одной половине</th>
            <th>Силовые действия против группы</th><th>Вратарь · локоть</th><th>Вертикальное управление</th>
            <th>Мимо после розыгрыша</th></tr>
            """);
        foreach (var group in results.Where(g => g.Opponent is "hard" or "control").GroupBy(g => g.Candidate))
        {
            var t = group.Select(Stats).ToArray();
            string Rate(int n) => (100.0 * n / t.Sum(x => x.Open)).ToString("F2").Replace('.', ',') + "%";
            page.Append($"<tr><td>{group.Key + 10}</td><td>{Rate(t.Sum(x => x.Three))}</td><td>{Rate(t.Sum(x => x.SameHalf))}</td>" +
                $"<td>{t.Sum(x => x.CrowdActions)}</td><td>{t.Sum(x => x.Elbows)}</td><td>{t.Sum(x => x.Steered)}</td>" +
                $"<td>{t.Sum(x => x.OpeningWide)} / {t.Sum(x => x.Opening)}</td></tr>");
        }
        page.Append("""
            </table></section><h2>Передачи по позициям</h2>
            <p>Учитываем позицию в момент передачи, в том числе после перестановок в перерыве. Приём — следующее касание партнёра.
            Перехват — следующее касание соперника. Остальные передачи включают выходы за пределы поля и возвраты самому пасующему.
            В статистику входят подачи с угловых. Пасы-удары считаются ударами.</p>
            <section><table><tr><th>Позиция</th><th>Прайм</th><th>Передачи</th><th>Приём</th><th>Доля точных</th><th>Перехват</th></tr>
            """);
        string[] roles = ["Центр · верх", "Нападение", "Центр · низ", "Полузащита", "Защита", "Вратарь"];
        for (int p = 0; p < roles.Length; p++)
        {
            foreach (var group in results.Where(g => g.Opponent is "hard" or "control").GroupBy(g => g.Candidate))
            {
                var passes = group.Select(g => g.Game.Zones!.Distribution[2 * p + g.Side]).ToArray();
                int n = passes.Sum(t => t.Attempts), completed = passes.Sum(t => t.Completed);
                string rate = (100.0 * completed / Math.Max(1, n)).ToString("F1").Replace('.', ',');
                page.Append($"<tr><td>{roles[p]}</td><td>{group.Key + 10}</td><td>{n}</td><td>{completed}</td>" +
                    $"<td>{rate}%</td><td>{passes.Sum(t => t.Cut)}</td></tr>");
            }
        }
        page.Append("""
            </table></section><h2>Сенегал против Кореи</h2>
            <p>Обе команды играют на обычных геймпадах ИИ. Корея сохраняет прежнюю тактику. У Сенегала проверяются три варианта.
            В первой серии стандартные положения разыгрываются на скорости «Крутых», во второй — на обычной.
            Отмечаем суперы Кореи в течение 220 шагов от назначения углового. Их число зависит от того, удалось ли остановить первый удар.</p>
            <section><table><tr><th>Серия</th><th>Сенегал</th><th>Угловые Кореи</th><th>Суперы</th><th>Голы с этих суперов</th></tr>
            """);
        foreach (var group in results.Where(g => g.Opponent is "corner" or "regular").GroupBy(g => (g.Opponent, g.Candidate)))
        {
            var corners = group.SelectMany(g => g.Game.Zones!.Corners.Where(c => c.Side != g.Side).Select(c => (g, c))).ToArray();
            var shots = corners.SelectMany(pair => pair.g.Game.Audit.Shots[pair.c.Side]
                .Where(a => a.Kind == "super" && a.Step >= pair.c.Step && a.Step - pair.c.Step < 220)).ToArray();
            string variant = group.Key.Candidate switch { 0 => "Прайм 10", 1 => "Прайм 11", _ => "Изменён только вратарь" };
            page.Append($"<tr><td>{Name(group.Key.Opponent)}</td><td>{variant}</td><td>{corners.Length}</td>" +
                $"<td>{shots.Length}</td><td>{shots.Count(a => a.Outcome == "goal")}</td></tr>");
        }
        page.Append("</table></section><h2 id='examples'>Эпизоды</h2><nav>");

        void Add(Result g, string title, string? key = null)
        {
            var f = g.Game;
            var game = Play(content, f.Teams[0], f.Teams[1], f.Seed, g.Side, g.Candidate, g.Opponent, true);
            if (game.FinalHash != f.FinalHash || game.Steps != f.Steps) throw new InvalidOperationException("Checkpoint mismatch.");
            string label = $"{title} · {(g.Side == 0 ? "слева" : "справа")} · {Name(g.Opponent)}";
            int seek = key switch
            {
                "corner" => game.Zones!.Corners.First(c => c.Side != g.Side && c.Step == 3616).Frame,
                null => 0,
                _ => Math.Max(0, game.Zones!.Frames[(g.Side, key)] - 32)
            };
            var reviews = Enumerable.Range(0, 2).Select(s => Review.Learn(s == g.Side ? Plans[g.Candidate] : Plans[0],
                game.Stats[s], game.Stats[1 - s], 0, game.Audit.Shots[s], game.Audit.Shots[1 - s])).ToArray();
            clips.Add((label, game, reviews));
            manifest.Add(new Clip(label, game.Seed, g.Side, g.Candidate, game.Steps, game.FinalHash.ToString("X16"), seek));
            if (key != null) page.Append($"<a href='match-{clips.Count}.html#step={seek}'>{title} ↗</a>");
        }

        foreach (int candidate in new[] { 0, 2 })
        {
            var g = results.Single(g => g.Opponent == "corner" && g.Candidate == candidate && g.Side == 0 && g.Game.Seed == 46000);
            Add(g, candidate == 0 ? "Угловой и гол Кореи" : "Та же атака · новая ловля", "corner");
        }
        bool Unused(Result g) => manifest.All(c => c.Seed != g.Game.Seed);
        void Example(IEnumerable<Result> games, string key, string title, Func<ZoneAudit.Team, bool> condition)
        {
            var example = games.FirstOrDefault(g => Unused(g) && condition(Stats(g)));
            if (example != null) Add(example, title, key);
        }
        Example(before, "three", "Раньше · трое у мяча", t => t.Three > 0);
        Example(now, "crowd", "Борьба против группы", t => t.CrowdActions > 0);
        Example(now, "keeper", "Защита вратаря", t => t.Elbows > 0);
        Example(now, "curve", "Управление в полёте", t => t.Steered > 0);
        Example(now, "receive", "Приём подачи с нижнего угла", t => t.ReceivedCorners > 0);
        page.Append("</nav>");
        foreach (var (key, sign, label) in new[] { ("regular", 1, "Сенегал"), ("ten", 1, "Две версии"),
            ("control", 0, "Ничья"), ("control", -1, "Поражение") })
        {
            var g = now.FirstOrDefault(r => r.Opponent == key && Math.Sign(r.Diff) == sign && Unused(r));
            if (g != null) Add(g, label);
        }
        page.Append("""
            <h2 id="watch">Полные матчи</h2><p>Откройте схему с перемоткой или запустите соответствующий match-N.cmd из папки отчёта.
            Play.cmd запускает игру с 11 ботами. Под названием сборной открываются разбор игры и составы по таймам.</p>
            """);
        new Report(dir, content, training).WriteCheckpoints(page, clips.ToArray(), now, before, Name);
        return manifest.ToArray();
    }
}
