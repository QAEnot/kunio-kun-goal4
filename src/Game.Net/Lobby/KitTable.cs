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
        private readonly Func<KitPick, uint, KitPick> _randomAgainst;
        private readonly Func<KitPick, KitPick, MatchKits> _toMatchKits;

        public KitTable(Func<byte, byte, bool> clashes, Func<KitPick, uint, KitPick> randomAgainst, Func<KitPick, KitPick, MatchKits> toMatchKits)
        {
            _clashes = clashes ?? throw new ArgumentNullException(nameof(clashes));
            _randomAgainst = randomAgainst ?? throw new ArgumentNullException(nameof(randomAgainst));
            _toMatchKits = toMatchKits ?? throw new ArgumentNullException(nameof(toMatchKits));
        }

        // A server without the palette can still reject identical shirt indices.
        public static KitTable ByIndex { get; } = new KitTable(
            (a, b) => KitPick.Shirt(a) == KitPick.Shirt(b),
            (other, seed) =>
            {
                byte Next(uint value)
                {
                    int shirt = KitPick.Shirt((byte)value);
                    while (shirt == KitPick.Shirt(other.Field) || shirt == KitPick.Shirt(other.Keeper))
                        shirt = (shirt + 1) % KitPick.Colours;
                    return KitPick.Of(shirt, KitPick.Shorts((byte)value));
                }
                return new KitPick(Next(seed), Next(seed >> 8));
            },
            (home, away) => MatchKits.Original);

        /// <summary>The rules of T358's table (<see cref="KitPick"/>).</summary>
        public static KitTable From(T358SpriteImage image)
        {
            if (image is null) throw new ArgumentNullException(nameof(image));
            return new KitTable((a, b) => KitPick.Clashes(image, a, b), (opponent, seed) => KitPick.RandomAgainst(image, opponent, seed),
                (side0, side1) => KitPick.ToMatchKits(image, side0, side1));
        }

        /// <summary>Check every opposing pair, including both keepers.</summary>
        public bool Clashes(KitPick a, KitPick b) =>
            _clashes(a.Field, b.Field) || _clashes(a.Field, b.Keeper) ||
            _clashes(a.Keeper, b.Field) || _clashes(a.Keeper, b.Keeper);

        /// <summary>A pick in which both shirts stand out from <paramref name="opponent"/>.</summary>
        public KitPick RandomAgainst(KitPick opponent, uint seed) => _randomAgainst(opponent, seed);

        /// <summary>The match's kits by screen side (side 0 the left, the host team).</summary>
        public MatchKits ToMatchKits(KitPick side0, KitPick side1) => _toMatchKits(side0, side1);
    }
}
