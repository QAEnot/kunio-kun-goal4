using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal static class SkillTrial
{
    internal static int Run(ResolvedContent content, string directory)
    {
        string dir = Path.GetFullPath(directory);
        if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
            throw new IOException("Please use a new report directory.");
        Directory.CreateDirectory(dir);
        var watch = Stopwatch.StartNew();
        var training = new Training(content.Rom);
        var old = CoachPlan.Pressing;
        var current = CoachPlan.Skilled;
        var results = new List<Result>();
        void Hard(string key, int start)
        {
            for (int i = 0; i < 4; i++)
            {
                var set = training.Evaluate([old, current], [new(key, null, BotSpeed.Hard)], 60, true,
                    seedBase: start + 1000 * i);
                if (training.Incomplete.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, training.Incomplete));
                results.AddRange(set);
                Console.WriteLine(Summary.From(set.Where(g => g.Candidate == 1)));
            }
        }
        Hard("hard", 5000);
        Hard("fresh", 11000);
        Hard("control", 22000);
        var before = results.Where(g => g.Candidate == 0).ToArray();
        Result[] test = [..results.Where(g => g.Candidate == 1), ..training.MirrorHard(current),
            ..training.Evaluate([current], [new("previous", old)], 60, true, seedBase: 15000),
            ..training.Evaluate([current], [new("practice", current)], 60, false, seedBase: 16000)];
        // Save both sides even in a loss. Extra examples below are exact replays of counted games.
        File.WriteAllLines(Path.Combine(dir, "games.jsonl"), before.Concat(test).Select(g =>
            JsonSerializer.Serialize(new { Game = Report.Evaluation(g), g.Game.Skills.Teams })));
        var totals = test.GroupBy(g => g.Opponent).Select(Summary.From).ToArray();
        var baseline = before.GroupBy(g => g.Opponent).Select(Summary.From).ToArray();
        foreach (var total in totals) Console.WriteLine(total);
        var clips = new List<(string Title, Fixture Game, Review[] Feedback)>();
        var sides = new List<int>();
        void Capture(Result g, string title)
        {
            var f = g.Game;
            Fixture game;
            if (g.Opponent is "practice" or "previous")
            {
                var other = g.Opponent == "practice" ? current : old;
                game = new Fixture(content.Rom, f.Teams[0], f.Teams[1], f.Seed, f.Seconds);
                game.Play(g.Side == 0 ? current : other, g.Side == 1 ? current : other, capture: true);
                if (game.FinalHash != f.FinalHash || game.Steps != f.Steps) throw new InvalidOperationException("Checkpoint mismatch.");
            }
            else game = training.CaptureHard(g, current);
            sides.Add(g.Side);
            clips.Add(($"{title} · {Name(g.Opponent)} · ИИ 7 {(g.Side == 0 ? "слева" : "справа")}", game, []));
        }
        foreach (var g in test.Where(g => g.Game.Seed == 22002 || g.Game.Seed == 15003))
            Capture(g, "Смена сторон");
        var pool = test.Where(g => g.Opponent is "control" or "previous" or "practice").ToList();
        void Example(string title, Func<SkillAudit.Counts, int> measure)
        {
            var g = pool.Where(g => !clips.Any(c => c.Game.Seed == g.Game.Seed))
                .OrderByDescending(g => measure(g.Game.Skills.Teams[g.Side])).First();
            if (measure(g.Game.Skills.Teams[g.Side]) > 0) Capture(g, title);
        }
        Example("Страховка ворот", t => t.CoverBlocks);
        Example("Ловля без потери сил", t => t.SpentCatches - t.SpentLoss);
        Example("Проверка вратаря", t => t.TestsCost);
        foreach (var skill in Skills) Example(skill, t => t.Starts.GetValueOrDefault(skill));
        foreach (int sign in new[] { 0, -1 })
        {
            var g = pool.FirstOrDefault(g => g.Opponent == "control" && Math.Sign(g.Diff) == sign &&
                !clips.Any(c => c.Game.Seed == g.Game.Seed));
            if (g != null) Capture(g, sign == 0 ? "Ничья" : "Поражение");
        }

        int count = before.Length + test.Length;
        var data = new
        {
            content.GameplayHash, training.Strengths, training.Incomplete, old, current, totals, baseline, count,
            seconds = watch.Elapsed.TotalSeconds,
            replays = clips.Select((c,i) => new { c.Title, Side = sides[i], c.Game.Seed, c.Game.Steps, Hash = c.Game.FinalHash.ToString("X16") })
        };
        File.WriteAllBytes(Path.Combine(dir, "run.json"), JsonSerializer.SerializeToUtf8Bytes(data));
        var page = Page(test, before, clips.Select(c => c.Game).ToArray(), sides);
        new Report(dir, content, training).WriteCheckpoints(page, clips.ToArray(), test, before, Name);
        Report.Launchers(dir, clips.Count);
        Console.WriteLine($"{count} games and {clips.Count} replays.");
        return totals.Where(t => t.Opponent is "hard" or "fresh" or "control").All(t => t.Wins >= 432) ? 0 : 1;
    }

    private static readonly string[] Skills = ["Уклонение", "Колено", "Удар с лёта", "Вертушка",
        "Сверло", "Высокий прыжок", "Крутышка"];
    private static string Name(string key) => key switch
    {
        "control" => "Крутые · контроль",
        "previous" => "Версия 6",
        "practice" => "Версия 7",
        _ => HardTrial.HardName(key)
    };

    private static StringBuilder Page(Result[] test, Result[] before, Fixture[] clips, List<int> sides)
    {
        var page = Report.Heading().Append("""
            <small>ТРЕНЕР 07 &nbsp; / &nbsp; 6 × 6</small><h1>Навыки и защита ворот</h1>
            <nav><a href="#skills">Приёмы</a><a href="#keeper">Цена ловли</a><a href="#watch">Повторы</a>
            <a href="shots.html">Карта ударов</a><a href="run.json">Протокол</a></nav>
            <h2>Проверка против соперников</h2>
            <p>Сухой грунт, два тайма по 120 игровых секунд. Обе стороны играют за каждую сборную пары с одного старта.
            В первых двух сериях сравнивали тактики. Контрольная серия проходила на тех же парах с новыми стартовыми значениями после выбора тактики.
            Ещё три серии проверяют все 14 сборных с одинаковым соперником по составу, игру с предыдущим тренером и игру двух новых тренеров.</p>
            <section><table><tr><th>Соперник</th><th>ИИ</th><th>Победы</th><th>Ничьи</th><th>Поражения</th><th>Мячи</th><th>Доля побед</th></tr>
            """);
        foreach (var group in test.GroupBy(g => g.Opponent))
        {
            void Row(int version, Summary s)
            {
                double rate = 100.0 * s.Wins / (s.Wins + s.Draws + s.Losses);
                page.Append($"<tr><td>{Name(group.Key)}</td><td>{version}</td><td>{s.Wins}</td><td>{s.Draws}</td><td>{s.Losses}</td>" +
                    $"<td>{s.Scored}–{s.Conceded}</td><td><strong>{rate.ToString("F2").Replace('.', ',')}%</strong></td></tr>");
            }
            var older = before.Where(g => g.Opponent == group.Key).ToArray();
            if (older.Length > 0) Row(6, Summary.From(older));
            Row(7, Summary.From(group));
        }
        var records = test.Select(g => g.Game.Skills.Teams[g.Side]).ToArray();
        void Moment(string name)
        {
            for (int i = 0; i < clips.Length; i++)
            {
                // A costly catch belongs to the opposing keeper. All other
                // examples must be from the side whose skills we measured.
                int side = name == "Ловля с потерей сил" ? 1 - sides[i] : sides[i];
                var h = clips[i].Highlights.FirstOrDefault(h => h.Move == name && (h.Object & 1) == side);
                if (h.Move == null) continue;
                page.Append($"<a href='match-{i+1}.html#step={Math.Max(0, h.Index-28)}'>{name} ↗</a>");
                return;
            }
            page.Append(name);
        }
        page.Append($"""
            </table></section><h2 id="skills">Приёмы в игре</h2>
            <p>Показаны начала движений по итогам {records.Length} матчей, по одной проверяемой стороне в каждом.
            Игра сама проверяет доступность приёма. Начатый приём может не достичь цели. В режиме «Хак» защита от молнии отключена.</p>
            <section><table><tr><th>Приём</th><th>Когда применять</th><th>Начато</th></tr>
            """);
        string[] uses = ["Двойное нажатие вверх или вниз при угрозе отбора на бегу",
            "A для подката, затем отдельное B против того же соперника",
            "По свободному мячу в воздухе, B к своим воротам у Саджи или при ветре",
            "Вратарь выходит на быстрый мяч, направление вперёд и B",
            "На бегу по свободному мячу или A в прыжке против владельца",
            "Прыжок с мячом по диагонали при сближении с защитником",
            "Прыжок на сильного или уже прыгнувшего игрока с мячом"];
        for (int i = 0; i < Skills.Length; i++)
        {
            page.Append("<tr><td>");
            Moment(Skills[i]);
            page.Append($"</td><td>{uses[i]}</td><td>{records.Sum(t => t.Starts.GetValueOrDefault(Skills[i]))}</td></tr>");
        }
        page.Append("""
            </table></section><h2 id="keeper">Цена ловли</h2>
            <p>Измерена разница запаса сил вратаря за шаг ловли, только при ненулевом запасе до контакта.
            Одновременное столкновение тоже может повлиять на результат. ИИ видит полёт и действия игроков.
            Точный запас сил доступен только при разборе.</p>
            <section><table><tr><th>Удар</th><th>Силы сохранились</th><th>Силы уменьшились</th></tr>
            """);
        foreach (var (kind, title) in new[] { ("normal", "Обычный"), ("super", "Супер"), ("passShot", "Пас-удар") })
        {
            int Count(string key) => records.Sum(t => t.Catches.GetValueOrDefault(kind + "." + key));
            page.Append($"<tr><td>{title}</td><td>{Count("stable")}</td><td>{Count("loss")}</td></tr>");
        }
        page.Append($"""
            </table></section><p>Вратарь счёл мяч потерявшим мощность перед {records.Sum(t => t.SpentCatches)} ловлями обычных ударов.
            Потеря сил зафиксирована в {records.Sum(t => t.SpentLoss)} случаях.</p>
            <p>Защитник смещался на страховку при {records.Sum(t => t.CoveredShots)} ударах.
            Первых блоков защитником в этих эпизодах — {records.Sum(t => t.CoverBlocks)}.
            Суперов среди выбранных для страховки ударов — {records.Sum(t => t.CoverOnSuper)}.</p>
            <p>После двух быстрых мячей, взятых в руки одним вратарём, атакующие ищут возможность нагрузить его с близкой дистанции.
            Если вратарь оставил открытый угол в зоне завершения, приоритет у удара на гол. Всего целевых ударов — {records.Sum(t => t.TestsReleased)}.
            Прямых голов — {records.Sum(t => t.TestsScored)}. Вратарь взял в руки {records.Sum(t => t.TestsCaught)} из них,
            в {records.Sum(t => t.TestsCost)} случаях зафиксирована потеря сил.
            Из них после обычных ударов — {records.Sum(t => t.TestsCostNormal)}, после суперов — {records.Sum(t => t.TestsCostSuper)}.</p><nav>
            """);
        foreach (string key in new[] { "Страховка ворот", "Ловля без потери сил", "Проверка вратаря", "Ловля с потерей сил" })
            Moment(key);
        return page.Append("""
            </nav><h2 id="watch">Контрольные точки</h2>
            <p>Сначала показаны парные матчи, затем примеры приёмов из уже сыгранных игр.
            Ссылки открывают схему с перемоткой. Для просмотра в Godot запустите соответствующий match-N.cmd из папки отчёта.
            Чтобы сыграть самому, запустите Play.cmd.</p>
            """);
    }
}
