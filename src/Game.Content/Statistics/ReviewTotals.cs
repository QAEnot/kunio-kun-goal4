using System.Collections.Generic;
using System.Linq;

namespace Kunio.Game.Content.Statistics;

public sealed record ReviewPlayer(int Team, string TeamName, Participant Who, Counters[] Lines, bool Overall);

/// <summary>Logical teams survive a change of host side. Keep separate player rows for each club, character and role.</summary>
public sealed class ReviewTotals
{
    public SideReport[][] Teams { get; }
    public ReviewPlayer[] Players { get; }
    public int[] Wins { get; } = new int[2];

    public ReviewTotals(IReadOnlyList<MatchReport> games)
    {
        Teams = new SideReport[2][];
        for (int i = 0; i < 2; i++)
            Teams[i] = games.Select(game => game.Teams.Single(t => t.Team == i)).ToArray();
        for (int i = 0; i < games.Count; i++)
        {
            int a = Teams[0][i].Score, b = Teams[1][i].Score;
            if (a != b) Wins[a > b ? 0 : 1]++;
        }

        var rows = games.SelectMany(game => game.Rows.Select(row => (Side: game.Teams[row.Participant.Side], Who: row.Participant, row.Stats)));
        var players = new List<ReviewPlayer>();
        foreach (var group in rows.GroupBy(r => (r.Side.Team, r.Who.Human, r.Who.Player))
                     .OrderBy(g => g.Key.Team).ThenBy(g => g.Key.Human == 0).ThenBy(g => g.Key.Human))
        {
            var slots = group.GroupBy(r => (r.Side.TeamId, r.Who.Character, r.Who.Position, r.Who.Role)).ToArray();
            if (group.Key.Human > 0 && slots.Length > 1)
                players.Add(new(group.Key.Team, "", group.First().Who, group.Select(r => r.Stats).ToArray(), true));
            foreach (var slot in slots)
                players.Add(new(group.Key.Team, slot.First().Side.Name, slot.First().Who, slot.Select(r => r.Stats).ToArray(), false));
        }
        Players = players.ToArray();
    }
}
