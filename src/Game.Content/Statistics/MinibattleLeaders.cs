using System;
using System.Collections.Generic;
using System.Linq;

namespace Kunio.Game.Content.Statistics;

/// <summary>One footballer may change positions, controllers or host side during a series.</summary>
public sealed record MinibattleLeader(int Team, string Club, string Name, int Count);

public sealed class MinibattleLeaders
{
    public MinibattleLeader[] Scorers { get; }
    public MinibattleLeader[] Defenders { get; }
    public MinibattleLeader[] Keepers { get; }
    public int Games { get; }

    [System.Text.Json.Serialization.JsonConstructor]
    public MinibattleLeaders(int games, MinibattleLeader[] scorers, MinibattleLeader[] defenders, MinibattleLeader[] keepers)
    {
        Games = games;
        Scorers = scorers;
        Defenders = defenders;
        Keepers = keepers;
    }

    internal bool Valid(int games) => Games == games && Valid(Scorers) && Valid(Defenders) && Valid(Keepers);
    private static bool Valid(MinibattleLeader[]? group) => group != null && group.All(p =>
        p is { Team: 0 or 1, Count: > 0, Name: not null, Club: not null });

    public MinibattleLeaders(IEnumerable<MatchReport> reports)
    {
        var games = reports.Where(g => g is { Mode: "minibattle", Status: "finished" }).ToArray();
        Games = games.Length;
        var players = games.SelectMany(g => g.Rows.Select(r => (Side: g.Teams[r.Participant.Side], Row: r)))
            .GroupBy(p => (p.Side.Team, p.Side.TeamId, p.Row.Participant.Character)).ToArray();

        MinibattleLeader[] Top(Func<Row, int> count)
        {
            var ranked = players.Select(p => new MinibattleLeader(p.Key.Team, p.First().Side.Name,
                p.First().Row.Participant.CharacterName, p.Sum(r => count(r.Row))))
                .Where(p => p.Count > 0).OrderByDescending(p => p.Count).ThenBy(p => p.Team).ToArray();
            return ranked.Length == 0 ? [] : ranked.TakeWhile(p => p.Count == ranked[0].Count).ToArray();
        }

        // Shootout kicks are separate from match goals. Saves include the deciding shootout.
        Scorers = Top(r => r.Stats.Goals);
        Defenders = Top(r => r.Participant.Role == "GK" ? 0 : r.Stats.SuccessfulDefences);
        Keepers = Top(r => r.Participant.Role != "GK" ? 0 : r.Stats.Caught.Total + r.Stats.Deflected.Total
            + r.Stats.PenaltyMode.Caught + r.Stats.PenaltyMode.Deflected);
    }
}
