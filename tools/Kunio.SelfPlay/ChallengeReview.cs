using System.Net;
using System.Text;
using System.Text.Json;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;

namespace Kunio.SelfPlay;

/// <summary>Replay exactly the archived twelve pads. A current coach sees the same field before each
/// step and suggests a separate pad. Only the recorded input reaches ClassicMatch.Step.</summary>
internal sealed class ChallengeReview
{
    private sealed record Archive(byte[] Config, ushort Seed, byte[] Second, byte[] Pads, string FinalHash,
        bool Human, bool? Autoplay);

    private sealed record Decision(long Step, int Frame, int Half, int Remaining, int Owner, int Player, int Coach,
        int PlayerPress, int CoachPress);

    private sealed record Episode(Decision At, string Kind, string Label)
    {
        public string? Result { get; set; }
        public string Link => $"replay.html#step={At.Frame}";
    }

    private sealed class InputCounts
    {
        public int Forward { get; private set; }
        public int Back { get; private set; }
        public int NoDirection { get; private set; }
        public int A { get; private set; }
        public int B { get; private set; }
        public int Both { get; private set; }

        public void Add(int pad, int edge)
        {
            if ((pad & 3) == PadBot.Right) Forward++;
            if ((pad & 3) == PadBot.Left) Back++;
            if ((pad & 15) == 0) NoDirection++;
            if (edge == PadBot.A) A++;
            if (edge == PadBot.B) B++;
            if (edge == (PadBot.A | PadBot.B)) Both++;
        }
    }

    private sealed class Comparison
    {
        public int Steps { get; private set; }
        public int DifferentDirection { get; private set; }
        public int ActionSteps { get; private set; }
        public int DifferentPress { get; private set; }
        public InputCounts Player { get; } = new();
        public InputCounts Coach { get; } = new();

        public void Add(Decision d)
        {
            Steps++;
            if (((d.Player ^ d.Coach) & 15) != 0) DifferentDirection++;
            if ((d.PlayerPress | d.CoachPress) != 0) ActionSteps++;
            if (d.PlayerPress != d.CoachPress) DifferentPress++;
            Player.Add(d.Player, d.PlayerPress);
            Coach.Add(d.Coach, d.CoachPress);
        }
    }

    private readonly Comparison _all = new(), _carrying = new(), _without = new();
    private readonly List<Decision> _decisions = [];
    private readonly List<int[]> _frames = [];
    private readonly List<Episode> _episodes = [];
    private Episode? _pass;
    private Decision? _loose;
    private int _looseAge, _paused, _completed, _intercepted, _advanced, _retreated;
    private bool _restartCoach;

    internal static void Run(ResolvedContent content, string tapePath, string outputDir)
    {
        if (Directory.Exists(outputDir) && Directory.EnumerateFileSystemEntries(outputDir).Any())
            throw new IOException("Please use a new report directory.");
        using var stream = File.OpenRead(tapePath);
        if (stream.Length is <= 0 or > 8388608) throw new InvalidDataException("Invalid challenge file size.");
        var tape = JsonSerializer.Deserialize<Archive>(stream) ?? throw new InvalidDataException("Missing challenge.");
        if (!tape.Human || !tape.Autoplay.HasValue)
            throw new InvalidDataException("A --coach-record challenge with an explicit Autoplay flag is required.");
        if (tape.Seed == 0 || tape.FinalHash is not { Length: 16 } || !tape.FinalHash.All(Uri.IsHexDigit) ||
            tape.Pads is not { Length: > 0 } || tape.Pads.Length > 360000 * HumanControl.Humans || tape.Pads.Length % HumanControl.Humans != 0)
            throw new InvalidDataException("Invalid challenge seed, hash or pad count.");
        for (int i = 0; i < tape.Pads.Length; i++)
        {
            if (i % HumanControl.Humans == 0) continue; // Only the local P1 can pause or press opposite directions.
            byte pad = tape.Pads[i];
            if ((pad & 0x30) != 0 || (pad & 3) == 3 || (pad & 12) == 12)
                throw new InvalidDataException("Invalid coach buttons.");
        }

        var first = MatchConfig.Read(tape.Config);
        var second = MatchConfig.Read(tape.Second);
        foreach (var half in new[] { first, second })
        {
            TeamLineup Fixed(int side)
            {
                var defaults = TeamLineup.Default(side, TeamLineup.Positions);
                var actual = half.Lineup(side);
                return new TeamLineup(actual.Formation, actual.Characters, defaults.Controllers, defaults.Captain);
            }
            var expected = new MatchConfig(6, 6, team0: Teams.Japan1, team1: first.Team(1), lineup0: Fixed(0), lineup1: Fixed(1),
                overtime: false, penalties: false, goalReplays: false);
            if (!expected.ToBytes().SequenceEqual(half.ToBytes())) throw new InvalidDataException("Unsupported challenge rules.");
        }

        var review = new ChallengeReview();
        review.Simulate(content.Rom, tape, first, second);
        Directory.CreateDirectory(outputDir);
        review.Write(content, tape, first, second, outputDir);
    }

    private static bool Open(ReadOnlySpan<byte> ram) => ram[0x58] == 0 && ram[0x59] == 2 && ram[0x5C] == 0;
    private static int X(ReadOnlySpan<byte> ram) => ram[0x314] | ram[0x327] << 8;
    private static int Owner(ReadOnlySpan<byte> ram) => (ram[0x492] & 64) != 0 && ram[0x4D6] < 12 ? ram[0x4D6] : -1;

    private void Simulate(ClassicPrgRom rom, Archive tape, MatchConfig first, MatchConfig second)
    {
        var start = MatchStarter.Start(first, rom, tape.Seed);
        var match = start.Match(rom, new MatchRules(first, holdsBreaks: true));
        match.ViewRule = first.ViewRule;
        var facts = new List<MatchFact>();
        match.Facts = facts;
        CoachTeam Observe(MatchConfig half)
        {
            var observer = new CoachTeam(0, start.Teams[0], half.Team(0), half.Lineup(0));
            observer.Scout(start.Teams[1], half.Team(1), half.Lineup(1));
            return observer;
        }
        var coach = Observe(first);
        byte[] suggested = new byte[HumanControl.Humans];
        int prevPlayer = 0, prevCoach = 0;
        bool resumed = false;

        for (int offset = 0; offset < tape.Pads.Length; offset += HumanControl.Humans)
        {
            if (match.Over) throw new InvalidDataException("Unexpected pads after full time.");
            if (match.HalfBreak)
            {
                if (resumed) throw new InvalidDataException("Unexpected second break.");
                resumed = true;
                var pick = coach.Break(match.Ram);
                var saved = second.Lineup(0);
                if (pick.Formation != saved.Formation || !pick.Characters.SequenceEqual(saved.Characters))
                {
                    _restartCoach = true;
                    coach = Observe(second);
                }
                else coach.UpdateOpposition(second.Lineup(1));
                match.EndBreak(target =>
                {
                    for (int side = 0; side < 2; side++)
                        MatchRules.WriteLineup(target, side, second.Lineup(side), Teams.FirstCharacter(second.Team(side)));
                });
            }

            var ram = match.Ram;
            bool paused = match.Pause != 0;
            if (paused) { Array.Clear(suggested); _paused++; }
            else coach.Play(ram, match.Humans!, suggested);
            var input = tape.Pads.AsSpan(offset, HumanControl.Humans);
            bool live = !paused && Open(ram);
            int x = X(ram), move = ram[0x459] & 127;
            Decision? d = null;
            // Keep the frame immediately before the input. Omit menus and pause/countdown repeats.
            if (!paused && ram[0x58] == 0 && ram[0x59] is 1 or 2 or 3 or 6 && (ram[0x320] | ram[0x333]) != 0)
            {
                var frame = Fixture.Frame(ram);
                if (live) d = new Decision(match.Steps + 1, _frames.Count, frame[1], frame[0], frame[4], input[0], suggested[0],
                    input[0] & ~prevPlayer & 0xC0, suggested[0] & ~prevCoach & 0xC0);
                _frames.Add(frame);
            }
            prevPlayer = input[0];
            prevCoach = suggested[0];
            match.Step(input);
            if (paused || match.Pause != 0) continue;
            if (d != null) Measure(d, x, move, match.Ram, facts);
            else { _pass = null; _loose = null; }
        }
        if (!resumed || !match.Over || _frames.Count == 0 ||
            !string.Equals(match.Hash().ToString("X16"), tape.FinalHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Challenge failed full-match hash verification. Check the content pack and simulation.");
    }

    private void Measure(Decision d, int x, int move, ReadOnlySpan<byte> after, List<MatchFact> facts)
    {
        _all.Add(d);
        (d.Owner == 0 ? _carrying : _without).Add(d);
        _decisions.Add(d);
        bool released = false;
        foreach (var f in facts)
        {
            if (_pass != null && f.Action == MatchAction.Contact && f.Player is > 0 and < 12)
            {
                if ((f.Player & 1) == 0) { _completed++; _pass.Result = "Касание партнёра"; }
                else { _intercepted++; _pass.Result = "Касание соперника"; }
            }
            _pass = null;
            if (f.Player != 0) continue;
            if (f.Action == MatchAction.Pass)
            {
                released = true;
                _pass = new Episode(d, "pass", "Пас") { Result = "Без подтверждённого адресата" };
                _episodes.Add(_pass);
            }
            if (f.Action is MatchAction.Shot or MatchAction.PassShot)
            {
                released = true;
                _episodes.Add(new Episode(d, "shot", f.Action == MatchAction.PassShot ? "Пас-удар" : f.Detail != 0 ? "Суперудар" : "Удар"));
            }
            if (f.Action is MatchAction.PenaltyFoul or MatchAction.FreeKickFoul)
                _episodes.Add(new Episode(d, "foul", "Фол P1"));
        }

        if (!Open(after)) { _pass = null; _loose = null; return; }
        if (X(after) > x) _advanced++;
        if (X(after) < x) _retreated++;
        int next = after[0x459] & 127, owner = Owner(after);
        if (next != move)
        {
            string? action = next switch
            {
                0x22 => "Силовой приём", 0x23 => "Подкат", 0x24 or 0x2F when owner == 0 => "Уход с мячом",
                0x31 => "Нырок", _ => null
            };
            if (action != null) _episodes.Add(new Episode(d, "move", action));
        }

        // Separate direct dispossessions from released passes and shots. Stop at a restart,
        // new release, first subsequent owner, or one second of loose play.
        if (released) _loose = null;
        else if (d.Owner == 0 && owner != 0) { _loose = d; _looseAge = 0; }
        if (_loose == null) return;
        _looseAge++;
        if (owner >= 0 && (owner & 1) == 1) _episodes.Add(new Episode(_loose, "loss", "Потеря мяча"));
        if (owner >= 0 || _looseAge >= 20) _loose = null;
    }

    private static string Buttons(int pad)
    {
        if (pad == 0) return "—";
        string value = "";
        if ((pad & PadBot.Left) != 0) value += "←";
        if ((pad & PadBot.Right) != 0) value += "→";
        if ((pad & PadBot.Up) != 0) value += "↑";
        if ((pad & PadBot.Down) != 0) value += "↓";
        if ((pad & PadBot.A) != 0) value += " A";
        if ((pad & PadBot.B) != 0) value += " B";
        if ((pad & 0x10) != 0) value += " Start";
        if ((pad & 0x20) != 0) value += " Select";
        return value.Trim();
    }

    private void Write(ResolvedContent content, Archive tape, MatchConfig first, MatchConfig second, string dir)
    {
        var text = Strings.Create("ru", content.Text);
        string[] names = [text[$"team.{first.Team(0)}"], text[$"team.{first.Team(1)}"]];
        string[][] Lineups(MatchConfig c) => Enumerable.Range(0, 2).Select(s => c.Lineup(s).Characters.ToArray()
            .Select(ch => text[$"player.{c.Team(s)}.{ch}"]).ToArray()).ToArray();
        var lineups = Lineups(first);
        var secondLineups = Lineups(second);
        bool auto = tape.Autoplay == true;
        string source = auto ? "Автотест · P1 под управлением AutoPads" : "Запись игрока · P1";
        int Count(string kind) => _episodes.Count(e => e.Kind == kind);
        var outcomes = new
        {
            Passes = Count("pass"), Completed = _completed, Intercepted = _intercepted,
            Shots = Count("shot"), Losses = Count("loss"), Fouls = Count("foul"), Moves = Count("move"),
            ForwardSteps = _advanced, BackwardSteps = _retreated
        };
        // Surface a spaced sample of divergences. The JSON retains all open-play decisions.
        int last = -20, different = 0;
        long previous = -1;
        foreach (var d in _decisions)
        {
            if (previous + 1 != d.Step || ((d.Player ^ d.Coach) & 15) == 0) different = 0;
            previous = d.Step;
            if (((d.Player ^ d.Coach) & 15) != 0 && ++different == 20)
                _episodes.Add(new Episode(d, "direction", "Разное направление · 1 с"));
            if (d.Frame - last < 20 || d.PlayerPress == d.CoachPress) continue;
            last = d.Frame;
            _episodes.Add(new Episode(d, "buttons", "Разные нажатия"));
        }
        var events = _episodes.OrderBy(e => e.At.Frame).ToArray();
        int[] score = [_frames[^1][2], _frames[^1][3]];
        var report = new
        {
            tape.Human, tape.Autoplay, tape.Seed, tape.FinalHash, content.GameplayHash, Source = source,
            HashVerified = true, Steps = tape.Pads.Length / HumanControl.Humans, PausedSteps = _paused,
            Teams = names, Score = score, First = lineups, Second = secondLineups,
            Policy = CoachPlan.Trained, CoachReinitialized = _restartCoach, All = _all, Carrying = _carrying,
            WithoutBall = _without, Outcomes = outcomes, Episodes = events, Decisions = _decisions
        };
        void Save(string file, string body)
        {
            using var stream = new FileStream(Path.Combine(dir, file), FileMode.CreateNew, FileAccess.Write);
            using var writer = new StreamWriter(stream);
            writer.Write(body);
        }
        Save("review.json", JsonSerializer.Serialize(report));
        using var template = new StreamReader(typeof(ChallengeReview).Assembly.GetManifestResourceStream("Replay.html")!);
        var replay = new
        {
            title = source, framesPerSecond = first.SimulationFps, teams = names, lineups, secondLineups, frames = _frames,
            highlights = events.Select(e => new { index = e.At.Frame, player = 0, move = e.Label }),
            fileLinks = new[] { new { label = "К разбору P1", href = "index.html" } }
        };
        Save("replay.html", template.ReadToEnd().Replace("__REPLAY_JSON__", JsonSerializer.Serialize(replay)));

        static string Html(string label) => WebUtility.HtmlEncode(label);
        static string Rate(int n, int total) => total == 0 ? "—" : $"{100.0 * n / total:F1}%";
        var html = new StringBuilder($$"""
            <!doctype html><html lang="ru"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Разбор P1 · {{source}}</title>
            <style>
            :root{color-scheme:dark;background:#0e161c;color:#edf5fa;font:16px/1.5 "Segoe UI",sans-serif;font-variant-numeric:tabular-nums}
            body{max-width:1070px;margin:auto;padding:clamp(16px,4vw,48px)}
            h1{font-size:clamp(26px,4.6vw,50px);margin:10px 0;line-height:1.15}h2{margin:36px 0 8px}p{color:#bdced9;margin:8px 0}
            a,small,strong{color:#ffdc81}a{text-underline-offset:4px}small{font-weight:bold;letter-spacing:.08em}
            article{display:grid;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));gap:10px;margin:20px 0}
            div,details{background:#192730;border:1px solid #293d49;border-radius:12px;padding:14px}
            details{margin:12px 0}summary,button{cursor:pointer}b{color:#70dbfb}article b{display:block;font-size:30px}
            nav{display:flex;flex-wrap:wrap;gap:8px;margin:15px 0}nav a,button{background:#192730;border:1px solid #415361;
            border-radius:8px;padding:7px 12px;font:inherit;color:inherit;text-decoration:none}
            nav a:first-child,button[aria-pressed=true]{background:#ffdc81;color:#142129;border-color:transparent}
            section{overflow:auto}table{border-collapse:collapse;white-space:nowrap;width:100%}td,th{padding:10px;border-bottom:1px solid #314451;text-align:right}
            th,td:first-child{color:#bccdd9}th:first-child,td:first-child{text-align:left}td:nth-child(2){color:#70dbfb}
            tr:hover{background:#1d2b37}a:hover,button:hover{outline:2px solid #70dbfb}
            </style>
            <small>{{source}} &nbsp; / &nbsp; Хеш матча совпал</small>
            <h1>{{Html(names[0])}} &nbsp; {{score[0]}}–{{score[1]}} &nbsp; {{Html(names[1])}}</h1>
            <p>Позиция P1 в первом и втором тайме &nbsp; <b>{{Html(lineups[0][0])}} → {{Html(secondLineups[0][0])}}</b></p>
            <p>{{(auto ? "Техническая проверка с синтетическим вводом. По ней нельзя оценить игру человека." : "По отметке в файле P1 управлял игрок. Остальные позиции были под управлением ИИ.")}}</p>
            <nav><a href="replay.html">▶ Смотреть матч</a><a href="#events">Перейти к эпизодам</a><a href="review.json">Данные JSON</a></nav>
            <h2>Что сделал P1</h2>
            <article>
            <div>Точные пасы<b>{{outcomes.Completed}} / {{outcomes.Passes}}</b></div>
            <div>Удары<b>{{outcomes.Shots}}</b></div>
            <div>Потери без удара и паса<b>{{outcomes.Losses}}</b></div>
            <div>Фолы<b>{{outcomes.Fouls}}</b></div>
            </article>
            <p>Первое касание соперника после паса P1 отмечено {{outcomes.Intercepted}} раз. В открытой игре P1 сместился
            к чужим воротам на {{_advanced}} шагах и к своим на {{_retreated}}. Сравнение координат учитывает и вынужденное движение.</p>
            <h2>Какие кнопки выбрал бы текущий ИИ</h2>
            <p>ИИ наблюдал за тем же полем до каждого шага. Матч продолжался по записанным кнопкам всех двенадцати игроков.
            Расхождение с ИИ само по себе не доказывает ошибку и не показывает, чем закончился бы другой ход.</p>
            <section><table><tr><th>Ситуация</th><th>Шагов</th><th>Разное направление</th><th>Разные нажатия A/B</th></tr>
            """);
        void Row(string label, Comparison c) => html.Append($"<tr><td>{label}</td><td>{c.Steps}</td>" +
            $"<td>{c.DifferentDirection} · {Rate(c.DifferentDirection, c.Steps)}</td>" +
            $"<td>{c.DifferentPress} из {c.ActionSteps} · {Rate(c.DifferentPress, c.ActionSteps)}</td></tr>");
        Row("С мячом", _carrying);
        Row("Без мяча", _without);
        Row("Всего", _all);
        html.Append("""
            </table></section>
            <p>Сравниваем направление на каждом шаге открытой игры. Для A/B учитываем только шаги, когда хотя бы одна сторона
            нажала новую кнопку. Удержание не даёт повторных нажатий. Нажатия двух кнопок на одном шаге выделены отдельно.</p>
            <section><table><tr><th>Источник</th><th>Вперёд</th><th>Назад</th><th>Без направления</th><th>A</th><th>B</th><th>A+B</th></tr>
            """);
        void Inputs(string label, InputCounts c) => html.Append($"<tr><td>{label}</td><td>{c.Forward}</td><td>{c.Back}</td>" +
            $"<td>{c.NoDirection}</td><td>{c.A}</td><td>{c.B}</td><td>{c.Both}</td></tr>");
        Inputs(auto ? "P1 · автотест" : "P1 · запись", _all.Player);
        Inputs("ИИ · предложение", _all.Coach);
        html.Append($$"""
            </table></section>
            <details><summary>Как читать показатели</summary>
            <p>Пасы, удары и фолы взяты из событий открытой игры для P1. Пас-удар считается ударом. Пас учитывается как точный,
            если следующее событие до остановки — контакт партнёра. Касание не гарантирует дальнейшего владения.</p>
            <p>После утраты контроля P1 ждём до 20 шагов открытой игры. Если первым завладел мячом соперник,
            отмечаем потерю на исходном шаге. Пасы и удары P1 исключены. Подкат, силовой приём, уход и нырок
            отмечены по началу движения независимо от результата.</p>
            <p>Вперёд и назад считаются по горизонтальной кнопке, включая диагонали. Движение только вверх или вниз в эти
            столбцы не входит. Время на поле и владение определены по записи. ИИ получает только штатные наблюдения.
            {{(_restartCoach ? "В перерыве выбор состава у текущего ИИ отличался, поэтому он начал второй тайм заново с записанным составом." : "В перерыве состав текущего ИИ совпал с записью.")}}</p>
            <p>Всего {{report.Steps}} шагов. Из них {{_paused}} пришлись на паузу и отсчёт. В схеме пропущены паузы и экраны вне поля.
            В JSON номер шага начинается с единицы, индекс кадра схемы с нуля. Хеш симуляции {{tape.FinalHash}}.</p></details>
            <h2 id="events">Эпизоды P1</h2>
            <p>Нажмите на время до конца тайма, чтобы увидеть поле перед шагом. В таблице показаны все удерживаемые кнопки.
            Действие может начаться позже нажатия. Примеры разных нажатий разделены хотя бы 20 кадрами.
            Расхождение в направлении отмечено через 20 шагов подряд с разными кнопками движения.</p>
            <nav id="filters"><button data-filter="" aria-pressed="true">Все</button>
            <button data-filter="buttons">Нажатия A/B</button><button data-filter="direction">Направление</button>
            <button data-filter="pass">Пасы</button>
            <button data-filter="shot">Удары</button><button data-filter="loss">Потери</button>
            <button data-filter="move">Приёмы</button><button data-filter="foul">Фолы</button></nav>
            <section><table><thead><tr><th>Тайм · осталось</th><th>Событие</th><th>Мяч у P1</th><th>P1</th><th>ИИ</th><th>Результат паса</th></tr></thead><tbody>
            """);
        foreach (var e in events)
        {
            var d = e.At;
            html.Append($"<tr data-kind='{e.Kind}'><td><a href='{e.Link}'>▶ {d.Half} · {d.Remaining / 60}:{d.Remaining % 60:00}</a></td>" +
                $"<td>{e.Label}</td><td>{(d.Owner == 0 ? "Да" : "Нет")}</td><td>{Buttons(d.Player)}</td>" +
                $"<td>{Buttons(d.Coach)}</td><td>{e.Result ?? "—"}</td></tr>");
        }
        html.Append("""
            </tbody></table></section><p id="empty" hidden>Таких эпизодов в записи нет.</p>
            <script>
            const buttons=document.querySelectorAll('#filters button'), rows=document.querySelectorAll('tr[data-kind]');
            function choose(button){
              for(const b of buttons)b.setAttribute('aria-pressed',String(b===button));
              let count=0;
              for(const row of rows){
                row.hidden=!!button.dataset.filter && row.dataset.kind!==button.dataset.filter;
                if(!row.hidden)count++;
              }
              document.getElementById('empty').hidden=count>0;
            }
            for(const b of buttons)b.onclick=()=>choose(b);
            choose(buttons[0]);
            </script></html>
            """);
        Save("index.html", html.ToString());
        Console.WriteLine($"P1 {(auto ? "autoplay" : "player")} verified {tape.FinalHash}, {report.Steps} steps, " +
            $"{score[0]}-{score[1]}, {outcomes.Completed}/{outcomes.Passes} passes, {outcomes.Shots} shots, {outcomes.Losses} losses.");
    }
}
