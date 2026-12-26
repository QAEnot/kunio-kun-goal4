using System;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E18.k: the locker room's "Информация", as T358 02/89 (capture <c>locker-34-0289-row4</c>, client y = capture y − 8): the match's
/// settings and the current score, read only. Rows "Label:  value" (two spaces) from x 16 on a 24-px step from y 40: Режим (with
/// "(+от)" and "(+пк)" for a minibattle with overtimes and penalties), Переключение на SELECT, Кол-во игроков "a на b", Время тайма,
/// Скорость ботов; "⚽ Текущий матч:" at y 160 and "left score right" at y 184, both centred on a tile; "Выход" with the marker at
/// the bottom right, the only row. A, B or Start of the captain goes back.
/// </summary>
public sealed class InformationScreen : UiScreen
{
    /// <summary>T358 02/89: the label column, the first row, the row step, the current match's heading and line, the exit's text cell.</summary>
    public const int LabelX = 16, Top = 40, Step = 24, MatchY = 160, ScoreY = 184, ExitX = 208, ExitY = 208;

    private readonly MatchConfig _config;
    private readonly string _score;

    /// <param name="half">The half to come, 1-4 (checked; not shown).</param>
    /// <param name="score">The score of the left (host) team and the right one, "00-00" as T358 writes it.</param>
    public InformationScreen(Strings text, MatchConfig config, int half, string score, int pad) : base(text)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        if (half < 1 || half > 4) throw new ArgumentOutOfRangeException(nameof(half));
        if (pad < 0 || pad >= PadBindings.Pads) throw new ArgumentOutOfRangeException(nameof(pad));
        _score = score ?? throw new ArgumentNullException(nameof(score));
        Owners = 1 << pad;
        Init();
    }

    /// <summary>A, B or Start: back to the locker room.</summary>
    public event Action? Closed;

    /// <summary>The rows (label, value) as drawn.</summary>
    public (string Label, string Value)[] Rows()
    {
        Strings t = Text;
        MatchConfig c = _config;
        string mode = c.Mode switch
        {
            MatchMode.PenaltyTournament => t["menu.pk_tournament"],
            MatchMode.PenaltyTraining => t["menu.pk_training"],
            _ => t["menu.minibattle"] + (c.Overtime || c.Penalties ? " " : "") + (c.Overtime ? t["info.overtime"] : "") + (c.Penalties ? t["info.penalties"] : ""),
        };
        int left = c.HostTeam, right = left ^ 1;
        string Humans(int team) => c.Humans(team) > 0 ? c.Humans(team).ToString() : t["menu.cpu"];
        string bots = c.BotSpeed switch { BotSpeed.Medium => t["match.bot.medium"], BotSpeed.Hard => t["match.bot.hard"], _ => t["match.bot.normal"] };
        return new[]
        {
            (t["info.mode"], mode),
            (t["info.select"], t[c.SelectSwitch ? "menu.yes" : "menu.no"]),
            (t["info.players"], t.Format("info.versus", Humans(left), Humans(right))),
            (t["info.half_time"], Minutes(t, c.HalfSeconds / 60)),
            (t["info.bots"], bots),
        };
    }

    /// <summary>"2 Минуты": the Russian plural forms (one: 1, 21 …; few: 2-4, 22-24 …; many: the rest).</summary>
    public static string Minutes(Strings t, int n)
    {
        int d = n % 10, h = n % 100;
        string form = d == 1 && h != 11 ? "one" : d is >= 2 and <= 4 && h is < 12 or > 14 ? "few" : "many";
        return t.Format($"info.minutes.{form}", n);
    }

    /// <summary>The current match's line: "Япония 1 00-00 Италия" (the 1 is the team's name).</summary>
    public string MatchLine()
    {
        int left = _config.HostTeam, right = left ^ 1;
        return $"{Kunio.Client.Boot.TeamChoice.Name(Text, _config, left)} {_score} {Kunio.Client.Boot.TeamChoice.Name(Text, _config, right)}";   // E7.o
    }

    private static int TileCentre(string s, int width) => (width - UiCanvas.Measure(s)) / 2 & ~7;

    protected override void Build()
    {
        Elements.Add(new UiHeader(Text["locker.info"]) { Y = 16, X = 80 });
        Elements.Add(new Body(this) { Y = Top });
    }

    public override bool Pointer(int x, int y, bool click)
    {
        if (click) Command(PadBits.A);
        return true;
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & (PadBits.A | PadBits.B | PadBits.Start)) != 0) Closed?.Invoke();
        return true;
    }

    private sealed class Body : UiElement
    {
        private readonly InformationScreen _s;
        public Body(InformationScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            (string Label, string Value)[] rows = _s.Rows();
            for (int i = 0; i < rows.Length; i++)
                canvas.Text(LabelX, Y + InformationScreen.Step * i, rows[i].Label + ":  " + rows[i].Value, UiColors.Text);
            string heading = UiHeader.Ball + " " + _s.Text["info.match"];          // T358: centred without its colon
            canvas.Text(TileCentre(heading, canvas.Width), MatchY, heading + ":", UiColors.Text);
            string line = _s.MatchLine();
            canvas.Text(TileCentre(line, canvas.Width), ScoreY, line, UiColors.Text);
            canvas.Marker(ExitX - 10, ExitY);                                   // as 02/88: the marker 2 px left of its cell
            canvas.Text(ExitX, ExitY, _s.Text["forecast.exit"], UiColors.Text);
        }
    }
}
