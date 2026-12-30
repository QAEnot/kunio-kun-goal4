using System.Collections.Generic;
using System.Linq;
using Kunio.Game.Core.Flow;

namespace Kunio.Game.Content.Statistics;

/// <summary>Local results in logical team order. Side 1 is the visitor for this game,
/// independent of which goal the teams defend after the break.</summary>
public sealed class MinibattleSummary
{
    public sealed record Pair(int First, int Second);
    public Pair? Goals { get; }
    public Pair? Away { get; }
    public Pair? Last { get; }
    public bool LastShootout { get; }
    public bool Complete => Goals != null;
    private readonly Pair? _wins;

    public bool Edited(Series series) => _wins is { } w &&
        (w.First != series.Wins(0) || w.Second != series.Wins(1));

    public MinibattleSummary(int games, string? seriesId, string? lastId, IEnumerable<MatchReport> reports)
    {
        if (games == 0)
        {
            Goals = Away = _wins = new Pair(0, 0);
            return;
        }
        if (string.IsNullOrEmpty(seriesId)) return;
        var rows = reports.Where(r => r.Mode == "minibattle" && r.Status == "finished"
            && r.SeriesId == seriesId && r.Game >= 1 && r.Game <= games)
            .GroupBy(r => r.Game);
        int[] goals = new int[2], away = new int[2], wins = new int[2];
        var seen = new HashSet<string>();
        foreach (var group in rows)
        {
            var game = group.First();
            if (group.Any(r => r.MatchId != game.MatchId)
                || game.Teams.Length != 2 || game.Teams[0].Team == game.Teams[1].Team
                || game.Teams[0].Side == game.Teams[1].Side
                || game.Teams.Any(t => t.Team is < 0 or > 1 || t.Side is < 0 or > 1 || t.Score < 0) || !seen.Add(game.MatchId)) continue;
            var first = game.Teams.Single(t => t.Team == 0);
            var second = game.Teams.Single(t => t.Team == 1);
            if (game.Game == games && game.MatchId == lastId)
            {
                Last = new Pair(first.Score, second.Score);
                LastShootout = game.Shootout;
            }
            if (first.Score != second.Score) wins[first.Score > second.Score ? 0 : 1]++;
            foreach (var team in game.Teams)
            {
                // Shootout kicks have separate counters. Own goals count for the opponent.
                var opponent = team.Team == 0 ? second : first;
                int scored = game.Shootout ? team.Stats.Goals + opponent.Stats.OwnGoals : team.Score;
                goals[team.Team] += scored;
                if (team.Side == 1) away[team.Team] += scored;
            }
        }
        if (seen.Count != games || Last == null) return;
        Goals = new Pair(goals[0], goals[1]);
        Away = new Pair(away[0], away[1]);
        _wins = new Pair(wins[0], wins[1]);
    }
}
