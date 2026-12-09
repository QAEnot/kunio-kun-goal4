using System;
using System.Collections.Generic;
using Kunio.Game.Content.Kits;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;
using Kunio.Client.Settings;

namespace Kunio.Client.Boot;

/// <summary>
/// E20.d (design E20.a §4): the kits of an offline match. Each human captain chooses their team's kit in the locker room before the first
/// half (<see cref="Names"/>); a computer side wears its default kit. <see cref="Build"/> turns the choices into <see cref="MatchKits"/>
/// (side 0 is the left side, <see cref="MatchConfig.HostTeam"/>) and applies the clash rule (<see cref="KitClash.Resolve"/>: the guest side
/// changes; without T358's image only, E20.g). Presentation only: nothing here reaches the gameplay or <see cref="MatchConfig"/>.
/// <para>E20.h (developer, 2026-12-09): with T358's image the kits are picks from its kit table (<see cref="KitPick"/>): a human side
/// wears its team's saved pick (<see cref="Saved"/>, <see cref="Remember"/>; none yet: the side's default), a computer side a random
/// pick that does not clash; the picks of the match are kept in <see cref="Picks"/> (team select and the Kit menu set them).</para>
/// </summary>
public static class MatchKitChoice
{
    /// <summary>The kit name chosen for config team 0 and 1 ("" = the default kit). One for the match: set before the first half.</summary>
    public static readonly string[] Names = { "", "" };

    /// <summary>E20.h: the kit picks of the match by config team, each with the team id it was made for (a pick for another team is
    /// not used). Set by team select and the Kit menu; <see cref="Build"/> fills the missing ones.</summary>
    public static readonly (int Team, KitPick Pick)?[] Picks = new (int, KitPick)?[2];

    /// <summary>E20.h: forgets the match's picks (a new team select).</summary>
    public static void ClearPicks() => Picks[0] = Picks[1] = null;

    /// <summary>E20.h: the pick team <paramref name="team"/> (0-13) was last given by a human, or null.</summary>
    public static KitPick? Saved(int team)
    {
        string[] kits = new SettingsStore().Load().Kits;
        return (uint)team < (uint)kits.Length && KitPick.TryParse(kits[team], out KitPick pick) ? pick : null;
    }

    /// <summary>E20.h: saves <paramref name="pick"/> as team <paramref name="team"/>'s kit (the settings file).</summary>
    public static void Remember(int team, KitPick pick)
    {
        if ((uint)team >= ClientSettings.KitTeams) return;
        var store = new SettingsStore();
        ClientSettings settings = store.Load();
        settings.Kits[team] = pick.ToString();
        store.Save(settings);
    }

    /// <summary>E20.h: the match's picks by config team: a pick of <see cref="Picks"/> made for the team; else a human team's saved
    /// pick or its side's default (<see cref="KitPick.Default"/>); then a computer team a random pick that does not clash with the other
    /// side. The results are kept in <see cref="Picks"/> (the second half wears the same).</summary>
    public static KitPick[] PicksFor(MatchConfig config, T358SpriteImage image, uint seed)
    {
        if (config is null) throw new ArgumentNullException(nameof(config));
        var picks = new KitPick?[2];
        for (int ct = 0; ct < 2; ct++)
        {
            int team = config.Team(ct), side = ct == config.HostTeam ? 0 : 1;
            if (Picks[ct] is { } kept && kept.Team == team) picks[ct] = kept.Pick;
            else if (config.Humans(ct) > 0) picks[ct] = Saved(team) ?? KitPick.Default(side);
        }
        for (int ct = 0; ct < 2; ct++)
        {
            if (picks[ct] != null) continue;
            KitPick other = picks[ct ^ 1] ?? KitPick.Default(ct == config.HostTeam ? 1 : 0);
            picks[ct] = KitPick.RandomAgainst(image, other.Field, seed + (uint)ct * 0x9E3779B9u);
        }
        for (int ct = 0; ct < 2; ct++) Picks[ct] = (config.Team(ct), picks[ct]!.Value);
        return new[] { picks[0]!.Value, picks[1]!.Value };
    }

    /// <summary>E20.g: whether the match's picks (<see cref="Picks"/>, both made for <paramref name="config"/>'s teams) clash: the match
    /// must not start. False without T358's image or without both picks.</summary>
    public static bool Clash(MatchConfig config)
    {
        if (config is null) throw new ArgumentNullException(nameof(config));
        return KunioSession.SpriteImage is { } image && Picks[0] is { } a && Picks[1] is { } b && a.Team == config.Team(0) && b.Team == config.Team(1)
            && KitPick.Clashes(image, a.Pick.Field, b.Pick.Field);
    }

    /// <summary>E20.g: after config team <paramref name="changed"/>'s pick changed, a computer opponent whose pick now clashes takes a
    /// new random one; returns whether it did.</summary>
    public static bool Avoid(MatchConfig config, int changed, uint seed)
    {
        if (config is null) throw new ArgumentNullException(nameof(config));
        int other = changed ^ 1;
        if (config.Humans(other) > 0 || !Clash(config) || KunioSession.SpriteImage is not { } image) return false;
        Picks[other] = (config.Team(other), KitPick.RandomAgainst(image, Picks[changed]!.Value.Pick.Field, seed));
        return true;
    }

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
        if (KunioSession.SpriteImage is { } image)
        {
            // E20.h: picks from T358's kit table by side (side 0 the host team), worn as they are. E20.g (developer, 2026-12-09): no
            // automatic change: a computer side never clashes and two humans' clashing picks do not start (team select, locker room).
            KitPick[] picks = PicksFor(config, image, unchecked((uint)Environment.TickCount));
            return KitPick.ToMatchKits(image, picks[config.HostTeam], picks[config.HostTeam ^ 1]);
        }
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
        return KitClash.Resolve(chosen, teams[0], teams[1], TeamKits(content, teams[1]), rom, systemPalette);
    }

    /// <summary>The kits team <paramref name="team"/> offers as (name, field kit, keeper kit), the default first: the clash rule's guest list.</summary>
    public static IReadOnlyList<(string Name, Kit Field, Kit Keeper)> TeamKits(ResolvedContent? content, int team)
    {
        var list = new List<(string, Kit, Kit)>();
        foreach (string name in KitNames(content, team)) list.Add((name, KitOf(content, team, false, name), KitOf(content, team, true, name)));
        return list;
    }

    /// <summary>E20.f: the network lobby's clash rule from the loaded data (null without a system palette: kits go out as chosen).</summary>
    public static Func<MatchKits, int, int, MatchKits>? NetRule(ResolvedContent? content, ClassicPrgRom rom, byte[]? systemPalette) =>
        systemPalette == null ? null : Kunio.Game.Net.Lobbies.KitRules.Classic(rom, systemPalette, team => TeamKits(content, team));

    /// <summary>E20.f: MenuEdit 3's payload (NETPLAY.md §5): config team, name, the field kit and the keeper kit (32 bytes each).</summary>
    public static byte[] EditPayload(int configTeam, string name, Kit field, Kit keeper)
    {
        if (!MatchKits.IsName(name)) throw new ArgumentException("Not a kit name.", nameof(name));
        byte[] wire = new MatchKits(field, keeper, Kit.Original, Kit.Original).ToBytes();
        var payload = new byte[2 + name.Length + 2 * MatchKits.KitBytes];
        payload[0] = (byte)configTeam;
        payload[1] = (byte)name.Length;
        for (int i = 0; i < name.Length; i++) payload[2 + i] = (byte)name[i];
        Array.Copy(wire, 0, payload, 2 + name.Length, 2 * MatchKits.KitBytes);
        return payload;
    }

    /// <summary>E20.f: whether every kit is the original's (then the per-team kits of the packs stay, as offline).</summary>
    public static bool AllOriginal(MatchKits kits) =>
        kits.For(0, false).IsOriginal && kits.For(0, true).IsOriginal && kits.For(1, false).IsOriginal && kits.For(1, true).IsOriginal;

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
