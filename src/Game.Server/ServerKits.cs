using System;
using System.Collections.Generic;
using Kunio.Game.Content.Kits;
using Kunio.Game.Content.Packs;
using Kunio.Game.Net.Lobbies;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Game.Server;

/// <summary>
/// E20.f: the lobby's kit clash rule from the server's packs (<see cref="KitRules.Classic"/>): the ROM image, the system palette and
/// the kits each team offers (the default first, E20.b). The same lists as the client's <c>MatchKitChoice.TeamKits</c> (that one lives
/// in the Godot project), so a server and a client with the same packs resolve a clash alike; the server's result is what is sent.
/// </summary>
public static class ServerKits
{
    /// <summary>Null when the packs have no system palette (the rule needs RGB): the captains' kits go out as chosen.</summary>
    public static Func<MatchKits, int, int, MatchKits>? Rule(ResolvedContent content)
    {
        if (content is null) throw new ArgumentNullException(nameof(content));
        if (content.SystemPalette is not { } palette) return null;
        return KitRules.Classic(content.Rom, palette, team => TeamKits(content, team));
    }

    public static IReadOnlyList<(string Name, Kit Field, Kit Keeper)> TeamKits(ResolvedContent content, int team)
    {
        var list = new List<(string, Kit, Kit)>();
        foreach (string name in content.KitNames(team)) list.Add((name, KitOf(content, team, false, name), KitOf(content, team, true, name)));
        return list;
    }

    private static Kit KitOf(ResolvedContent content, int team, bool keeper, string name)
    {
        Kit kit = Kit.Original;
        foreach (KeyValuePair<string, KitValue> c in content.KitOf(team, keeper, name))
        {
            int role = IndexOf(KitFile.Roles, c.Key);
            if (role >= 0) kit = kit.With((KitRole)role, c.Value.IsNes ? KitColour.Nes(c.Value.NesIndex) : KitColour.Rgb(c.Value.R, c.Value.G, c.Value.B));
        }
        return kit;
    }

    private static int IndexOf(IReadOnlyList<string> list, string value)
    {
        for (int i = 0; i < list.Count; i++) if (list[i] == value) return i;
        return -1;
    }
}
