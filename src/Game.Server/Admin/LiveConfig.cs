using System.Net;
using System.Text.Json;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Server.Admin;

namespace Kunio.Game.Server.Admin;

/// <summary>
/// E29.f (docs/ADMIN.md §1, §5-6): what the operator changes while the server runs: the room key, the allowlist, the bans of
/// <c>deny.txt</c>, and the room name, max players, lock and shot rule kept in <c>admin-state.json</c> (only the fields changed
/// through the API; precedence at start: command line &gt; admin-state.json &gt; server.conf, which is never rewritten).
/// The actions run on the loop thread; <see cref="Allow"/> and <see cref="Bans"/> are swapped atomically for the transport's accept
/// callback and the HTTP threads.
/// </summary>
public sealed class LiveConfig
{
    public const string DenyFile = "deny.txt", StateFile = "admin-state.json";
    public const int MaxKeyChars = 64;

    private readonly Action<string> _log;
    private readonly Dictionary<string, JsonElement> _state = new();
    private Allowlist? _allow;
    private Banlist _bans;
    private DateTime _swept;

    public LiveConfig(HostOptions options, RoomKey key, Allowlist? allow, Banlist bans, Action<string> log)
    {
        _log = log;
        Key = key;
        _allow = allow;
        _bans = bans;
        KeyFile = options.KeyFile;
        AllowFile = options.AllowFile;
        DenyPath = options.AdminFile(DenyFile);
        StatePath = options.AdminFile(StateFile);
        RoomName = options.RoomName;
        MaxPlayers = options.MaxPlayers;
        Shots = options.Shots;
        Skills = options.Skills;
        SimulationFps = options.SimulationFps;
        LoadState(options);
    }

    public RoomKey Key { get; private set; }
    public string KeyFile { get; }
    public string? AllowFile { get; }
    public string DenyPath { get; }
    public string StatePath { get; }

    public string RoomName { get; private set; }
    public int MaxPlayers { get; private set; }
    public bool Locked { get; private set; }
    public ShotRule Shots { get; private set; }
    public SkillRule Skills { get; private set; }
    public int SimulationFps { get; private set; }

    public Allowlist? Allow
    {
        get => Volatile.Read(ref _allow);
        set => Volatile.Write(ref _allow, value);
    }

    public Banlist Bans => Volatile.Read(ref _bans);

    /// <summary>The transport's accept test (before any handshake): the allowlist, then the IP bans; why not, or null.</summary>
    public string? Refuses(IPAddress address)
    {
        if (Allow is Allowlist a && !a.Allows(address)) return "not in the allowlist";
        return Bans.Blocks(address, DateTime.UtcNow) ? "banned" : null;
    }

    /// <summary>The admission hook (docs/ADMIN.md §6): name and IP bans refuse with Banned (E29.i).</summary>
    public CloseReason? Admit(string name, string address)
    {
        DateTime now = DateTime.UtcNow;
        Banlist bans = Bans;
        if (bans.Blocks(name, now)) return CloseReason.Banned;
        return IPAddress.TryParse(address, out IPAddress? ip) && bans.Blocks(ip, now) ? CloseReason.Banned : null;
    }

    /// <summary>A fresh room takes the live values.</summary>
    public void Prepare(ServerCore core)
    {
        core.Admission = Admit;
        if (Locked) core.Admin(AdminAction.Lock(true));
    }

    // ---- actions (loop thread) ----

    /// <summary>PUT /api/room: each given field through the room's action; the applied ones are kept in admin-state.json.</summary>
    public string SetRoom(ServerCore core, string? name, bool? locked, int? maxPlayers)
    {
        if (maxPlayers is int max && (max < 1 || max > Welcome.MaxPlayers)) return $"invalid: maxPlayers 1-{Welcome.MaxPlayers}";
        if (name != null)
        {
            string why = core.Admin(AdminAction.Rename(name));
            if (why.Length > 0) return "invalid: " + why;
            RoomName = name;
            Keep("name", name);
        }

        if (maxPlayers is int m)
        {
            core.Admin(AdminAction.MaxPlayers(m));
            MaxPlayers = m;
            Keep("maxPlayers", m);
        }

        if (locked is bool l)
        {
            core.Admin(AdminAction.Lock(l));
            Locked = l;
            Keep("locked", l);
        }

        SaveState();
        return "";
    }

    /// <summary>PUT /api/room/settings keeps shot, skill and simulation rate changes in admin-state.json.</summary>
    public string ChangeSettings(ServerCore core, MatchConfig settings)
    {
        string why = core.Admin(AdminAction.ChangeSettings(settings));
        if (why.Length > 0 || settings.ShotRule == Shots && settings.SkillRule == Skills && settings.SimulationFps == SimulationFps) return why;
        if (settings.ShotRule != Shots)
        {
            Shots = settings.ShotRule;
            Keep("shots", AdminJson.Name(Shots));
        }

        if (settings.SimulationFps != SimulationFps)
        {
            SimulationFps = settings.SimulationFps;
            Keep("simulationFps", SimulationFps);
        }

        if (settings.SkillRule != Skills)
        {
            Skills = settings.SkillRule;
            Keep("skills", AdminJson.Name(Skills));
        }

        SaveState();
        return "";
    }

    /// <summary>POST /api/room/key: the key file is rewritten atomically; new handshakes need the new key.</summary>
    public string RotateKey(ServerCore core, string key)
    {
        key = (key ?? "").Trim();
        if (key.Length == 0 || key.Length > MaxKeyChars || key.Contains('\n') || key.Contains('\r'))
            return $"invalid: a key is one line of 1-{MaxKeyChars} characters";
        AtomicFile.Write(KeyFile, key + "\n");
        Key = RoomKey.FromText(key);
        core.ChangeKey(Key);
        _log("admin: room key changed (connected players stay; a player who drops needs the new key)");
        return "";
    }

    /// <summary>POST /api/bans: the ban is saved and every matching connected player is kicked; its id and the kicked ids.</summary>
    public string AddBan(ServerCore core, Ban ban, out int id, out List<int> kicked)
    {
        Volatile.Write(ref _bans, Bans.With(ban));
        id = Bans.Bans.Count;
        SaveBans();
        _log($"admin: ban {ban.Kind} {ban.Value}" + (ban.Expires is DateTime e ? $" until {e:yyyy-MM-dd HH:mm}Z" : "") +
             (ban.Reason.Length > 0 ? $" ({ban.Reason})" : ""));
        kicked = new List<int>();
        DateTime now = DateTime.UtcNow;
        Banlist one = Banlist.Empty.With(ban);
        foreach (PlayerSnapshot p in core.AdminSnapshot().Players)
        {
            bool hit = ban.Ip ? p.Address != null && IPAddress.TryParse(p.Address, out IPAddress? ip) && one.Blocks(ip, now)
                : string.Equals(p.Name.Trim(), ban.Value, StringComparison.OrdinalIgnoreCase);
            if (hit && p.KeptUntilMs < 0 && core.Admin(AdminAction.Kick(p.Id, "banned")).Length == 0) kicked.Add(p.Id);
        }

        return "";
    }

    public string RemoveBan(int id)
    {
        Ban? ban = Bans.Of(id);
        if (ban == null) return "no such ban";
        Volatile.Write(ref _bans, Bans.Without(id));
        SaveBans();
        _log($"admin: unban {ban.Kind} {ban.Value}");
        return "";
    }

    /// <summary>PUT /api/allowlist: validated before it is saved; the connected players it does not cover (they stay).</summary>
    public string SetAllowlist(ServerCore core, IReadOnlyList<string> lines, out List<int> notCovered)
    {
        notCovered = new List<int>();
        if (AllowFile == null) return "no allowlist: start the server with --allow <file>";
        string text = string.Concat(lines.Select(l => l.Replace('\r', ' ').Replace('\n', ' ') + "\n"));
        if (!Allowlist.TryParse(text, out Allowlist? fresh, out string error)) return "invalid: " + error;
        AtomicFile.Write(AllowFile, text);
        Allow = fresh;
        _log($"admin: allowlist saved: {fresh!.Count} entries");
        foreach (PlayerSnapshot p in core.AdminSnapshot().Players)
            if (p.Address != null && IPAddress.TryParse(p.Address, out IPAddress? ip) && !fresh.Allows(ip)) notCovered.Add(p.Id);
        return "";
    }

    public IReadOnlyList<string> AllowlistLines()
    {
        if (AllowFile == null || !File.Exists(AllowFile)) return Array.Empty<string>();
        try { return File.ReadAllText(AllowFile).Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Array.Empty<string>(); }
    }

    /// <summary>DELETE /api/state: the file goes; the command line and server.conf apply from the next start.</summary>
    public string ResetState()
    {
        _state.Clear();
        if (File.Exists(StatePath)) File.Delete(StatePath);
        _log("admin: admin-state.json removed (the command line and server.conf apply from the next start)");
        return "";
    }

    /// <summary>Once a minute: expired bans are dropped from deny.txt.</summary>
    public void Sweep(DateTime now)
    {
        if (now - _swept < TimeSpan.FromMinutes(1)) return;
        _swept = now;
        Banlist active = Bans.Active(now);
        if (ReferenceEquals(active, Bans)) return;
        Volatile.Write(ref _bans, active);
        SaveBans();
        _log("bans: expired entries removed");
    }

    /// <summary>deny.txt changed on disk (an operator's edit): a list that does not parse keeps the previous one.</summary>
    public void ReloadBans()
    {
        if (Banlist.TryLoad(DenyPath, out Banlist? fresh, out string error))
        {
            fresh = fresh!.Active(DateTime.UtcNow);
            if (fresh.Text() == Bans.Text()) return;                                    // our own save
            Volatile.Write(ref _bans, fresh);
            _log($"bans reloaded: {fresh.Bans.Count} entries");
        }
        else _log($"bans not reloaded, the previous ones stay: {error}");
    }

    private void SaveBans()
    {
        try { Bans.Save(DenyPath); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _log($"bans not saved: {e.Message}"); }
    }

    // ---- admin-state.json ----

    private void Keep(string name, object value) => _state[name] = JsonSerializer.SerializeToElement(value);

    private void SaveState()
    {
        try
        {
            using var stream = new MemoryStream();
            using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
            {
                w.WriteStartObject();
                foreach (var (name, value) in _state.OrderBy(e => e.Key, StringComparer.Ordinal))
                {
                    w.WritePropertyName(name);
                    value.WriteTo(w);
                }

                w.WriteEndObject();
            }

            AtomicFile.Write(StatePath, System.Text.Encoding.UTF8.GetString(stream.ToArray()) + "\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _log($"admin-state.json not saved: {e.Message}"); }
    }

    private void LoadState(HostOptions options)
    {
        if (!File.Exists(StatePath)) return;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(StatePath));
            foreach (JsonProperty p in doc.RootElement.EnumerateObject())
            {
                bool cli = options.CommandLine.Contains(p.Name switch { "maxPlayers" => "max-players", "simulationFps" => "simulation-fps", _ => p.Name });
                JsonElement v = p.Value.Clone();
                switch (p.Name)
                {
                    case "name" when v.ValueKind == JsonValueKind.String && v.GetString()!.Length > 0:
                        _state[p.Name] = v;
                        if (!cli) RoomName = v.GetString()!;
                        break;
                    case "maxPlayers" when v.TryGetInt32(out int max) && max >= 1 && max <= Welcome.MaxPlayers:
                        _state[p.Name] = v;
                        if (!cli) MaxPlayers = max;
                        break;
                    case "locked" when v.ValueKind is JsonValueKind.True or JsonValueKind.False:
                        _state[p.Name] = v;
                        Locked = v.GetBoolean();
                        break;
                    case "shots" when v.GetString() is "hack" or "original":
                        _state[p.Name] = v;
                        if (!cli) Shots = v.GetString() == "hack" ? ShotRule.Hack : ShotRule.Original;
                        break;
                    case "simulationFps" when v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int fps) && MatchRate.IsValid(fps):
                        _state[p.Name] = v;
                        if (!cli) SimulationFps = fps;
                        break;
                    case "skills" when v.GetString() is "hack" or "original":
                        _state[p.Name] = v;
                        if (!cli) Skills = v.GetString() == "hack" ? SkillRule.Hack : SkillRule.Original;
                        break;
                    default:
                        _log($"admin-state.json: '{p.Name}' ignored");
                        break;
                }
            }

            _log($"admin-state.json: {string.Join(", ", _state.Keys.OrderBy(k => k, StringComparer.Ordinal))}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            _log($"admin-state.json not read: {e.Message}");
        }
    }
}
