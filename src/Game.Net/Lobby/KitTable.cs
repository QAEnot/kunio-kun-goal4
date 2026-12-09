using System;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Game.Net.Lobbies
{
    /// <summary>
    /// E20.k: the lobby's kit rules from T358's kit table (developer 2026-12-09: netplay follows the local kit flow): whether two
    /// field kit bytes clash, a random pick that does not clash (a side without humans), and the match's kits from the picks.
    /// <see cref="From"/> builds them from the server's T358 image; tests give their own.
    /// </summary>
    public sealed class KitTable
    {
        private readonly Func<byte, byte, bool> _clashes;
        private readonly Func<byte, uint, KitPick> _randomAgainst;
        private readonly Func<KitPick, KitPick, MatchKits> _toMatchKits;

        public KitTable(Func<byte, byte, bool> clashes, Func<byte, uint, KitPick> randomAgainst, Func<KitPick, KitPick, MatchKits> toMatchKits)
        {
            _clashes = clashes ?? throw new ArgumentNullException(nameof(clashes));
            _randomAgainst = randomAgainst ?? throw new ArgumentNullException(nameof(randomAgainst));
            _toMatchKits = toMatchKits ?? throw new ArgumentNullException(nameof(toMatchKits));
        }

        /// <summary>The rules of T358's table (<see cref="KitPick"/>).</summary>
        public static KitTable From(T358SpriteImage image)
        {
            if (image is null) throw new ArgumentNullException(nameof(image));
            return new KitTable((a, b) => KitPick.Clashes(image, a, b), (opponent, seed) => KitPick.RandomAgainst(image, opponent, seed),
                (side0, side1) => KitPick.ToMatchKits(image, side0, side1));
        }

        /// <summary>Whether two field kit bytes clash.</summary>
        public bool Clashes(byte field0, byte field1) => _clashes(field0, field1);

        /// <summary>A pick whose field kit does not clash with <paramref name="opponent"/>.</summary>
        public KitPick RandomAgainst(byte opponent, uint seed) => _randomAgainst(opponent, seed);

        /// <summary>The match's kits by screen side (side 0 the left, the host team).</summary>
        public MatchKits ToMatchKits(KitPick side0, KitPick side1) => _toMatchKits(side0, side1);
    }
}
