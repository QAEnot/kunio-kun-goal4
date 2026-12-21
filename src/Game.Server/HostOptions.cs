using System.Globalization;

namespace Kunio.Game.Server;

/// <summary>
/// E5.l: the options of <c>host</c> (NETPLAY.md §11). They come from the command line and, with <c>--config &lt;file&gt;</c>, from a
/// config file of <c>name value</c> lines (the option names without the dashes, <c>#</c> comments); the command line wins. Relative
/// paths of a config file are taken from the file's folder, those of the command line from the current folder.
/// </summary>
public sealed class HostOptions
{
    public const int DefaultPort = 7777;
    public const string DefaultKeyFile = "key.txt", DefaultPack = "packs/classic";

    public int Port { get; private set; } = DefaultPort;
    public string? Mednafen { get; private set; }
    public string? MednafenPasswordFile { get; private set; }
    private bool _explicitPort;
    public string KeyFile { get; private set; } = DefaultKeyFile;
    public string? AllowFile { get; private set; }
    public int MaxPlayers { get; private set; } = Kunio.Game.Net.Messages.Welcome.MaxPlayers;
    public int MaxSpectators { get; private set; } = Kunio.Game.Net.Lobbies.Lobby.DefaultMaxSpectators;
    public string Pack { get; private set; } = DefaultPack;
    public IReadOnlyList<string> Mods { get; private set; } = Array.Empty<string>();
    public string? LogFile { get; private set; }
    public string? RefereeDir { get; private set; }
    public string RoomName { get; private set; } = "Kunio";

    /// <summary>E30.g (docs/UPDATES.md §4): an unpacked release whose packages are offered to clients of another version; null: none.</summary>
    public string? UpdateDir { get; private set; }

    /// <summary>E30.g: bytes a second for all package transfers (a quarter while a match is played).</summary>
    public int UpdateRate { get; private set; } = Kunio.Game.Net.Server.ServerOptions.DefaultUpdateRate;

    /// <summary>E23: the super shots of the room's matches (default Hack).</summary>
    public Kunio.Game.Core.Flow.ShotRule Shots { get; private set; } = Kunio.Game.Core.Flow.ShotRule.Hack;

    public int SimulationFps { get; private set; } = 20;

    /// <summary>E32.f: the character skills of the room's matches (default Hack).</summary>
    public Kunio.Game.Core.Flow.SkillRule Skills { get; private set; } = Kunio.Game.Core.Flow.SkillRule.Hack;
    public bool Help { get; private set; }

    /// <summary>E29.e (docs/ADMIN.md §1): the admin API's TCP port; null: no admin API.</summary>
    public int? AdminPort { get; private set; }

    /// <summary>The admin bearer token's file (created when missing); by default next to the config file (or in the current folder).</summary>
    public string AdminTokenFile => _adminTokenFile ?? PathFrom(ConfigFolder, DefaultAdminTokenFile);

    private string? _adminTokenFile;

    /// <summary>E29.f: the option names given on the command line (they win over admin-state.json, which wins over the config file).</summary>
    public IReadOnlySet<string> CommandLine => _commandLine;

    private readonly HashSet<string> _commandLine = new();

    /// <summary>The folder of the <c>--config</c> file; null without one (the admin files then live in the current folder).</summary>
    public string? ConfigFolder { get; private set; }

    /// <summary>The admin API's listening address; 127.0.0.1 also listens on ::1.</summary>
    public string AdminBind { get; private set; } = DefaultAdminBind;

    public const string DefaultAdminTokenFile = "admin-token.txt", DefaultAdminBind = "127.0.0.1";

    /// <summary>A protocol string (a player or room name) is at most 32 UTF-8 bytes (NETPLAY.md §3).</summary>
    public const int MaxNameBytes = 32;

    public const string Usage =
@"Usage: Kunio.Game.Server host [options]

Runs a dedicated netplay server. Clients need the server's address, port and room key.

  --port <n>          UDP port (default 7777) or remote Mednafen TCP port (default 4046)
  --mednafen <host>   host the room through Mednafen-Server without a UDP listener
                      IP filters, admin API, mod downloads and updates are unavailable in this mode
  --mednafen-password-file <file>  optional Mednafen server password on the first line
  --key-file <file>   file whose first line is the room key (default key.txt); the key is never logged
  --allow <file>      IP allowlist: one IPv4/IPv6 address or CIDR per line, # comments; reloaded on SIGHUP or when the
                      file changes. Without it every address may try the key.
  --max-players <n>   players in the draft list and the teams (1..32, default 32)
  --max-spectators <n> spectators, apart from the players (0..32, default 16)
  --pack <dir>        the base content pack (default packs/classic); never part of the server build
  --mods <a,b>        mods in load order: paths, or names of folders next to the base pack
  Lobby host          first player by default. Change with the authenticated admin host <id> command.
  --name <text>       the room name shown in the lobby (default Kunio)
  --shots <rule>      super shots: hack (T358's, default) or original
  --simulation-fps <n>  match simulation rate: 20 (default), 30 or 60
  --skills <rule>     character skills: hack (T358's, default) or original
  --referee <dir>     write local match statistics, journal and OBS data (default off)
  --log <file>        also append the log to this file
  --update <dir>      an unpacked release (game/, server/ with their manifests): clients of another version are offered
                      its client, editor and the server for their platform; files are deflated once at start
  --update-rate <MB/s> all package downloads together (default 4; a quarter of it while a match is played)
  --admin-port <n>    TCP port of the admin API and panel (e.g. 7780); off by default. Reach it through an SSH tunnel
  --admin-token-file <file>  the admin bearer token, first line (default admin-token.txt; created when missing)
  --admin-bind <addr> the admin API's address (default 127.0.0.1, also ::1); keep it on loopback
  --config <file>     read options from a file of 'name value' lines (e.g. 'port 7777'); the command line wins
  --help              this text

Exit codes: 0 stopped, 1 cannot start (key, pack, port, allowlist), 2 bad arguments.";

    /// <summary>Parses the arguments after <c>host</c>. A config file is read here; its errors are argument errors.</summary>
    public static bool TryParse(string[] args, out HostOptions options, out string error)
    {
        options = new HostOptions();
        var cli = new List<(string Name, string? Value)>();
        string? config = null;
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            if (a is "--help" or "-h" or "-?") { options.Help = true; continue; }
            if (!a.StartsWith("--", StringComparison.Ordinal)) { error = $"unexpected argument '{a}'"; return false; }
            string name = a[2..];
            if (!Known(name)) { error = $"unknown option '{a}'"; return false; }
            if (i + 1 >= args.Length) { error = $"{a} needs a value"; return false; }
            string value = args[++i];
            if (name == "config") config = value;
            else cli.Add((name, value));
        }

        if (options.Help) { error = ""; return true; }
        if (config != null)
        {
            string text;
            try { text = File.ReadAllText(config); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { error = $"cannot read {config}: {e.Message}"; return false; }
            string folder = Path.GetDirectoryName(Path.GetFullPath(config)) ?? ".";
            options.ConfigFolder = folder;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                int hash = line.IndexOf('#');
                if (hash >= 0) line = line[..hash];
                line = line.Trim();
                if (line.Length == 0) continue;
                int space = line.IndexOfAny(new[] { ' ', '\t' });
                string name = space < 0 ? line : line[..space];
                string value = space < 0 ? "" : line[(space + 1)..].Trim();
                if (!Known(name) || name == "config") { error = $"{config}: line {i + 1}: unknown option '{name}'"; return false; }
                if (value.Length == 0) { error = $"{config}: line {i + 1}: '{name}' needs a value"; return false; }
                if (!options.Set(name, value, folder, out error)) { error = $"{config}: line {i + 1}: {error}"; return false; }
            }
        }

        foreach ((string name, string? value) in cli)
        {
            if (!options.Set(name, value!, null, out error)) return false;
            options._commandLine.Add(name);
        }
        if (options.Mednafen != null)
        {
            if (!options._explicitPort) options.Port = Kunio.Game.Net.Transport.MednafenTransport.DefaultPort;
            if (options.AllowFile != null || options.UpdateDir != null || options.AdminPort != null)
            { error = "--mednafen cannot be combined with --allow, --update or --admin-port"; return false; }
        }
        else if (options.MednafenPasswordFile != null)
        { error = "--mednafen-password-file requires --mednafen"; return false; }
        error = "";
        return true;
    }

    private static bool Known(string name) =>
        name is "port" or "key-file" or "allow" or "max-players" or "max-spectators" or "pack" or "mods" or "admin" or "log" or "name" or "config" or "shots" or "skills" or "simulation-fps"
            or "admin-port" or "admin-token-file" or "admin-bind" or "update" or "update-rate"
            or "mednafen" or "mednafen-password-file" or "referee";

    private bool Set(string name, string value, string? folder, out string error)
    {
        error = "";
        switch (name)
        {
            case "mednafen":
                if (string.IsNullOrWhiteSpace(value)) { error = "--mednafen needs a host"; return false; }
                Mednafen = value.Trim();
                return true;
            case "mednafen-password-file": MednafenPasswordFile = PathFrom(folder, value); return true;
            case "port":
                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int port) || port < 1 || port > 65535)
                { error = $"--port: '{value}' is not a port 1..65535"; return false; }
                Port = port;
                _explicitPort = true;
                return true;
            case "max-players":
                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int max) || max < 1 || max > 32)
                { error = $"--max-players: '{value}' is not 1..32"; return false; }
                MaxPlayers = max;
                return true;
            case "max-spectators":                                                      // E30.c
                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int spectators) || spectators > 32)
                { error = $"--max-spectators: '{value}' is not 0..32"; return false; }
                MaxSpectators = spectators;
                return true;
            case "admin-port":
                if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int adminPort) || adminPort < 1 || adminPort > 65535)
                { error = $"--admin-port: '{value}' is not a port 1..65535"; return false; }
                AdminPort = adminPort;
                return true;
            case "admin-token-file": _adminTokenFile = PathFrom(folder, value); return true;
            case "referee":
                if (string.IsNullOrWhiteSpace(value)) { error = "--referee needs a directory or off"; return false; }
                RefereeDir = value.Equals("off", StringComparison.OrdinalIgnoreCase) ? null : PathFrom(folder, value);
                return true;
            case "update": UpdateDir = PathFrom(folder, value); return true;                // E30.g
            case "update-rate":
                if (!double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double rate) || rate < 0.01 || rate > 1000)
                { error = $"--update-rate: '{value}' is not 0.01..1000 MB/s"; return false; }
                UpdateRate = (int)Math.Round(rate * 1_000_000);
                return true;
            case "admin-bind":
                if (!System.Net.IPAddress.TryParse(value, out _)) { error = $"--admin-bind: '{value}' is not an IP address"; return false; }
                AdminBind = value;
                return true;
            case "key-file": KeyFile = PathFrom(folder, value); return true;
            case "allow": AllowFile = PathFrom(folder, value); return true;
            case "pack": Pack = PathFrom(folder, value); return true;
            case "log": LogFile = PathFrom(folder, value); return true;
            case "mods":
                Mods = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(m => LooksLikePath(m) ? PathFrom(folder, m) : m).ToArray();
                return true;
            case "admin":
                error = "Remove --admin <name> or the admin line in server.conf. Use authenticated admin host <id> instead.";
                return false;
            case "name":
                if (System.Text.Encoding.UTF8.GetByteCount(value) > MaxNameBytes) { error = $"--{name}: at most {MaxNameBytes} UTF-8 bytes"; return false; }
                RoomName = value;
                return true;
            case "shots":
                if (value == "hack") Shots = Kunio.Game.Core.Flow.ShotRule.Hack;
                else if (value == "original") Shots = Kunio.Game.Core.Flow.ShotRule.Original;
                else { error = $"--shots: '{value}' is not hack or original"; return false; }
                return true;
            case "simulation-fps":
                if (!int.TryParse(value, out int fps) || !Kunio.Game.Core.Flow.MatchRate.IsValid(fps))
                { error = "--simulation-fps: expected 20, 30 or 60"; return false; }
                SimulationFps = fps;
                return true;
            case "skills":
                if (value == "hack") Skills = Kunio.Game.Core.Flow.SkillRule.Hack;
                else if (value == "original") Skills = Kunio.Game.Core.Flow.SkillRule.Original;
                else { error = $"--skills: '{value}' is not hack or original"; return false; }
                return true;
            default: error = $"unknown option '--{name}'"; return false;
        }
    }

    private static bool LooksLikePath(string mod) => mod.Contains('/') || mod.Contains('\\') || mod.StartsWith('.');

    /// <summary>A file of the admin API (deny.txt, admin-state.json): next to the config file, else in the current folder.</summary>
    public string AdminFile(string name) => PathFrom(ConfigFolder, name);

    private static string PathFrom(string? folder, string path) => folder == null || Path.IsPathRooted(path) ? path : Path.Combine(folder, path);

    /// <summary>A mod's folder: a path as given, else a folder of that name next to the base pack.</summary>
    public string ModPath(string mod) =>
        LooksLikePath(mod) || Path.IsPathRooted(mod) ? mod : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Pack)) ?? ".", mod);
}
