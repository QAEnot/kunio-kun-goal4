using System;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Net.Lobbies;

namespace Kunio.Game.Server;

/// <summary>
/// E20.k: the lobby's kit rules from the server's packs: T358's kit table from the sprite image (the T358 pack, built from the
/// developer's ROM and given to the server like to a client). Without it the captains' picks go out as chosen.
/// </summary>
public static class ServerKits
{
    /// <summary>Null when the packs have no sprite image.</summary>
    public static KitTable? Table(ResolvedContent content)
    {
        if (content is null) throw new ArgumentNullException(nameof(content));
        return content.SpriteImage is { } file ? KitTable.From(T358SpriteImage.Parse(file)) : null;
    }
}
