using System;
using System.Collections.Generic;
using System.Globalization;

namespace Kunio.Game.Net.Client
{
    /// <summary>E31.e: one debug bot's link: ping (round trip, ms), jitter (± ms each way) and loss (%), as <see cref="Transport.LagTransport"/>
    /// takes them.</summary>
    public sealed class BotLag
    {
        public int Ping { get; set; } = DebugRoomSettings.DefaultPing;
        public int Jitter { get; set; } = DebugRoomSettings.DefaultJitter;
        public int Loss { get; set; }

        public BotLag Clone() => (BotLag)MemberwiseClone();
    }

    /// <summary>
    /// E31.e (developer 2026-12-17): the local netplay debug mode's settings: how many bots join the player's room (1-11) and each bot's
    /// ping, jitter and loss (column 0, 1, 2 of the debug screen; <see cref="Change"/> steps a value within its range). Stored as
    /// sections of strings like <see cref="NetConfigs"/> (<c>user://netdebug.cfg</c>: <c>debug</c> with count, <c>bot.0</c> .. <c>bot.10</c>
    /// with ping, jitter, loss). <see cref="Names"/> gives the bots' short random names ending in <c>_b</c>.
    /// </summary>
    public sealed class DebugRoomSettings
    {
        public const int MaxBots = 11, DefaultCount = 3, DefaultPing = 60, DefaultJitter = 10;
        public const int MaxPing = 1000, MaxJitter = 500, MaxLoss = 50;
        public const int PingStep = 10, JitterStep = 5, LossStep = 1;
        public const string Section = "debug", BotPrefix = "bot.", NameSuffix = "_b";

        private int _count = DefaultCount;

        public DebugRoomSettings()
        {
            for (int i = 0; i < MaxBots; i++) Bots[i] = new BotLag();
        }

        /// <summary>The bots that join (1 .. <see cref="MaxBots"/>).</summary>
        public int Count
        {
            get => _count;
            set => _count = Math.Max(1, Math.Min(MaxBots, value));
        }

        /// <summary>All <see cref="MaxBots"/> bots' values (those past <see cref="Count"/> are kept for later).</summary>
        public BotLag[] Bots { get; } = new BotLag[MaxBots];

        /// <summary>Steps <paramref name="column"/> (0 ping, 1 jitter, 2 loss) of <paramref name="bot"/> by <paramref name="direction"/>
        /// steps, clamped to its range.</summary>
        public void Change(int bot, int column, int direction)
        {
            BotLag b = Bots[bot];
            switch (column)
            {
                case 0: b.Ping = Clamp(b.Ping + direction * PingStep, MaxPing); break;
                case 1: b.Jitter = Clamp(b.Jitter + direction * JitterStep, MaxJitter); break;
                case 2: b.Loss = Clamp(b.Loss + direction * LossStep, MaxLoss); break;
                default: throw new ArgumentOutOfRangeException(nameof(column));
            }
        }

        /// <summary>«Применить ко всем»: every bot gets the first bot's values.</summary>
        public void ApplyToAll()
        {
            for (int i = 1; i < MaxBots; i++) Bots[i] = Bots[0].Clone();
        }

        public Dictionary<string, Dictionary<string, string>> ToSections()
        {
            var sections = new Dictionary<string, Dictionary<string, string>>
            {
                [Section] = new Dictionary<string, string> { ["count"] = Text(Count) },
            };
            for (int i = 0; i < MaxBots; i++)
                sections[BotPrefix + Text(i)] = new Dictionary<string, string>
                {
                    ["ping"] = Text(Bots[i].Ping), ["jitter"] = Text(Bots[i].Jitter), ["loss"] = Text(Bots[i].Loss),
                };
            return sections;
        }

        /// <summary>Reads stored sections; missing or bad values keep their defaults, values out of range are clamped.</summary>
        public static DebugRoomSettings FromSections(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> sections)
        {
            var s = new DebugRoomSettings();
            if (sections.TryGetValue(Section, out var debug) && Number(debug, "count") is int count) s.Count = count;
            for (int i = 0; i < MaxBots; i++)
            {
                if (!sections.TryGetValue(BotPrefix + Text(i), out var bot)) continue;
                if (Number(bot, "ping") is int ping) s.Bots[i].Ping = Clamp(ping, MaxPing);
                if (Number(bot, "jitter") is int jitter) s.Bots[i].Jitter = Clamp(jitter, MaxJitter);
                if (Number(bot, "loss") is int loss) s.Bots[i].Loss = Clamp(loss, MaxLoss);
            }
            return s;
        }

        private static readonly string[] Syllables =
            { "ka", "ki", "ko", "ku", "ta", "to", "ri", "ro", "mi", "mo", "na", "no", "sa", "su", "ha", "yu", "ga", "zo", "be", "da" };

        /// <summary>E31.e: <paramref name="count"/> different short names (4 or 5 letters: two syllables, sometimes an "n") with
        /// <see cref="NameSuffix"/>, e.g. <c>kato_b</c>, <c>yurin_b</c>; the same <paramref name="seed"/> gives the same names.</summary>
        public static string[] Names(int count, int seed)
        {
            var random = new Random(seed);
            var names = new List<string>();
            while (names.Count < count)
            {
                string name = Syllables[random.Next(Syllables.Length)] + Syllables[random.Next(Syllables.Length)]
                    + (random.Next(3) == 0 ? "n" : "") + NameSuffix;
                if (!names.Contains(name)) names.Add(name);
            }
            return names.ToArray();
        }

        private static int Clamp(int value, int max) => Math.Max(0, Math.Min(max, value));

        private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static int? Number(IReadOnlyDictionary<string, string> section, string key) =>
            section.TryGetValue(key, out string? v) && int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n)
                ? n : (int?)null;
    }
}
