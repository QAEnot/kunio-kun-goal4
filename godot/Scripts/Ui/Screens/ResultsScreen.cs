using System;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E14.g: between the games of a series: the two teams with the match's score and the series score; A or Start of player 1 goes on to the
/// next pick (team select).
/// </summary>
public sealed class ResultsScreen : UiScreen
{
    private readonly string[] _teams;
    private readonly int[] _goals, _wins;

    /// <param name="teams">Team 1's and team 2's names.</param>
    /// <param name="goals">Their goals in the match.</param>
    /// <param name="wins">Their wins in the series so far, this match counted.</param>
    /// <param name="winner">0 or 1, -1 for a draw.</param>
    public ResultsScreen(Strings text, string[] teams, int[] goals, int[] wins, int winner) : base(text)
    {
        _teams = teams ?? throw new ArgumentNullException(nameof(teams));
        _goals = goals ?? throw new ArgumentNullException(nameof(goals));
        _wins = wins ?? throw new ArgumentNullException(nameof(wins));
        if (teams.Length != 2 || goals.Length != 2 || wins.Length != 2) throw new ArgumentException("Two teams.");
        if (winner < -1 || winner > 1) throw new ArgumentOutOfRangeException(nameof(winner));
        Winner = winner;
        Owners = 1;
        Init();
    }

    public int Winner { get; }

    /// <summary>A or Start: the next game.</summary>
    public event Action? Next;
    public event Action? Statistics;

    protected override void Build()
    {
        Elements.Add(new UiHeader(Text["results.title"]) { Y = 24 });
        Elements.Add(new Body(this) { Y = 56 });
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & PadBits.Select) != 0) Statistics?.Invoke();
        else if ((pressed & (PadBits.A | PadBits.Start)) != 0) Next?.Invoke();
        return true;
    }

    private sealed class Body : UiElement
    {
        private readonly ResultsScreen _s;
        public Body(ResultsScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            Strings t = _s.Text;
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
            if (_s.Statistics != null) canvas.Centred(Y + 100, t["stats.results"], UiColors.Picked);
            canvas.Centred(Y + 120, t["results.next"], UiColors.Other);
        }
    }
}
