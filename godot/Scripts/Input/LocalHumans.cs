using System;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Input;

/// <summary>
/// E6.h: local play of an extended line-up (research/notes/TWELVE_PLAYERS.md §3.7, developer 2026-12-08): up to four local pads, which
/// play the line-up's humans in the order of their numbers (pad 0 the lowest). Side 0's humans are odd, side 1's even
/// (<see cref="TeamLineup"/>), so a 1 v 3 has humans 1, 2, 4, 6. More humans play over the network only (E5).
/// </summary>
public static class LocalHumans
{
    /// <summary>The human number of each local pad (0: none) for <paramref name="config"/>, or null with more humans than pads.</summary>
    public static byte[]? Map(MatchConfig config)
    {
        if (config is null) throw new ArgumentNullException(nameof(config));
        var map = new byte[PadBindings.Pads];
        int n = 0;
        for (int human = 1; human <= HumanControl.Humans; human++)
        {
            bool present = false;
            for (int team = 0; team < 2; team++)
                foreach (byte c in config.Lineup(team).Controllers) present |= c == human;
            if (!present) continue;
            if (n == map.Length) return null;
            map[n++] = (byte)human;
        }

        return map;
    }

    /// <summary>Local pads stay with the same human when the field sides change.</summary>
    internal static int CaptainPad(MatchConfig config, int team)
    {
        int captain = config.Lineup(team).Captain;
        if (captain == 0) return 0;
        var map = Map(config);
        if (map == null) return team;
        return Math.Max(0, Array.IndexOf(map, (byte)captain));
    }

    internal static int SettingsPad(MatchConfig config) =>
        config.Mode == MatchMode.Minibattle && config.Humans(config.HostTeam) > 0
            ? CaptainPad(config, config.HostTeam) : 0;

    // The classic engine takes pad bytes in field order. MatchStarter lists
    // the human occupying each engine slot, while the keyboard stays in human order.
    internal static void ClassicPads(ReadOnlySpan<byte> local, ReadOnlySpan<byte> map,
        ReadOnlySpan<byte> padHumans, Span<byte> result)
    {
        for (int i = 0; i < result.Length; i++)
        {
            int pad = padHumans[i] == 0 ? -1 : map.IndexOf(padHumans[i]);
            result[i] = pad < 0 ? (byte)0 : local[pad];
        }
    }

    /// <summary>Null when every human of <paramref name="config"/> has a local pad, else the reason.</summary>
    public static string? Check(MatchConfig config) =>
        Map(config) == null ? $"more than {PadBindings.Pads} humans: local play has {PadBindings.Pads} pads (more over the network)" : null;

    /// <summary>The four local pad bytes into the twelve by human number (index 0 = human 1) through <paramref name="map"/>.</summary>
    public static void Spread(ReadOnlySpan<byte> local, ReadOnlySpan<byte> map, Span<byte> byHuman)
    {
        if (local.Length != PadBindings.Pads) throw new ArgumentException("Four pad bytes are required.", nameof(local));
        if (map.Length != PadBindings.Pads) throw new ArgumentException("Four pad humans are required.", nameof(map));
        if (byHuman.Length != HumanControl.Humans) throw new ArgumentException("Twelve pad bytes are required.", nameof(byHuman));
        byHuman.Clear();
        for (int pad = 0; pad < local.Length; pad++)
            if (map[pad] != 0) byHuman[map[pad] - 1] = local[pad];
    }
}
