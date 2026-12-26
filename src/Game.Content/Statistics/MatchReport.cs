using System.Text.Json.Serialization;

namespace Kunio.Game.Content.Statistics;

// Rows are keyed by participation, not by the object a human happened to control at kickoff.
public sealed record Participant(int Id, int Side, int Human, string Player, int Position, string Role, int Character,
    int Shirt, string CharacterName)
{
    /// <summary>Position label for this match. Career and earlier reports keep their separate shirt and position labels.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MatchNumber { get; init; }
}

public sealed record Row(Participant Participant, bool Active, Counters Stats);

public sealed record SideReport(int Side, int Team, string TeamId, string Name, int Formation, int Score, Counters Stats);

public sealed record MatchReport(string SeriesId, int Game, string Mode, string MatchId, string Status, int Step, int Half, int ClockSeconds,
    bool Shootout, SideReport[] Teams, Row[] Rows)
{
    public int Version => 1;
}

public sealed record JournalEntry(int Step, int Half, int ClockSeconds, string Event, int? Actor, int? Other,
    string? Shot, int? Detail, bool Shootout, Participant? Participant = null);

public sealed class Counters
{
    [JsonInclude] public long PossessionFrames { get; internal set; }
    // Same exact frame length as StepClock. Round once per total.
    public long PossessionMs => PossessionFrames * 10_000_000_000L / 600_988_000L;
    [JsonInclude] public int Passes { get; internal set; }
    [JsonInclude] public int Assists { get; internal set; }
    [JsonInclude] public int Goals { get; internal set; }
    [JsonInclude] public int OwnGoals { get; internal set; }
    [JsonInclude] public int Shots { get; internal set; }
    [JsonInclude] public int Missed { get; internal set; }
    [JsonInclude] public int BlockedByOpponent { get; internal set; }
    [JsonInclude] public int Blocks { get; internal set; }
    [JsonInclude] public int SuccessfulDefences { get; internal set; }
    [JsonInclude] public int ThrowIns { get; internal set; }
    [JsonInclude] public int GoalKicks { get; internal set; }
    [JsonInclude] public int Corners { get; internal set; }
    [JsonInclude] public int CornersConceded { get; internal set; }
    [JsonInclude] public int ThrowInsConceded { get; internal set; }
    [JsonInclude] public int GoalKicksConceded { get; internal set; }
    [JsonInclude] public int FreeKickFouls { get; internal set; }
    [JsonInclude] public int PenaltyFouls { get; internal set; }
    public int Fouls => FreeKickFouls + PenaltyFouls;
    [JsonInclude] public PenaltyStats PenaltyMode { get; private set; } = new();
    [JsonInclude] public ShotCounts Caught { get; private set; } = new();
    [JsonInclude] public ShotCounts Deflected { get; private set; } = new();

    internal Counters Copy()
    {
        var copy = (Counters)MemberwiseClone();
        copy.Caught = Caught.Copy();
        copy.Deflected = Deflected.Copy();
        copy.PenaltyMode = PenaltyMode.Copy();
        return copy;
    }
}

public sealed class PenaltyStats
{
    [JsonInclude] public int Attempts { get; internal set; }
    [JsonInclude] public int Shots { get; internal set; }
    [JsonInclude] public int Goals { get; internal set; }
    [JsonInclude] public int Missed { get; internal set; }
    [JsonInclude] public int SavedByOpponent { get; internal set; }
    [JsonInclude] public int AttemptsSaved { get; internal set; }
    [JsonInclude] public int Caught { get; internal set; }
    [JsonInclude] public int Deflected { get; internal set; }
    internal PenaltyStats Copy() => (PenaltyStats)MemberwiseClone();
}

public sealed class ShotCounts
{
    [JsonInclude] public int Normal { get; private set; }
    [JsonInclude] public int Super { get; private set; }
    [JsonInclude] public int PassShot { get; private set; }
    public int Total => Normal + Super + PassShot;
    internal void Count(string kind)
    {
        switch (kind)
        {
            case "super": Super++; break;
            case "passShot": PassShot++; break;
            default: Normal++; break;
        }
    }

    internal ShotCounts Copy() => (ShotCounts)MemberwiseClone();
}
