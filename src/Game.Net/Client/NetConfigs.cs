using System;
using System.Collections.Generic;
using System.Globalization;

namespace Kunio.Game.Net.Client
{
    /// <summary>E31.a: one saved connection config of the network screen (all values as typed; the port is checked when used).</summary>
    public sealed class NetConfig
    {
        public string Name { get; set; } = "";
        public string Address { get; set; } = "";
        public string Port { get; set; } = "";
        public string Key { get; set; } = "";
        internal string LockedKey { get; set; } = "";
        public string PlayerName { get; set; } = "";
        public bool Mednafen { get; set; }

        /// <summary>E30.d: the role wish Смотреть (else Играть).</summary>
        public bool Watch { get; set; }

        public NetConfig Clone() => (NetConfig)MemberwiseClone();

        public bool SameAs(NetConfig other) =>
            Name == other.Name && Address == other.Address && Port == other.Port && Key == other.Key && PlayerName == other.PlayerName
            && Watch == other.Watch && Mednafen == other.Mednafen;
    }

    /// <summary>
    /// E31.a (developer 2026-12-17): the network screen's list of saved connection configs. <see cref="Current"/> runs over
    /// 0 .. <see cref="Count"/>: the position <see cref="Count"/> is «Новая конфигурация» (empty fields, not stored).
    /// <see cref="Next"/> and <see cref="Previous"/> cycle over all <see cref="Count"/> + 1 positions (after the last config the new one,
    /// then the first again). <see cref="Save"/> replaces the current config or appends the new one; <see cref="Delete"/> removes the
    /// current one.
    /// <para>Stored as sections of string values (the client writes them with Godot's ConfigFile into <c>user://netplay.cfg</c>):
    /// <c>config.0</c>, <c>config.1</c>, … with keys name, address, port, protectedKey, player, watch, and <c>state</c> with current. The single
    /// config of E5.m / E30.d (section <c>net</c>: address, port, key, name, watch) becomes config 1 when no <c>config.N</c> exists.</para>
    /// </summary>
    public sealed class NetConfigs
    {
        public const string StateSection = "state", OldSection = "net", SectionPrefix = "config.";
        private readonly List<NetConfig> _configs = new List<NetConfig>();

        public int Count => _configs.Count;

        /// <summary>0 .. <see cref="Count"/>; <see cref="Count"/> is the new config.</summary>
        public int Current { get; private set; }

        public bool IsNew => Current == Count;

        /// <summary>A copy of the current config's stored values (empty for the new one).</summary>
        public NetConfig Values => IsNew ? new NetConfig() : _configs[Current].Clone();

        public NetConfig this[int index] => _configs[index].Clone();

        public void Next() => Current = (Current + 1) % (Count + 1);

        public void Previous() => Current = (Current + Count) % (Count + 1);

        /// <summary>Stores <paramref name="values"/> into the current config (the new one is appended and becomes current); returns its
        /// index.</summary>
        public int Save(NetConfig values)
        {
            if (values == null) throw new ArgumentNullException(nameof(values));
            if (IsNew) _configs.Add(values.Clone());
            else _configs[Current] = values.Clone();
            return Current;
        }

        /// <summary>Removes the current config (false for the new one); the cursor stays at the same position (the next config, or the
        /// new one after the last).</summary>
        public bool Delete()
        {
            if (IsNew) return false;
            _configs.RemoveAt(Current);
            return true;
        }

        public bool NeedsMigration { get; private set; }
        public bool HasLockedKey => _configs.Exists(c => c.LockedKey.Length != 0);

        /// <summary>Without a platform protector, reusable keys stay in memory only.</summary>
        public Dictionary<string, Dictionary<string, string>> ToSections(Func<string, string?>? protect = null)
        {
            var sections = new Dictionary<string, Dictionary<string, string>>();
            for (int i = 0; i < _configs.Count; i++)
            {
                NetConfig c = _configs[i];
                var section = sections[SectionPrefix + i.ToString(CultureInfo.InvariantCulture)] = new Dictionary<string, string>
                {
                    ["name"] = c.Name, ["address"] = c.Address, ["port"] = c.Port, ["player"] = c.PlayerName,
                    ["watch"] = c.Watch ? "true" : "false",
                    ["mednafen"] = c.Mednafen ? "true" : "false",
                };
                string? encoded = c.Key.Length == 0 ? c.LockedKey : protect?.Invoke(c.Key);
                if (!string.IsNullOrEmpty(encoded)) section["protectedKey"] = encoded!;
            }
            sections[StateSection] = new Dictionary<string, string> { ["current"] = Current.ToString(CultureInfo.InvariantCulture) };
            return sections;
        }

        /// <summary>Reads stored sections (missing keys are empty; unknown sections ignored); the old <c>net</c> section is migrated
        /// when no config is stored.</summary>
        public static NetConfigs FromSections(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> sections,
            Func<string, string?>? unprotect = null)
        {
            var configs = new NetConfigs();
            for (int i = 0; sections.TryGetValue(SectionPrefix + i.ToString(CultureInfo.InvariantCulture), out var s); i++)
            {
                string encoded = Get(s, "protectedKey");
                string? key = encoded.Length == 0 ? Get(s, "key") : unprotect?.Invoke(encoded);
                configs.NeedsMigration |= s.ContainsKey("key");
                configs._configs.Add(new NetConfig
                {
                    Name = Get(s, "name"), Address = Get(s, "address"), Port = Get(s, "port"),
                    Key = key ?? "", LockedKey = key == null ? encoded : "",
                    PlayerName = Get(s, "player"), Watch = Flag(Get(s, "watch")),
                    Mednafen = Flag(Get(s, "mednafen")),
                });
            }
            if (configs.Count == 0 && sections.TryGetValue(OldSection, out var old))
            {
                configs.NeedsMigration = true;
                string address = Get(old, "address");
                configs._configs.Add(new NetConfig
                {
                    Name = address, Address = address, Port = Get(old, "port"), Key = Get(old, "key"), PlayerName = Get(old, "name"),
                    Watch = Flag(Get(old, "watch")),
                });
                configs.Current = 0;
                return configs;
            }
            if (sections.TryGetValue(StateSection, out var state)
                && int.TryParse(Get(state, "current"), NumberStyles.None, CultureInfo.InvariantCulture, out int current))
                configs.Current = Math.Min(current, configs.Count);
            return configs;
        }

        private static string Get(IReadOnlyDictionary<string, string> section, string key) =>
            section.TryGetValue(key, out string? v) && v != null ? v : "";

        private static bool Flag(string v) => v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase);
    }
}
