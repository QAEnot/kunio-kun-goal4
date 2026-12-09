using System;
using System.Collections.Generic;
using Kunio.Game.Core;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Game.Net.Lobbies
{
    /// <summary>E20.e: the lobby's kit clash rule (design E20.a §3) for a server with the classic data.</summary>
    public static class KitRules
    {
        /// <summary>
        /// <see cref="KitClash.Resolve"/> with the server's ROM, system palette (192 bytes) and the kits a team offers
        /// (<paramref name="teamKits"/>: team 0-13 → (name, field kit, keeper kit), the default first, as the server's packs list them).
        /// The result is what the server sends; every peer would compute the same.
        /// </summary>
        public static Func<MatchKits, int, int, MatchKits> Classic(ClassicPrgRom rom, byte[] systemPalette,
            Func<int, IReadOnlyList<(string Name, Kit Field, Kit Keeper)>> teamKits)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (systemPalette is null || systemPalette.Length != 192) throw new ArgumentException("The system palette is 192 bytes.", nameof(systemPalette));
            if (teamKits is null) throw new ArgumentNullException(nameof(teamKits));
            return (chosen, team0, team1) => KitClash.Resolve(chosen, team0, team1, teamKits(team1), rom, systemPalette);
        }
    }
}
