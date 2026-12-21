using System;
using System.Linq;

namespace Kunio.Game.Content.Packs;

// Editor and display ticks are 1/60 s. Positions are offsets from the layer's editable anchor.
public sealed record StadiumKey(int Tick, int X, int Y);

public sealed record StadiumSegment(ClipTrigger Trigger, int Start, int Length, StadiumKey[] Keys)
{
    internal bool Valid(int limit)
    {
        if (!Enum.IsDefined(Trigger) || Start < 0 || Length < 1 || Length > limit || Start > limit - Length ||
            Keys == null || Keys.Length > StadiumTimeline.MaxKeys) return false;
        int previous = -1;
        foreach (var key in Keys)
        {
            if (key == null || key.Tick <= previous || key.Tick >= Length ||
                key.X < -StadiumFile.PitchWidth || key.X > StadiumFile.PitchWidth ||
                key.Y < -StadiumFile.PitchHeight || key.Y > StadiumFile.PitchHeight) return false;
            previous = key.Tick;
        }
        return true;
    }

    public (int X, int Y) Offset(int tick)
    {
        int x = 0, y = 0, t = 0;
        foreach (var key in Keys)
        {
            if (tick < key.Tick)
            {
                int Interpolate(int from, int to) => from + (to - from) * (tick - t) / (key.Tick - t);
                return (Interpolate(x, key.X), Interpolate(y, key.Y));
            }
            (x, y, t) = (key.X, key.Y, key.Tick);
        }
        return (x, y);
    }
}

public sealed record StadiumTimeline(int Period, StadiumSegment[] Segments)
{
    public const int DefaultPeriod = 360, MaxPeriod = 3600, EventTicks = 120, MaxSegments = 32, MaxKeys = 32;

    public bool Valid()
    {
        if (Period is < 1 or > MaxPeriod || Segments == null || Segments.Length is < 1 or > MaxSegments) return false;
        for (int i = 0; i < Segments.Length; i++)
        {
            var s = Segments[i];
            if (s == null || !s.Valid(s.Trigger == ClipTrigger.Always ? Period : EventTicks)) return false;
            for (int j = 0; j < i; j++)
            {
                var other = Segments[j];
                if (other.Trigger == s.Trigger && s.Start < other.Start + other.Length && other.Start < s.Start + s.Length)
                    return false;
            }
        }
        return true;
    }

    public StadiumTimeline Copy() => Scale(1, 1);
    public StadiumTimeline Scale(int numerator, int denominator) => new(Period, Segments.Select(s => s with
    {
        Keys = s.Keys.Select(k => k with { X = k.X * numerator / denominator, Y = k.Y * numerator / denominator }).ToArray()
    }).ToArray());

    // A matching reaction replaces the ordinary track for the event window, including its gaps.
    // Specific goals outrank the shared goal track. All layers use the same event origin.
    public (int Tick, int X, int Y)? Sample(long frame, ClipTrigger trigger, int elapsed)
    {
        int tick = (int)(frame % Period);
        ClipTrigger active = ClipTrigger.Always;
        if (trigger != ClipTrigger.Always && elapsed is >= 0 and < EventTicks)
        {
            foreach (var s in Segments)
            {
                if (s.Trigger == trigger) { active = trigger; break; }
                if (s.Trigger == ClipTrigger.Goal && trigger is ClipTrigger.HomeGoal or ClipTrigger.AwayGoal)
                    active = ClipTrigger.Goal;
            }
            if (active != ClipTrigger.Always) tick = elapsed;
        }
        foreach (var s in Segments)
        {
            if (s.Trigger != active || tick < s.Start || tick >= s.Start + s.Length) continue;
            int local = tick - s.Start;
            var (x, y) = s.Offset(local);
            return (local, x, y);
        }
        return null;
    }
}
