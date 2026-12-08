using System;
using System.Collections.Generic;
using Kunio.Game.Content.Kits;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Boot;

/// <summary>
/// E20.d (design E20.a §4): the kits of an offline match. Each human captain chooses their team's kit in the locker room before the first
/// half (<see cref="Names"/>); a computer side wears its default kit. <see cref="Build"/> turns the choices into <see cref="MatchKits"/>
/// (side 0 is the left side, <see cref="MatchConfig.HostTeam"/>) and applies the clash rule (<see cref="KitClash.Resolve"/>: the guest side
/// changes). Presentation only: nothing here reaches the gameplay or <see cref="MatchConfig"/>.
/// </summary>
public static class MatchKitChoice
{
    /// <summary>The kit name chosen for config team 0 and 1 ("" = the default kit). One for the match: set before the first half.</summary>
    public static readonly string[] Names = { "", "" };

    /// <summary>A new match: both teams in their default kits until a captain chooses.</summary>
    public static void Reset() => Names[0] = Names[1] = "";

    /// <summary>The kits team <paramref name="team"/> (0-13) offers: "" (the default) first (E20.b); just the default without a pack.</summary>
    public static IReadOnlyList<string> KitNames(ResolvedContent? content, int team) => content?.KitNames(team) ?? new[] { "" };

    /// <summary>A kit of the packs as the presentation's <see cref="Kit"/> (a role no entry sets stays the original's).</summary>
    public static Kit KitOf(ResolvedContent? content, int team, bool keeper, string name)
    {
        Kit kit = Kit.Original;
        if (content == null) return kit;
        foreach (KeyValuePair<string, KitValue> c in content.KitOf(team, keeper, name))
        {
            int role = IndexOf(KitFile.Roles, c.Key);
            if (role >= 0) kit = kit.With((KitRole)role, c.Value.IsNes ? KitColour.Nes(c.Value.NesIndex) : KitColour.Rgb(c.Value.R, c.Value.G, c.Value.B));
        }
        return kit;
    }

    /// <summary>The match's kits: side 0 (the left, host team) and side 1, each the captain's choice when the team has humans, else the
    /// default; then the clash rule over the guest's kits.</summary>
    public static MatchKits Build(MatchConfig config, ResolvedContent? content, ClassicPrgRom rom, byte[] systemPalette)
    {
        if (config is null) throw new ArgumentNullException(nameof(config));
        var teams = new int[2];
        var names = new string[2];
        var kits = new Kit[4];
        for (int side = 0; side < 2; side++)
        {
            int configTeam = side == 0 ? config.HostTeam : config.HostTeam ^ 1;
            teams[side] = config.Team(configTeam);
            string name = config.Humans(configTeam) > 0 ? Names[configTeam] : "";
            if (!MatchKits.IsName(name) || !Contains(KitNames(content, teams[side]), name)) name = "";
            names[side] = name;
            kits[side * 2] = KitOf(content, teams[side], false, name);
            kits[side * 2 + 1] = KitOf(content, teams[side], true, name);
        }
        var chosen = new MatchKits(kits[0], kits[1], kits[2], kits[3], names[0], names[1]);
        var guest = new List<(string, Kit, Kit)>();
        foreach (string name in KitNames(content, teams[1]))
            guest.Add((name, KitOf(content, teams[1], false, name), KitOf(content, teams[1], true, name)));
        return KitClash.Resolve(chosen, teams[0], teams[1], guest, rom, systemPalette);
    }

    /// <summary>The RGB a kit role shows: its own colour, or for a default role the team's original sprite colour 2 (the original draws
    /// shirt and shorts in it, E16.a; 05:BDD6, 07:D1B7).</summary>
    public static (byte R, byte G, byte B) Rgb(Kit kit, KitRole role, int team, ClassicPrgRom rom, byte[] systemPalette)
    {
        KitColour c = kit[role];
        if (c.IsRgb) return (c.R, c.G, c.B);
        int nes = (c.IsNes ? c.NesIndex : KitClash.PaletteColour(rom, team, 2)) * 3;
        return (systemPalette[nes], systemPalette[nes + 1], systemPalette[nes + 2]);
    }

    /// <summary>One line for logs: "side 0 'name' shirt #RRGGBB, side 1 …".</summary>
    public static string Describe(MatchKits kits, MatchConfig config, ClassicPrgRom rom, byte[] systemPalette)
    {
        var parts = new string[2];
        for (int side = 0; side < 2; side++)
        {
            int team = config.Team(side == 0 ? config.HostTeam : config.HostTeam ^ 1);
            (byte r, byte g, byte b) = Rgb(kits.For(side, false), KitRole.Shirt, team, rom, systemPalette);
            string name = kits.Name(side).Length == 0 ? "default" : kits.Name(side);
            parts[side] = $"side {side} team {team} '{name}' shirt #{r:X2}{g:X2}{b:X2}{(kits.For(side, false).IsOriginal ? " (original)" : "")}";
        }
        return string.Join(", ", parts);
    }

    private static bool Contains(IReadOnlyList<string> list, string value)
    {
        foreach (string s in list) if (s == value) return true;
        return false;
    }

    private static int IndexOf(IReadOnlyList<string> list, string value)
    {
        for (int i = 0; i < list.Count; i++) if (list[i] == value) return i;
        return -1;
    }
}
