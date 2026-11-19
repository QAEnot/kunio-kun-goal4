using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Validated Classic menu inputs. Packed mode preserves the original family
    /// and difficulty bits; family names remain untranslated. This is not RAM.
    /// </summary>
    public sealed class ClassicMatchOptions
    {
        public ClassicMatchOptions(int team0, int team1, byte mode, int humanCount,
            ushort seed, ClassicMatchEnvironment? environment = null)
        {
            if ((uint)team0 >= 16) throw new ArgumentOutOfRangeException(nameof(team0));
            if ((uint)team1 >= 16) throw new ArgumentOutOfRangeException(nameof(team1));
            int family = mode & 0xF0;
            if ((family != 0x80 && family != 0x40 && family != 0x20 && family != 0x10) || (mode & 8) != 0)
                throw new ArgumentOutOfRangeException(nameof(mode), "Use one menu family and three difficulty bits.");
            if (humanCount < 1 || humanCount > 4) throw new ArgumentOutOfRangeException(nameof(humanCount));
            Team0 = (byte)team0;
            Team1 = (byte)team1;
            Mode = mode;
            HumanCount = (byte)humanCount;
            Seed = seed;
            Environment = environment;
        }

        public byte Team0 { get; }
        public byte Team1 { get; }
        public byte Mode { get; }
        public byte HumanCount { get; }
        /// <summary>
        /// Requested raw RNG state ($45 low, $46 high), not a System.Random seed.
        /// No seed repair. Correspondence to menu/reset timing requires a verified profile.
        /// </summary>
        public ushort Seed { get; }
        /// <summary>Null requests ROM-selected environment; overrides are menu inputs.</summary>
        public ClassicMatchEnvironment? Environment { get; }
    }

    /// <summary>Menu-domain field and weather inputs (05:94C5..951C, 9603..96A7).</summary>
    public sealed class ClassicMatchEnvironment
    {
        public ClassicMatchEnvironment(int field, int ground, int wetness, int rain,
            int wind, int direction, int lightning, int tornado)
        {
            Check(field, 3, nameof(field));
            Check(ground, 2, nameof(ground));
            if (wetness != 0 && wetness != 0x10 && wetness != 0x40 && wetness != 0x50)
                throw new ArgumentOutOfRangeException(nameof(wetness));
            Check(rain, 4, nameof(rain));
            Check(wind, 4, nameof(wind));
            Check(direction, 2, nameof(direction));
            Check(lightning, 3, nameof(lightning));
            Check(tornado, 3, nameof(tornado));
            Field = (byte)field;
            Ground = (byte)ground;
            Wetness = (byte)wetness;
            Rain = (byte)rain;
            Wind = (byte)wind;
            Direction = (byte)direction;
            Lightning = (byte)lightning;
            Tornado = (byte)tornado;
        }

        public byte Field { get; }
        public byte Ground { get; }
        public byte Wetness { get; }
        public byte Rain { get; }
        public byte Wind { get; }
        public byte Direction { get; }
        public byte Lightning { get; }
        public byte Tornado { get; }

        private static void Check(int value, uint maximum, string name)
        {
            if ((uint)value > maximum) throw new ArgumentOutOfRangeException(name);
        }
    }
}
