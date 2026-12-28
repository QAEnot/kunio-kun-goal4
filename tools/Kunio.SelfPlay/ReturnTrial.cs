using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal static class ReturnTrial
{
    private static CoachPlan With(CoachOptions options) =>
        CoachPlan.WithTeamwork(520, 16, 11, CoachPlan.Adaptive.Options | options);

    public static int Run(ResolvedContent content, string directory, bool practice, bool field = false, bool control = false, bool finish = false)
    {
        string dir = Path.GetFullPath(directory);
        if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
            throw new IOException("Please use a new report directory.");
        Directory.CreateDirectory(dir);
        var training = new Training(content.Rom) { TrackControl = control };
        const CoachOptions pair = CoachOptions.ParryFirst | CoachOptions.ReadReturn;
        CoachPlan[] plans = practice
            ? [CoachPlan.Adaptive, With(CoachOptions.ParryFirst), With(pair), With(pair | CoachOptions.TrackPace),
                With(pair | CoachOptions.CutOff), With(pair | CoachOptions.CutOff | CoachOptions.TrackPace), CoachPlan.Returns]
            : [CoachPlan.Adaptive, CoachPlan.Returns];
        var old = field ? CoachPlan.Returns : CoachPlan.Adaptive;
        if (field)
            plans = practice
                ? [old, CoachPlan.Field, With(old.Options | CoachOptions.GuardLine | CoachOptions.HighOutlet),
                   With(old.Options | CoachOptions.GuardLine | CoachOptions.LowBlock)]
                : [old, CoachPlan.Field];
        if (finish)
        {
            old = CoachPlan.Control;
            const FinishOptions behind = FinishOptions.Behind, lane = FinishOptions.ChangeLane,
                aim = FinishOptions.ShiftAim, shot = FinishOptions.SwitchShot;
            CoachPlan Try(FinishOptions options) => CoachPlan.WithFinishing(options);
            plans = practice
                ? [old, Try(lane | aim | shot), Try(lane | behind), Try(shot | behind),
                   Try(lane | shot | behind), Try(aim | shot | behind), CoachPlan.Trained]
                : [old, CoachPlan.Trained];
        }
        else if (control)
        {
            old = CoachPlan.Field;
            CoachPlan Timing(int lead) => CoachPlan.WithTeamwork(520, 16, 11, CoachPlan.Control.Options, lead);
            plans = practice
                ? [old, Timing(4), Timing(6), CoachPlan.Control, Timing(10)]
                : [old, CoachPlan.Control];
        }
        var totals = new List<object>();
        var results = new List<Result>();
        void Block(string name, CoachPlan? opponent, int n, int seed, Conditions weather = Conditions.Dry)
        {
            var games = training.Evaluate(plans, [new(name, opponent, opponent == null ? BotSpeed.Hard : BotSpeed.Normal)],
                n, !practice, weather: weather, seedBase: seed);
            if (training.Incomplete.Count > 0) throw new InvalidOperationException(string.Join(Environment.NewLine, training.Incomplete));
            if (!practice) results.AddRange(games);
            File.AppendAllLines(Path.Combine(dir, "games.jsonl"), games.Select(g => JsonSerializer.Serialize(new {
                g.Candidate, g.Opponent, g.Side, g.Game.Teams, g.Game.Seed, g.Game.FinalHash,
                Scored = g.Us.Goals, Conceded = g.Them.Goals, Against = g.Game.Audit.Shots[1-g.Side],
                Control = control ? g.Game.Stats : null, Attempts = control ? g.Game.Audit.Shots[g.Side] : null
            })));
            foreach (var group in games.GroupBy(g => g.Candidate))
            {
                var s = Summary.From(group);
                var shots = group.SelectMany(g => g.Game.Audit.Shots[1-g.Side]).ToArray();
                var saves = shots.Where(a => a.Outcome == "parry").ToArray();
                var metrics = new {
                    Parry = saves.Length, Deflect = saves.Count(a => a.Reason == "deflect"), Catch = shots.Count(a => a.Outcome == "catch"),
                    Own = saves.Count(a => a.NextPlayer is >= 0 and < 10 && (a.NextPlayer & 1) != a.Side),
                    Back = saves.Count(a => a.NextPlayer is 8 or 9 && (a.NextPlayer & 1) != a.Side),
                    Pass = saves.Count(a => a.OutletPass), Received = saves.Count(a => a.OutletReceived),
                    Follow = shots.Count(a => a.FollowUp), Goals = shots.Count(a => a.FollowUp && a.Outcome == "goal")
                };
                totals.Add(new { group.Key, Score = s, metrics });
                string details = control ? $"high {group.Sum(g => g.Us.High)}/{group.Sum(g => g.Them.High)} lost {group.Sum(g => g.Us.Lost)}/{group.Sum(g => g.Us.Pressed)} pass {s.Completed}/{s.Passes}" : JsonSerializer.Serialize(metrics);
                Console.WriteLine($"{name} {group.Key} {s.Wins}/{s.Draws}/{s.Losses} {s.Scored}-{s.Conceded} {details}");
            }
        }

        if (finish && practice)
        {
            Block("old", old, 42, 24200);
            Block("press", CoachPlan.Returns, 42, 24400);
            Block("hard", null, 36, 24600);
        }
        else if (finish)
        {
            Block("old", old, 120, 30100);
            Block("press", CoachPlan.Returns, 120, 30500);
            Block("hard", null, 240, 31000);
            Block("rain", null, 60, 31500, Conditions.Rain);
            Block("sand", null, 60, 31700, Conditions.Sand);
        }
        else if (control && practice)
        {
            Block("press", CoachPlan.Returns, 72, 10100);
        }
        else if (control)
        {
            Block("old", old, 120, 16500);
            Block("press", CoachPlan.Returns, 120, 17000);
            Block("hard", null, 240, 17500);
            Block("rain", null, 60, 18500, Conditions.Rain);
            Block("sand", null, 60, 18900, Conditions.Sand);
        }
        else if (practice)
        {
            Block("old", old, 48, field ? 57100 : 54100);
            Block("hard", null, 48, field ? 57300 : 54300);
        }
        else
        {
            Block("old", old, 120, field ? 58100 : 55100);
            Block("hard", null, 240, field ? 58700 : 55700);
            Block("rain", null, 60, field ? 59500 : 56500, Conditions.Rain);
            Block("sand", null, 60, field ? 59900 : 56900, Conditions.Sand);
        }
        if (control && !practice)
        {
            var strings = Strings.Create("ru", content.Text);
            var names = Enumerable.Range(0, training.Strengths.Length).Select(i => strings[$"team.{i}"]);
            File.WriteAllBytes(Path.Combine(dir, "teams.json"), JsonSerializer.SerializeToUtf8Bytes(names));
        }
        File.WriteAllBytes(Path.Combine(dir, "run.json"), JsonSerializer.SerializeToUtf8Bytes(new {
            content.GameplayHash, training.Strengths, training.Incomplete, practice, plans, totals
        }));
        if (!practice) Checkpoints(content, training, dir, results, plans, finish ? 18 : control ? 17 : field ? 16 : 15);
        return 0;
    }

    private static void Checkpoints(ResolvedContent content, Training training, string dir, List<Result> results,
        CoachPlan[] plans, int version)
    {
        string Name(string key) => key switch
        {
            "old" => $"Прайм {version - 1}", "press" => "Прайм 15 · прессинг", "hard" => "Крутые · сухое поле", "rain" => "Крутые · дождь",
            "sand" => "Крутые · песок и ветер", _ => throw new ArgumentOutOfRangeException(nameof(key))
        };
        var now = results.Where(g => g.Candidate == 1).ToArray();
        var before = results.Where(g => g.Candidate == 0).ToArray();
        var page = Report.Heading();
        string title = version == 18 ? "Завершение атак под давлением" :
            version == 17 ? "Контроль поля и варианты удара" : "Игра после отбивания";
        page.Append($"""
            <small>ПРАЙМ {version} &nbsp; / &nbsp; GAME.CORE · 6 × 6</small><h1>{title}</h1>
            <nav><a href="#clips">Смотреть эпизоды</a><a href="shots.html">Карты ударов</a>
            <a href="run.json">Протокол</a></nav>
            <p>Обе версии получили одни и те же старты на парах вне тренировки. Два тайма по 120 игровых секунд.
            В первой строке один матч Прайма {version - 1} с самим собой учтён с позиции обеих команд.</p>
            <section><table><tr><th>Соперник</th><th>Прайм</th><th>В / Н / П</th><th>Голы</th>
            <th>Отбил</th><th>Поймал</th><th>Подбор</th><th>Из них защитник</th>
            <th>Точные пасы / попытки</th><th>Голы с добиваний / удары</th></tr>
            """);
        foreach (var group in results.GroupBy(r => (r.Opponent, r.Candidate)))
        {
            var s = Summary.From(group);
            var shots = group.SelectMany(r => r.Game.Audit.Shots[1 - r.Side]).ToArray();
            var pickups = shots.Where(a => a.Outcome == "parry" && a.NextPlayer is >= 0 and < 10 && (a.NextPlayer & 1) != a.Side).ToArray();
            page.Append($"<tr><td>{Name(s.Opponent)}</td><td>{version - 1 + group.Key.Candidate}</td><td>{s.Wins} / {s.Draws} / {s.Losses}</td>" +
                $"<td>{s.Scored}–{s.Conceded}</td><td>{shots.Count(a => a.Outcome == "parry")}</td><td>{shots.Count(a => a.Outcome == "catch")}</td>" +
                $"<td>{pickups.Length}</td><td>{pickups.Count(a => a.NextPlayer >= 8)}</td>" +
                $"<td>{pickups.Count(a => a.OutletReceived)} / {pickups.Count(a => a.OutletPass)}</td>" +
                $"<td>{shots.Count(a => a.FollowUp && a.Outcome == "goal")} / {shots.Count(a => a.FollowUp)}</td></tr>");
        }
        page.Append("""
            </table></section><p>Подбор засчитан, если первым мяча коснулся свой полевой за 40 шагов после отбивания.
            Считаем его первый обычный пас за 16 шагов и приём партнёром за следующие 48 шагов.
            Добиванием считаем следующий удар той же атакующей команды в пределах 40 шагов.
            Возможна промежуточная передача. Данные отражают исход контакта, включая автоматическую ловлю.</p>
            """);
        if (version == 18)
        {
            page.Append("""
                <h2>Когда защита закрывает путь к воротам</h2>
                <p>Показываем голы и число атак. Начало атаки засчитываем, когда полевой владеет мячом
                в пределах 355 пикселей от ворот. Защитник рядом, если он отстаёт не больше чем на 8 пикселей
                или впереди в пределах 96, а поперёк поля до него не больше 42 пикселей. Вратаря исключаем.</p>
                <p>Следим до 120 шагов, пока мяч не ушёл на свою половину, соперник не владел им три шага
                подряд или игра не остановилась. Добивания входят в ту же атаку. После двух таких потерь считаем
                следующие атаки отдельно до гола любой команды или перерыва. Последняя колонка учитывает
                решения о перестройке, даже если соперник помешал исполнению.</p>
                <section><table><tr><th>Соперник</th><th>Прайм</th><th>Все атаки</th><th>Защитник рядом</th>
                <th>После двух потерь</th><th>Из них под опекой</th><th>С перестройкой</th></tr>
                """);
            string Cell(int goals, int n) => n == 0 ? "<td>0 / 0</td>" : $"<td>{goals} / {n} · {(double)goals/n:P1}</td>";
            void ShowVisits(string label, int candidate, VisitLog[] team)
            {
                page.Append($"<tr><td>{label}</td><td>{version - 1 + candidate}</td>" +
                    Cell(team.Sum(t => t.Finished), team.Sum(t => t.Visits)) +
                    Cell(team.Sum(t => t.Converted), team.Sum(t => t.Tight)) +
                    Cell(team.Sum(t => t.Recovered), team.Sum(t => t.Later)) +
                    Cell(team.Sum(t => t.LaterConverted), team.Sum(t => t.LaterTight)) +
                    Cell(team.Sum(t => t.ScoreAfterSwitch), team.Sum(t => t.Switched)) + "</tr>");
            }
            foreach (var group in results.GroupBy(r => (r.Opponent, r.Candidate)))
                ShowVisits(Name(group.Key.Opponent), group.Key.Candidate, group.Select(r => r.Us.Attacks).ToArray());
            foreach (var group in results.GroupBy(r => r.Candidate))
                ShowVisits("Все соперники · при отставании", group.Key, group.Select(r => r.Us.Trailing).ToArray());
            page.Append("</table></section>");
        }
        if (version >= 17)
        {
            page.Append("""
                <h2>Выход из-под прессинга</h2>
                <p>Один эпизод на владение полевого игрока в пределах 510 пикселей от своих ворот.
                Соперник ближе 33 пикселей или двое в пределах 52 и 84. Потеря означает контроль мяча
                соперником за следующие 30 шагов до удара или остановки. Не каждый выход без потери
                приводит к точной передаче. Под владением на чужой половине считаем шаги полевых
                игроков с мячом. В парах чисел сначала Прайм, затем соперник.</p>
                <section><table><tr><th>Соперник</th><th>Прайм</th><th>Потери / эпизоды</th>
                <th>Принял свой</th><th>Сохранил сам</th><th>Владение на чужой половине</th><th>Все точные пасы / попытки</th></tr>
                """);
            foreach (var group in results.GroupBy(r => (r.Opponent, r.Candidate)))
            {
                var s = Summary.From(group);
                int lost = group.Sum(g => g.Us.Lost), pressed = group.Sum(g => g.Us.Pressed);
                page.Append($"<tr><td>{Name(s.Opponent)}</td><td>{version - 1 + group.Key.Candidate}</td>" +
                    $"<td>{lost} / {pressed} · {(double)lost / Math.Max(1, pressed):P1}</td>" +
                    $"<td>{group.Sum(g => g.Us.Kept)}</td><td>{group.Sum(g => g.Us.Escaped)}</td>" +
                    $"<td>{group.Sum(g => g.Us.High)} / {group.Sum(g => g.Them.High)}</td>" +
                    $"<td>{s.Completed} / {s.Passes}</td></tr>");
            }
            page.Append("""
                </table></section><h2>Разнообразие завершений</h2>
                <p>Показываем голы и попытки. Совпадение означает вероятность, что два разных гола попадут
                в одну группу по виду удара, дистанции до ворот (до 120, 121–250, дальше 250) и признаку добивания.
                Меньшее число означает больше разнообразия. Учитываем голы с установленным ударом.</p>
                <section><table><tr><th>Соперник</th><th>Прайм</th><th>Обычные</th>
                <th>Суперы</th><th>Пасы-удары</th><th>Совпадение</th></tr>
                """);
            foreach (var group in results.GroupBy(r => (r.Opponent, r.Candidate)))
            {
                var shots = group.SelectMany(r => r.Game.Audit.Shots[r.Side]).ToArray();
                var goals = shots.Where(a => a.Outcome == "goal").ToArray();
                var counts = goals.GroupBy(a => (a.Kind, a.Distance <= 120 ? 0 : a.Distance <= 250 ? 1 : 2, a.FollowUp));
                double chance = counts.Sum(g => g.Count() * (g.Count() - 1.0)) / Math.Max(1, goals.Length * (goals.Length - 1.0));
                page.Append($"<tr><td>{Name(group.Key.Opponent)}</td><td>{version - 1 + group.Key.Candidate}</td>");
                foreach (string kind in new[] { "normal", "super", "passShot" })
                    page.Append($"<td>{goals.Count(a => a.Kind == kind)} / {shots.Count(a => a.Kind == kind)}</td>");
                page.Append($"<td>{chance:P1}</td></tr>");
            }
            page.Append("</table></section>");
        }
        page.Append("<h2 id='clips'>Контрольные эпизоды</h2>");
        var games = new List<(string Title, Fixture Game, Review[] Feedback)>();
        var used = new HashSet<int>();
        void Add(string title, Func<ShotAudit.Attempt, bool> match, string rival, bool attacking = false,
            Func<Fixture, int, int>? moment = null)
        {
            var found = now.FirstOrDefault(g => g.Opponent == rival && !used.Contains(g.Game.Seed) &&
                (moment != null ? moment(g.Game, g.Side) >= 0 : g.Game.Audit.Shots[attacking ? g.Side : 1 - g.Side].Any(match)));
            if (found == null) return;
            var f = found.Game;
            used.Add(f.Seed);
            var game = new Fixture(content.Rom, f.Teams[0], f.Teams[1], f.Seed, f.Seconds, f.Weather) { TrackControl = training.TrackControl };
            int cpu = rival is "old" or "press" ? -1 : 1 - found.Side;
            var other = rival == "press" ? CoachPlan.Returns : cpu < 0 ? plans[0] : CoachPlan.Initial;
            game.Play(found.Side == 0 ? plans[1] : other, found.Side == 1 ? plans[1] : other,
                true, cpu, cpu >= 0 ? BotSpeed.Hard : BotSpeed.Normal);
            if (game.FinalHash != f.FinalHash || game.Steps != f.Steps) throw new InvalidOperationException("Checkpoint mismatch.");
            int start;
            if (moment != null) start = Math.Max(0, moment(game, found.Side) - 52);
            else
            {
                var shot = game.Audit.Shots[attacking ? found.Side : 1 - found.Side].First(match);
                start = Math.Max(0, (attacking || shot.FollowUp ? shot.Frame - 58 : shot.EndFrame - 28));
            }
            var label = $"{title} · Прайм {version} {(found.Side == 0 ? "слева" : "справа")} · {Name(rival)}";
            games.Add((label, game, []));
            page.Append($"<nav><a href='match-{games.Count}.html#step={start}'>{label} ↗</a></nav>");
        }
        if (version == 18)
        {
            Add("Перестройка и гол", _ => false, "old", moment: (g, s) => g.Attacks[s].ChangedGoal);
            Add("Перестройка и потеря", _ => false, "press", moment: (g, s) => g.Attacks[s].ChangedLoss);
            Add("Гол под опекой", _ => false, "press", moment: (g, s) => g.Attacks[s].TightGoal);
            Add("Защита остановила атаку", _ => false, "old", moment: (g, s) => g.Attacks[s].TightLoss);
        }
        if (version >= 17)
        {
            Add("Под давлением мяч принял партнёр", _ => false, "press", moment: (g, s) => g.KeptFrame[s]);
            Add("Потеря под давлением", _ => false, "press", moment: (g, s) => g.LossFrame[s]);
            Add("Гол пасом-ударом", a => a.Kind == "passShot" && a.Outcome == "goal", "press", true);
            Add("Дальний супер", a => a.Kind == "super" && a.Distance > 300 && a.Outcome == "goal", "press", true);
            Add("Обычный удар в прыжке", a => a.Kind == "normal" && a.Z > 0 && a.Outcome == "goal", "old", true);
            Add("Перехват соперника после отбивания", a => a.Outcome == "parry" && a.NextPlayer >= 0 &&
                (a.NextPlayer & 1) == a.Side, "press");
        }
        Add("Защитник нашёл партнёра", a => a.OutletReceived && a.NextPlayer >= 8, "old");
        Add("Передача после подбора", a => a.OutletReceived, "hard");
        Add("Супер и подбор в воздухе", a => a.AerialRecovery && a.Kind == "super", "old");
        Add("Соперник выиграл подбор", a => a.FollowUp && a.Outcome == "goal", "old");
        Add("Пропустили с добивания", a => a.FollowUp && a.Outcome == "goal", "hard");
        Add("Отбивание под дождём", a => a.OutletReceived, "rain");
        if (version == 18)
            Add("Песок и ветер · выход после супера", a => a.Kind == "super" && a.OutletReceived, "sand");
        else
            Add("Игра на песке", a => a.OutletReceived, "sand");
        page.Append("<h2>Полные матчи и статистика игроков</h2>");
        new Report(dir, content, training).WriteCheckpoints(page, games.ToArray(), now, before, Name);
        Report.Launchers(dir, games.Count);
    }
}
