using System;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Input;

/// <summary>
/// E6.h: local play of an extended line-up (research/notes/TWELVE_PLAYERS.md §3.7, developer 2026-12-08): up to four local pads, pad k
/// plays human k + 1; humans 5-12 play over the network only (E5), so their pad bytes stay 0.
/// </summary>
public static class LocalHumans
{
    /// <summary>The four local pad bytes into the twelve by human number (index 0 = human 1).</summary>
    public static void Spread(ReadOnlySpan<byte> local, Span<byte> byHuman)
    {
        if (local.Length != PadBindings.Pads) throw new ArgumentException("Four pad bytes are required.", nameof(local));
        if (byHuman.Length != HumanControl.Humans) throw new ArgumentException("Twelve pad bytes are required.", nameof(byHuman));
        byHuman.Clear();
        local.CopyTo(byHuman);
    }

    /// <summary>Null when every human of <paramref name="config"/> has a local pad (numbers 1-4), else the reason.</summary>
    public static string? Check(MatchConfig config)
    {
        if (config is null) throw new ArgumentNullException(nameof(config));
        for (int team = 0; team < 2; team++)
            foreach (byte human in config.Lineup(team).Controllers)
                if (human > PadBindings.Pads) return $"human {human} has no local pad (local play: humans 1-{PadBindings.Pads}; more over the network)";
        return null;
    }
}
