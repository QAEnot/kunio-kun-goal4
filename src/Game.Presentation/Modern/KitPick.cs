using System;
using Kunio.Game.Core;
using Kunio.Game.Core.Sprites;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>
    /// E20.h (developer, 2026-12-09): a side's kit as picks from T358's kit table: a kit byte for the field players and one for the
    /// keeper, low nibble the shirt (16 colours), high nibble the shorts (16), as the hack's <c>$07AC-$07AF</c>
    /// (<see cref="T358SpriteImage.KitColours"/>). <see cref="ToKit"/> turns a byte into a <see cref="Kit"/> with RGB roles, so the match,
    /// the clash rule and the network (<see cref="MatchKits"/>) take it as any kit. Presentation only.
    /// </summary>
    public readonly struct KitPick : IEquatable<KitPick>
    {
        public KitPick(byte field, byte keeper)
        {
            Field = field;
            Keeper = keeper;
        }

        /// <summary>The field players' kit byte.</summary>
        public byte Field { get; }

        /// <summary>The keeper's kit byte.</summary>
        public byte Keeper { get; }

        public bool Equals(KitPick other) => Field == other.Field && Keeper == other.Keeper;
        public override bool Equals(object? obj) => obj is KitPick other && Equals(other);
        public override int GetHashCode() => Field | Keeper << 8;
        public static bool operator ==(KitPick a, KitPick b) => a.Equals(b);
        public static bool operator !=(KitPick a, KitPick b) => !a.Equals(b);

        /// <summary>Colours per part (shirt or shorts).</summary>
        public const int Colours = 16;

        /// <summary>The shirt (0-15) of kit byte <paramref name="kit"/>.</summary>
        public static int Shirt(byte kit) => kit & 0x0F;

        /// <summary>The shorts (0-15) of kit byte <paramref name="kit"/>.</summary>
        public static int Shorts(byte kit) => kit >> 4 & 0x0F;

        /// <summary>The kit byte of shirt <paramref name="shirt"/> and shorts <paramref name="shorts"/> (each wraps into 0-15).</summary>
        public static byte Of(int shirt, int shorts) => (byte)((shorts & 0x0F) << 4 | shirt & 0x0F);

        /// <summary>The kit byte of the field players (<paramref name="keeper"/> false) or the keeper.</summary>
        public byte For(bool keeper) => keeper ? Keeper : Field;

        /// <summary>This pick with the field or keeper byte replaced.</summary>
        public KitPick With(bool keeper, byte kit) => keeper ? new KitPick(Field, kit) : new KitPick(kit, Keeper);

        /// <summary>Kit byte <paramref name="kit"/> as a kit: shirt and shorts with their dark shades in RGB (slots 3-6 of the hack's
        /// loader 1A:$80BC), the other roles the original's.</summary>
        public static Kit ToKit(T358SpriteImage image, byte kit)
        {
            if (image is null) throw new ArgumentNullException(nameof(image));
            Span<byte> rgb = stackalloc byte[12];
            image.KitColours(kit, rgb);
            return Kit.Original
                .With(KitRole.Shirt, KitColour.Rgb(rgb[0], rgb[1], rgb[2])).With(KitRole.ShirtShade, KitColour.Rgb(rgb[3], rgb[4], rgb[5]))
                .With(KitRole.Shorts, KitColour.Rgb(rgb[6], rgb[7], rgb[8])).With(KitRole.ShortsShade, KitColour.Rgb(rgb[9], rgb[10], rgb[11]));
        }

        /// <summary>The light colour of a shirt (part 0) or shorts (part 1) of the table.</summary>
        public static (byte R, byte G, byte B) Colour(T358SpriteImage image, int part, int index)
        {
            if (image is null) throw new ArgumentNullException(nameof(image));
            Span<byte> rgb = stackalloc byte[12];
            image.KitColours(Of(index, index), rgb);
            int at = part == 0 ? 0 : 6;
            return (rgb[at], rgb[at + 1], rgb[at + 2]);
        }

        /// <summary>Whether two field kit bytes clash: the shirts by <see cref="KitClash"/>'s test (every RGB channel closer than
        /// <see cref="KitClash.Threshold"/>).</summary>
        public static bool Clashes(T358SpriteImage image, byte field0, byte field1)
        {
            (byte r0, byte g0, byte b0) = Colour(image, 0, Shirt(field0));
            (byte r1, byte g1, byte b1) = Colour(image, 0, Shirt(field1));
            return Near(r0, r1) && Near(g0, g1) && Near(b0, b1);
        }

        /// <summary>The pick of a team nobody has chosen for yet, by the side it plays on: the hack's boot kits (3F boot code, PRG
        /// $1FCF07-$1FCF42: <c>$07AC/$07AE</c> = $00, <c>$07AD/$07AF</c> = $3A; the keepers as the field players). The original gives
        /// no per-team colour to start from: 05:BDD6 points every team at a white shirt (the sides differ by palette), and T358's
        /// team colour blocks are the flags' and emblems'.</summary>
        public static KitPick Default(int side) => side == 0 ? new KitPick(0x00, 0x00) : new KitPick(0x3A, 0x3A);

        public static bool Clashes(T358SpriteImage image, byte kit, KitPick opponent) =>
            Clashes(image, kit, opponent.Field) || Clashes(image, kit, opponent.Keeper);

        /// <summary>Both roles must stand out from both opposing roles. Teammates may share a shirt.</summary>
        public static bool Clashes(T358SpriteImage image, KitPick a, KitPick b) =>
            Clashes(image, a.Field, b) || Clashes(image, a.Keeper, b);

        public static KitPick RandomAgainst(T358SpriteImage image, byte opponent, uint seed) =>
            RandomAgainst(image, new KitPick(opponent, opponent), seed);

        /// <summary>Choose both shirts from the colours distinct from both opposing shirts.</summary>
        public static KitPick RandomAgainst(T358SpriteImage image, KitPick opponent, uint seed)
        {
            if (image is null) throw new ArgumentNullException(nameof(image));
            uint s = seed | 1;
            uint Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s; }
            Span<int> free = stackalloc int[Colours];
            int count = 0;
            for (int shirt = 0; shirt < Colours; shirt++)
                if (!Clashes(image, Of(shirt, 0), opponent)) free[count++] = shirt;
            if (count == 0) return Default(0); // A degenerate table will still be held by the clash check.
            return new KitPick(Of(free[(int)(Next() % (uint)count)], (int)(Next() % Colours)),
                Of(free[(int)(Next() % (uint)count)], (int)(Next() % Colours)));
        }

        /// <summary>The match kits of two sides' picks (side 0 the left).</summary>
        public static MatchKits ToMatchKits(T358SpriteImage image, KitPick side0, KitPick side1) =>
            new MatchKits(ToKit(image, side0.Field), ToKit(image, side0.Keeper), ToKit(image, side1.Field), ToKit(image, side1.Keeper));

        /// <summary>The saved form: four hex digits, field then keeper ("0A3A").</summary>
        public override string ToString() => $"{Field:X2}{Keeper:X2}";

        /// <summary>Reads <see cref="ToString"/>'s form.</summary>
        public static bool TryParse(string? text, out KitPick pick)
        {
            pick = default;
            if (text is null || text.Length != 4) return false;
            if (!byte.TryParse(text.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out byte field)) return false;
            if (!byte.TryParse(text.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out byte keeper)) return false;
            pick = new KitPick(field, keeper);
            return true;
        }

        private static bool Near(int a, int b) => a - b < KitClash.Threshold && b - a < KitClash.Threshold;
    }
}
