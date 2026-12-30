using System;
using Kunio.Game.Content.Statistics;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.g: between the games of a series: the two teams with the match's score and the series score; A or Start of player 1 goes on to the
/// next pick or, after the series awards, a fresh setup.
/// </summary>
public sealed class ResultsScreen : UiScreen
{
    private readonly string[] _teams;
    private readonly int[] _goals, _wins;

    private readonly int _target, _games;
    public MinibattleLeaders? Leaders { get; }
    private int _page;
    private int Pages => Leaders == null ? 0 : Math.Max(Leaders.Scorers.Length, Math.Max(Leaders.Defenders.Length, Leaders.Keepers.Length));

    /// <param name="teams">Team 1's and team 2's names.</param>
    /// <param name="goals">Their goals in the match.</param>
    /// <param name="wins">Their wins in the series so far, this match counted.</param>
    /// <param name="winner">0 or 1, -1 for a draw.</param>
    /// <param name="target">Wins needed, zero for modes without a target.</param>
    /// <param name="games">Number of games including draws.</param>
    /// <param name="leaders">Only present on the final screen.</param>
    public ResultsScreen(Strings text, string[] teams, int[] goals, int[] wins, int winner,
        int target = 0, int games = 0, MinibattleLeaders? leaders = null, bool endedEarly = false) : base(text)
    {
        _teams = teams ?? throw new ArgumentNullException(nameof(teams));
        _goals = goals ?? throw new ArgumentNullException(nameof(goals));
        _wins = wins ?? throw new ArgumentNullException(nameof(wins));
        if (teams.Length != 2 || goals.Length != 2 || wins.Length != 2) throw new ArgumentException("Two teams.");
        if (winner < -1 || winner > 1) throw new ArgumentOutOfRangeException(nameof(winner));
        Winner = winner;
        _target = target;
        _games = games;
        Leaders = leaders;
        EndedEarly = endedEarly;
        Owners = 1;
        Init();
    }

    public int Winner { get; }
    public bool EndedEarly { get; }

    /// <summary>A or Start continues from the result.</summary>
    public event Action? Next;
    public event Action? FinishSeries;
    public event Action? Statistics;
    public event Action? Highlights;

    protected override void Build()
    {
        if (Leaders != null)
        {
            Elements.Add(new UiHeader(Text[EndedEarly ? "results.early" : "results.final"], rules: true) { Y = 12 });
            Elements.Add(new Summary(this, Leaders));
            return;
        }
        Elements.Add(new UiHeader(Text["results.title"]) { Y = 24 });
        Elements.Add(new Body(this) { Y = 56 });
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & PadBits.B) != 0)
        {
            if (Leaders != null) Highlights?.Invoke();
            else FinishSeries?.Invoke();
        }
        else if ((pressed & PadBits.Select) != 0) Statistics?.Invoke();
        else if ((pressed & (PadBits.A | PadBits.Start)) != 0) Next?.Invoke();
        else if (Pages > 1 && (pressed & (PadBits.Left | PadBits.Right)) != 0)
            _page = UiElement.Cycle(_page, (pressed & PadBits.Right) != 0 ? 1 : -1, Pages);
        return true;
    }

    private sealed class Summary(ResultsScreen screen, MinibattleLeaders leaders) : UiElement
    {
        public override void Draw(UiCanvas c, bool focused)
        {
            Strings t = screen.Text;
            if (screen.Pages > 1) screen.Arrows(8, 159, 240, 14);
            if (screen.Highlights != null)
            {
                screen.Click(8, 180, 240, 14, () => screen.Command(PadBits.B));
                c.Centred(184, $"B — {t["highlights.title"]}", UiColors.Picked);
            }
            if (screen.Statistics != null) screen.Click(8, 195, 240, 14, () => screen.Command(PadBits.Select));
            screen.Click(8, 210, 240, 14, () => screen.Command(PadBits.A));
            var wins = screen._wins;
            c.Centred(31, screen.Winner < 0 ? t["results.tied"] : t.Format("results.champion", screen.Winner + 1), UiColors.Picked);
            c.Centred(44, $"{t["stats.wins"]}   {wins[0]} : {wins[1]}", UiColors.Text);
            c.Centred(57, t.Format("results.games", screen._games, screen._games - wins[0] - wins[1]), UiColors.Tab);
            c.Centred(70, $"{t["results.last"]}   {screen._goals[0]} : {screen._goals[1]}", UiColors.Tab);
            if (leaders.Games == screen._games)
            {
                DrawAwards(c, t, leaders, screen._page, screen.Pages, 85, 26);
            }
            else c.Centred(124, t["results.missing"], UiColors.Tab);
            if (screen.Statistics != null) c.Centred(199, t["stats.results"], UiColors.Tab);
            c.Centred(213, t["results.setup"], UiColors.Text);
        }
    }

    internal static void DrawAwards(UiCanvas c, Strings t, MinibattleLeaders leaders, int page, int pages, int y, int step)
    {
        Award(y, t["results.scorer"], t["stats.goals"], leaders.Scorers);
        Award(y + step, t["results.defender"], t["results.defences"], leaders.Defenders);
        Award(y + 2 * step, t["results.keeper"], t["results.saves"], leaders.Keepers);
        if (pages > 1)
            c.Centred(y + 3 * step, $"{t["results.ties"]} {page + 1}/{pages}", UiColors.Tab);

        void Award(int y, string title, string metric, MinibattleLeader[] list)
        {
            c.Text(16, y, title, UiColors.Picked);
            if (list.Length == 0) { c.Text(232, y, "—", UiColors.Tab); return; }
            var player = list[page % list.Length];
            string value = $"{metric} {player.Count}";
            c.Text(240 - UiCanvas.Measure(value), y, value, UiColors.Tab);
            static string Cut(string s, int n) => s.Length <= n ? s : s[..n];
            c.Text(16, y + 12, $"{player.Team + 1}  {Cut(player.Name, 12)}  {Cut(player.Club, 11)}", UiColors.Text);
        }
    }

    private sealed class Body : UiElement
    {
        private readonly ResultsScreen _s;
        public Body(ResultsScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            Strings t = _s.Text;
            if (_s.Statistics != null) _s.Click(8, Y + 104, 240, 14, () => _s.Command(PadBits.Select));
            _s.Click(8, Y + 120, 240, 14, () => _s.Command(PadBits.A));
            for (int i = 0; i < 2; i++)
            {
                int y = Y + 20 * i;
                byte colour = _s.Winner == i ? UiColors.Text : UiColors.Other;
                canvas.Text(40, y, _s._teams[i], colour);
                canvas.Text(200, y, _s._goals[i].ToString(), colour);
            }
            string result = _s.Winner < 0 ? t["results.draw"] : t.Format("results.winner", _s._teams[_s.Winner]);
            canvas.Centred(Y + 56, result, UiColors.Text);
            canvas.Centred(Y + 80, t.Format("results.series", _s._wins[0].ToString("00"), _s._wins[1].ToString("00")), UiColors.Other);
            if (_s._target > 0) canvas.Centred(Y + 92, t.Format("results.target", _s._target), UiColors.Tab);
            if (_s.Statistics != null) canvas.Centred(Y + 108, t["stats.results"], UiColors.Picked);
            canvas.Centred(Y + 124, t["results.next"], UiColors.Other);
            if (_s.FinishSeries != null)
            {
                _s.Click(8, Y + 136, 240, 14, () => _s.Command(PadBits.B));
                canvas.Centred(Y + 140, $"B — {t["settings.end"]}", UiColors.Other);
            }
        }
    }
}
