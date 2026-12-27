using System.Net;
using System.Text;
using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

internal sealed partial class Report(string dir, ResolvedContent content, Training training)
{
    private readonly Strings _text = Strings.Create("ru", content.Text);
    private string Name(int team) => _text[$"team.{team}"];
    private string Player(int team, int c) => _text[$"player.{team}.{c}"];
    private static string Html(string text) => WebUtility.HtmlEncode(text);
    private static string Shape(TeamLineup lineup) => lineup.Formation switch
    {
        Formation.F122 => "1–2–2", Formation.F221 => "2–2–1", _ => "2–1–2"
    };

    private static object Lineup(TeamLineup team) => new
    {
        Shape = Shape(team), Characters = team.Characters.ToArray().Select(c => (int)c)
    };

    private static object Game(Fixture f) => new
    {
        f.Seed, f.Teams, f.Steps, f.Seconds, Weather = f.Weather.ToString(), f.RainSteps, f.WindSteps, f.Coached, Hash = f.FinalHash.ToString("X16"),
        First = f.First.Select(Lineup), Second = f.Second.Select(Lineup), f.Stats, f.Audit.Shots, f.Audit.GoalsWithoutShot
    };

    internal static object Evaluation(Result result) => new
    {
        result.Candidate, result.Opponent, result.Side, Match = Game(result.Game)
    };

    public void Write(Sample[] samples, CoachPlan[] candidates, Result[] validation, int best, Result[] finishing,
        CoachPlan[] attacks, CoachPlan selected, Result[] test, Result[] before, int count, double seconds)
    {
        void Json(string file, object data) => File.WriteAllBytes(Path.Combine(dir, file), JsonSerializer.SerializeToUtf8Bytes(data));
        void Lines(string file, IEnumerable<object> data) =>
            File.WriteAllLines(Path.Combine(dir, file), data.Select(value => JsonSerializer.Serialize(value)));
        Json("plan.json", selected);
        Json("run.json", new
        {
            content.GameplayHash, count, seconds, training.Strengths, candidates, best, training.Incomplete,
            attacks, attack = Array.IndexOf(attacks, selected),
            Totals = test.GroupBy(g => g.Opponent).Select(Summary.From),
            Before = before.GroupBy(g => g.Opponent).Select(Summary.From)
        });
        Lines("training.jsonl", samples.Select(s => new { s.Lane, s.Round, s.Plans, s.Reviews, Match = Game(s.Game) }));
        Lines("validation.jsonl", validation.Select(Evaluation));
        Lines("finishing.jsonl", finishing.Select(Evaluation));
        Lines("test.jsonl", test.Select(Evaluation));
        Lines("before.jsonl", before.Select(Evaluation));
        Json("rosters.json", Enumerable.Range(0, MatchConfig.TeamCount).Select(team => new
        {
            Team = Name(team), Rating = training.Strengths[team],
            Players = Enumerable.Range(0, 6).Select(c => new
            {
                Name = Player(team, c), Card = PlayerCards.Read(content.Rom, team, c)
            })
        }));

        static string Rival(string id) => id switch
        {
            "previous" => "Предыдущий ИИ · сухой грунт", "normal" => "Обычные", "hard" => "Крутые",
            "rain" => "Предыдущий ИИ · дождь, трава", "sand" => "Предыдущий ИИ · ветер, песок",
            "mirror" => "Предыдущий ИИ · одинаковые составы",
            "fresh" => "Крутые · новые стартовые условия",
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
        var old = before.Single(x => x.Game.Frames.Count != 0);
        var updated = test.Single(x => x.Opponent == old.Opponent && x.Side == old.Side && x.Game.Seed == old.Game.Seed);
        var pool = test.Where(x => x.Opponent is "hard" or "fresh" && x.Game.Frames.Count == 0).ToArray();
        var defence = pool.FirstOrDefault(x => x.Game.Audit.Shots[1 - x.Side].Any(s => s.AerialRecovery)) ?? pool[0];
        static bool CloseGoal(ShotAudit.Attempt s) => s.Distance < 100 && s.Z > 0 && s.Outcome == "goal";
        var attack = pool.FirstOrDefault(x => x != defence && x.Game.Audit.Shots[x.Side].Any(CloseGoal)) ?? pool[1];
        var interception = training.CaptureHard(defence, selected);
        var finish = training.CaptureHard(attack, selected);
        int first = interception.Audit.Shots[1 - defence.Side].FirstOrDefault(s => s.AerialRecovery)?.NextFrame ?? 0;
        int strike = finish.Audit.Shots[attack.Side].FirstOrDefault(CloseGoal)?.Frame ?? 0;
        static string Side(int side) => side == 0 ? "слева" : "справа";
        var games = samples.Where(s => s.Lane == best / 2 && s.Game.Frames.Count != 0)
            .Select(s => (Title: $"Тренировка №{s.Round + 1}", s.Game, Feedback: s.Reviews))
            .Concat(test.Where(x => x.Game.Frames.Count != 0 && x != updated).Select(x =>
                (Title: Rival(x.Opponent) +
                    (x.Side == 0 ? " · обученная команда слева" : " · обученная команда справа"),
                    x.Game, Feedback: Array.Empty<Review>())))
            .Append((Title: "До обучения · слева E46.e", Game: old.Game, Feedback: Array.Empty<Review>()))
            .Append((Title: "После обучения · слева E46.f", Game: updated.Game, Feedback: Array.Empty<Review>()))
            .Append((Title: $"Оборона · E46.f {Side(defence.Side)}", Game: interception, Feedback: Array.Empty<Review>()))
            .Append((Title: $"Атака · E46.f {Side(attack.Side)}", Game: finish, Feedback: Array.Empty<Review>())).ToArray();
        var report = Heading().Append("""
            <small>ФУТБОЛ &nbsp; / &nbsp; 6 × 6</small><h1>Как сыграли команды</h1>
            <p>Два тайма по 120 игровых секунд. Пары подобраны с разницей до 10% по оценке состава.
            В контрольных матчах команды по очереди играют за обе стороны при одинаковых стартовых условиях.
            В серии с одинаковыми составами обе версии получили одну и ту же сборную. Все 14 составов проверены с обеих сторон по пять раз.</p>
            <br><nav><a href="#watch">Смотреть матчи ↓</a><a href="shots.html">Карта ударов ↗</a><a href="training.jsonl">Журнал тренировок</a><a href="rosters.json">Карточки игроков</a></nav>
            <h2>Проверка на других парах сборных</h2>
            <p>Результаты со стороны нового ИИ. Во время проверки настройки зафиксированы.
            «До» показывает предыдущую версию E46.e на тех же парах против штатных ботов.
            У «Крутых» есть игровая прибавка к скорости. Новый ИИ использует обычные кнопки.</p>
            <section><table><thead><tr><th>Соперник</th><th>Версия</th><th>Победы</th><th>Ничьи</th><th>Поражения</th><th>Мячи</th><th>Удары</th><th>Точные пасы</th><th>Сейвы</th></tr></thead>
            """);
        foreach (var group in test.GroupBy(x => x.Opponent))
        {
            string name = Rival(group.Key);
            void Row(Summary t, string version) => report.Append($"<tr><td>{name}</td><td>{version}</td><td>{t.Wins}</td><td>{t.Draws}</td><td>{t.Losses}</td><td>{t.Scored}–{t.Conceded}</td><td>{t.Shots}</td><td>{t.Completed} / {t.Passes}</td><td>{t.Saves}</td></tr>");
            if (before.Any(g => g.Opponent == group.Key))
                Row(Summary.From(before.Where(g => g.Opponent == group.Key)), "До");
            Row(Summary.From(group), "<strong>После</strong>");
        }
        report.Append($"</table></section><p>Обучение — {samples.Length} матчей, отбор обороны — {validation.Length}, " +
            $"завершение атак — {finishing.Length}, контроль — {test.Length + before.Length}. " +
            $"В зачёте {count} матчей за {seconds:F1} с. Исключено и переиграно пар — {training.Incomplete.Count}.</p>");
        report.Append($$"""
            <h2>Мяч в воздухе</h2>
            <p>После отбивания смотрим, кто первым коснулся мяча за следующие две секунды открытой игры.
            Подбор в воздухе засчитывается, если это полевой игрок защищающейся команды над землёй. Касание не гарантирует владения.</p>
            <nav><a href="match-18.html#step={{Math.Max(0, first - 40)}}">№18 · {{(first > 0 ? "Подбор в воздухе" : "Оборона")}}</a>
            <a href="match-19.html#step={{Math.Max(0, strike - 40)}}">№19 · {{(strike > 0 ? "Гол с близкого расстояния" : "Атака")}}</a></nav>
            <p>Эти две иллюстрации взяты из контрольных матчей после отбора. Первая таблица показывает результаты целых серий.</p>
            <section><table><tr><th>Соперник</th><th>Версия</th><th>Подборы в воздухе / отбивания</th><th>Прямые голы / удары</th><th>Реализация</th><th>Голы в прыжке до 100 пикс.</th></tr>
            """);
        foreach (var group in test.GroupBy(g => g.Opponent))
        {
            void AerialRow(IEnumerable<Result> matches, string label)
            {
                var gamesInRow = matches.ToArray();
                if (gamesInRow.Length == 0) return;
                var shots = gamesInRow.SelectMany(g => g.Game.Audit.Shots[g.Side]).ToArray();
                var parries = gamesInRow.SelectMany(g => g.Game.Audit.Shots[1 - g.Side]).Where(a => a.Outcome == "parry").ToArray();
                int goals = shots.Count(a => a.Outcome == "goal");
                report.Append($"<tr><td>{Rival(group.Key)}</td><td>{label}</td><td>{parries.Count(a => a.AerialRecovery)} / {parries.Length}</td>" +
                    $"<td>{goals} / {shots.Length}</td><td>{(double)goals / Math.Max(1, shots.Length):P2}</td><td>{shots.Count(CloseGoal)}</td></tr>");
            }
            AerialRow(before.Where(x => x.Opponent == group.Key), "До");
            AerialRow(group, "После");
        }
        report.Append("""
            </table></section>
            <p>Прямые голы учитываются до прерывания удара. Автоголы и некоторые рикошеты входят только в общий счёт.</p>
            <h2>Оборона против «Крутых»</h2>
            <p>Обе версии играли за одни и те же сборные с одинаковыми начальными условиями в каждой паре.
            Вторую серию провели на новых стартовых значениях генератора игры. Повторный удар засчитывается в течение двух секунд после отбивания.</p>
            <section><table><tr><th>Серия</th><th>Версия</th><th>Поймал</th><th>Отбил</th><th>Дали добить</th><th>Пропустили с добивания</th><th>Пропустили всего</th></tr>
            """);
        foreach (var id in new[] { "hard", "fresh" })
        {
            void Defence(Result[] run, string label)
            {
                var group = run.Where(g => g.Opponent == id).ToArray();
                var attacks = group.SelectMany(g => g.Game.Audit.Shots[1 - g.Side]).ToArray();
                var followUps = attacks.Where(a => a.FollowUp).ToArray();
                report.Append($"<tr><td>{(id == "hard" ? "Исходная" : "Новая")}</td><td>{label}</td>" +
                    $"<td>{attacks.Count(a => a.Outcome == "catch")}</td><td>{attacks.Count(a => a.Outcome == "parry")}</td>" +
                    $"<td>{followUps.Length}</td><td>{followUps.Count(a => a.Outcome == "goal")}</td><td>{group.Sum(g => g.Them.Goals)}</td></tr>");
            }
            Defence(before, "До");
            Defence(test, "После");
        }
        report.Append("""
            </table></section>
            <h3>Один старт, две версии защиты</h3>
            <p>Эта встреча выбрана по архиву E46.e до нового обучения. За команду слева прежний ИИ пропустил мяч после отбивания.
            В повторном матче составы и стартовые условия те же. С первого отличающегося действия игра может пойти иначе.</p>
            <nav><a href="match-16.html">№16 · До обучения</a><a href="match-17.html">№17 · После обучения</a></nav>
            <h2>Как играли по ролям</h2>
            <p>Доли времени на нужной половине поля считаются во время открытой игры. Приёмы засчитаны с начала движения, независимо от успеха в единоборстве.
            Повторный удар — следующий удар той же команды в течение двух секунд после отбивания. Удар вблизи ворот — с дистанции до 180 пикселей по длине поля.</p>
            <section><table><tr><th>Соперник</th><th>НП впереди</th><th>ЗЩ сзади</th><th>Подкаты</th><th>Силовые</th><th>Уходы</th><th>Нырки</th><th>Вблизи ворот</th><th>В воздухе</th><th>Пас-удары</th><th>Суперы</th><th>Повторные</th><th>Ловля</th><th>Фолы</th></tr>
            """);
        foreach (var group in test.GroupBy(x => x.Opponent))
        {
            var players = group.SelectMany(g => g.Us.Players).ToList();
            double steps = group.Sum(g => g.Us.OpenSteps);
            report.Append($"<tr><td>{Rival(group.Key)}</td><td>{group.Sum(g => g.Us.ForwardHigh) / steps:P1}</td><td>{group.Sum(g => g.Us.LastManHome) / steps:P1}</td>" +
                $"<td>{players.Sum(p => p.Slides)}</td><td>{players.Sum(p => p.Elbows)}</td><td>{players.Sum(p => p.Drives)}</td><td>{players.Sum(p => p.Dives)}</td>" +
                $"<td>{players.Sum(p => p.CloseShots)}</td><td>{players.Sum(p => p.AirShots)}</td><td>{players.Sum(p => p.PassShots)}</td><td>{players.Sum(p => p.Supers)}</td>" +
                $"<td>{players.Sum(p => p.FollowUps)}</td><td>{players.Sum(p => p.Catches)}</td><td>{players.Sum(p => p.Fouls)}</td></tr>");
        }
        report.Append("""
            </table></section>
            <h2>Кто успел на добивание</h2>
            <p>Показаны прямые голы из числа повторных ударов в тех же матчах. В промежутке возможен пас.
            На <a href="shots.html">карте ударов</a> выберите отдельную запись и тип «После отбивания», чтобы открыть момент в повторе.</p>
            <section><table><tr><th>Соперник</th><th>Новый ИИ · голы / удары</th><th>Соперник · голы / удары</th></tr>
            """);
        foreach (var group in test.GroupBy(x => x.Opponent))
        {
            string FollowUps(int offset)
            {
                var attempts = group.SelectMany(g => g.Game.Audit.Shots[g.Side ^ offset]).Where(a => a.FollowUp).ToList();
                return $"{attempts.Count(a => a.Outcome == "goal")} / {attempts.Count}";
            }
            report.Append($"<tr><td>{Rival(group.Key)}</td><td>{FollowUps(0)}</td><td>{FollowUps(1)}</td></tr>");
        }
        report.Append("""
            </table></section>
            <h2 id="watch">Контрольные точки</h2>
            <p>Первые пять игр показывают ход обучения. Затем идут парные игры со сменой сторон.
            Нажмите на название, чтобы открыть схему игры с перемоткой, переходами к голам и приёмам игроков обеих команд под управлением тренера.
            Для просмотра в Godot из корня проекта запустите <code>scripts\Play-Coach.ps1 -Replay &lt;путь к записи .json&gt;</code>.</p>
            <p>Пас считается точным при первом контакте партнёра с мячом. В таблице ниже показатели сгруппированы по персонажам,
            даже если в перерыве они поменялись позициями.</p>
            """);
        WriteCheckpoints(report, games, test, before, Rival);
    }

    internal static void Launchers(string dir, int count)
    {
        // Keep local links portable when the archive sits in artifacts/<name>.
        if (File.Exists(Path.Combine(dir, "..", "..", "scripts", "Play-Coach.ps1")))
        {
            for (int i = 0; i <= count; i++)
            {
                string file = i == 0 ? "Play" : $"match-{i}";
                string replay = i == 0 ? "" : $" -Replay \"%~dp0{file}.json\"";
                File.WriteAllText(Path.Combine(dir, file + ".cmd"),
                    "@echo off\r\npowershell.exe -NoProfile -File \"%~dp0..\\..\\scripts\\Play-Coach.ps1\"" +
                    replay + "\r\nif errorlevel 1 pause\r\n");
            }
        }
    }

    internal static StringBuilder Heading() => new("""
            <!doctype html><html lang="ru"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Тренировки 6 × 6</title>
            <style>
            :root{color-scheme:dark;background:#0e151a;color:#f4f6f7;font:16px/1.5 "Segoe UI",sans-serif;font-variant-numeric:tabular-nums}
            body{max-width:1060px;margin:auto;padding:3vw}h1{font-size:clamp(28px,5vw,52px);line-height:1.05;margin:12px 0}
            h2{margin:2em 0 .4em}p{color:#bbcad1;margin:8px 0}strong,small,a{color:#ffe177}a{font-weight:600;text-underline-offset:4px}
            table{width:100%;border-collapse:collapse;white-space:nowrap}th,td{text-align:right;border-bottom:1px solid #34434c;padding:9px}
            th:first-child,td:first-child{text-align:left}th{color:#bbcad1;font-size:14px}section{overflow:auto}
            article{margin:15px 0;background:#18242b;border-radius:12px;padding:18px}summary{cursor:pointer;color:#f4f6f7}
            details{margin-top:12px}nav{display:flex;gap:12px;flex-wrap:wrap}nav a{padding:9px 16px;border:1px solid #485b68;border-radius:10px}
            b{color:#71dafa}b.away{color:#ff997e}h3{margin:4px 0 8px}code{color:#e2eef5}small{letter-spacing:.12em}
            </style>
            """);

    internal void WriteCheckpoints(StringBuilder report, (string Title, Fixture Game, Review[] Feedback)[] games,
        Result[] test, Result[] before, Func<string, string> rival)
    {
        using var source = new StreamReader(typeof(Report).Assembly.GetManifestResourceStream("Replay.html")!);
        string template = source.ReadToEnd();
        for (int i = 0; i < games.Length; i++)
        {
            var (title, game, feedback) = games[i];
            string id = $"match-{i + 1}";
            game.SaveAndVerify(Path.Combine(dir, id + ".json"));
            string[][] Names(TeamLineup[] sides) => sides.Select((l, s) => l.Characters.ToArray()
                .Select(c => Player(game.Teams[s], c)).ToArray()).ToArray();
            var data = new
            {
                title, framesPerSecond = 20, teams = game.Teams.Select(Name), lineups = Names(game.First),
                secondLineups = Names(game.Second), frames = game.Frames,
                highlights = game.Highlights.Where(h => h.Index < game.Frames.Count)
                    .Select(h => new { index = h.Index, player = h.Object, move = h.Move }),
                fileLinks = new[] { new { label = "Все матчи", href = "index.html" },
                    new { label = "Следующий матч", href = $"match-{(i + 1) % games.Length + 1}.html" } }
            };
            File.WriteAllText(Path.Combine(dir, id + ".html"), template.Replace("__REPLAY_JSON__", JsonSerializer.Serialize(data)));
            report.Append($"<article><small>{i + 1:D2} &nbsp; / &nbsp; {id}.json</small><h3><a href='{id}.html'>▶ {Html(title)}</a></h3>" +
                $"<b>{Html(Name(game.Teams[0]))}</b> &nbsp; {game.Stats[0].Goals} – {game.Stats[1].Goals} &nbsp; <b class='away'>{Html(Name(game.Teams[1]))}</b>");
            for (int s = 0; s < 2; s++)
            {
                int team = game.Teams[s];
                var log = game.Stats[s];
                string label = $"{Html(Name(team))} · {(s == 0 ? "слева" : "справа")} · {Shape(game.First[s])} → {Shape(game.Second[s])}";
                report.Append($"<details><summary>{label} &nbsp; · &nbsp; Удары {log.Shots} &nbsp; Пасы {log.Completed}/{log.Passes} &nbsp; Сейвы {log.Saves}</summary>");
                if (feedback.Length != 0)
                    report.Append($"<p>{Html(feedback[s].Keep)}.</p><p><strong>Следующая игра</strong> &nbsp; {Html(feedback[s].Improve)}.</p>");
                report.Append("<section><table><tr><th>Игрок</th><th>Роль 1 → 2</th><th>HP</th><th>Сила</th><th>Скор.</th><th>Голы</th><th>Удары</th><th>Пасы</th><th>Приём</th><th>Перехват</th><th>Блоки</th><th>Сейвы</th></tr>");
                for (int c = 0; c < 6; c++)
                {
                    var p = log.Players[c];
                    var card = PlayerCards.Read(content.Rom, team, c);
                    string Role(TeamLineup l)
                    {
                        int slot = l.Characters.IndexOf((byte)c);
                        return game.Roles[s] ? slot switch
                            { 0 => "Ц1", 1 => "НП", 2 => "Ц2", 3 => "ПЗ", 4 => "ЗЩ", _ => "ВР" }
                            : CoachLineup.Role(l.Formation, slot) switch { "GK" => "ВР", "FW" => "НП", "DF" => "ЗЩ", _ => "ПЗ" };
                    }
                    report.Append($"<tr><td>{Html(Player(team, c))}</td><td>{Role(game.First[s])} → {Role(game.Second[s])}</td><td>{card.Hp}</td><td>{card.Strength}</td><td>{card.SpeedLetter}</td>" +
                        $"<td>{p.Goals}</td><td>{p.Shots}</td><td>{p.Completed}/{p.Passes}</td><td>{p.Received}</td><td>{p.Intercepted}</td><td>{p.Blocks}</td><td>{p.Saves}</td></tr>");
                }
                report.Append("</table></section></details>");
            }
            report.Append("</article>");
        }
        File.WriteAllText(Path.Combine(dir, "index.html"), report.ToString());
        using var chart = new StreamReader(typeof(Report).Assembly.GetManifestResourceStream("Shots.html")!);
        object[][] Attempts(Fixture game, int side, int file = 0) => game.Audit.Shots[side].Select(s =>
            new object[] { s.Distance, s.Y, s.Kind, s.Outcome, s.HighGoal, s.FollowUp,
                s.Player / 2, file, s.Frame, s.EndZ, s.Reason, s.EndY }).ToArray();
        var series = games.Select((t, i) => new
        {
            label = $"№{i + 1} · {Name(t.Game.Teams[0])} — {Name(t.Game.Teams[1])}",
            sides = t.Game.Teams.Select((team, side) => new { name = Name(team), shots = Attempts(t.Game, side, i + 1) })
        }).ToList();
        foreach (var group in test.GroupBy(g => g.Opponent))
        {
            var baseline = before.Where(v => v.Opponent == group.Key).ToList();
            series.Add(new
            {
                label = rival(group.Key) + $" · {group.Count()} матчей",
                sides = new[]
                {
                    new { name = "Новый ИИ", shots = group.SelectMany(g => Attempts(g.Game, g.Side)).ToArray() },
                    new { name = baseline.Count > 0 ? "До изменений" : "Соперник",
                        shots = baseline.Count > 0 ? baseline.SelectMany(g => Attempts(g.Game, g.Side)).ToArray()
                            : group.SelectMany(g => Attempts(g.Game, 1-g.Side)).ToArray() }
                }.AsEnumerable()
            });
            if (group.Key is "hard" or "fresh" or "control")
                series.Add(new
                {
                    label = $"По нашим воротам · {rival(group.Key)}",
                    sides = new[]
                    {
                        new { name = "После обучения", shots = group.SelectMany(g => Attempts(g.Game, 1 - g.Side)).ToArray() },
                        new { name = "До обучения", shots = baseline.SelectMany(g => Attempts(g.Game, 1 - g.Side)).ToArray() }
                    }.AsEnumerable()
                });
        }
        File.WriteAllText(Path.Combine(dir, "shots.html"), chart.ReadToEnd().Replace("__SHOTS_JSON__", JsonSerializer.Serialize(series)));
    }
}
