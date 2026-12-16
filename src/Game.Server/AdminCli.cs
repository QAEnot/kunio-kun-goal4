using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Kunio.Game.Server;

/// <summary>
/// E29.j (docs/ADMIN.md §7): <c>admin</c>, the admin API from a shell on the server: <c>admin [--port n] [--token-file f]
/// [--config server.conf] [--json] &lt;command&gt; [args]</c>, always to 127.0.0.1. Exit codes: 0 ok, 1 refused by the server (its
/// message printed), 2 bad arguments, 3 server not reachable or the token refused. The admin token is never printed.
/// </summary>
public static class AdminCli
{
    public const string Usage =
@"Usage: Kunio.Game.Server admin [--port <n>] [--token-file <file>] [--config <server.conf>] [--json] <command> [args]

Calls the admin API of a server on this machine (127.0.0.1). Port and token file come from --config (else ./server.conf if
present, else 7780 and admin-token.txt). --json prints the API's JSON.
  status | players | log [-f] [-n N]
  kick <id|name> [reason] | host <id|name> | captain <id|name> [side 1|2] | to-list <id|name> | free-slot <number>
  settings <key=value>... | reset-draft | force-start | abort | next-game [--new-series] | release-pause | end-break
  name <text> | lock | unlock | max-players <n> | rotate-key <key>|--random | reset-state
  ban <ip|cidr|name> [--minutes n] [reason] | unban <id> | bans | allow list|add <entry>|remove <entry>
  say <text> | shutdown [seconds] | shutdown --cancel | restart [seconds]
Exit codes: 0 ok, 1 refused by the server, 2 bad arguments, 3 server not reachable or the token refused.";

    public const int DefaultPort = 7780;

    /// <summary>A failure with its exit code; the message goes to the error output.</summary>
    private sealed class Stop : Exception
    {
        public Stop(int code, string message) : base(message) => Code = code;
        public int Code { get; }
    }

    private sealed record Answer(HttpStatusCode Status, string Body)
    {
        public JsonNode? Json => Body.Length == 0 ? null : JsonNode.Parse(Body);

        /// <summary>The open response of a stream (the events).</summary>
        public HttpResponseMessage? Response { get; init; }
    }

    public static int Execute(string[] args, TextWriter output, TextWriter error, CancellationToken cancel = default)
    {
        try { return Run(args, output, cancel).GetAwaiter().GetResult(); }
        catch (Stop s)
        {
            error.WriteLine($"admin: {s.Message}");
            if (s.Code == 2) error.WriteLine("(admin --help for the commands)");
            return s.Code;
        }
    }

    private static async Task<int> Run(string[] args, TextWriter output, CancellationToken cancel)
    {
        int? port = null;
        string? tokenFile = null, config = null;
        bool json = false;
        int i = 0;
        for (; i < args.Length && args[i].StartsWith("--", StringComparison.Ordinal); i++)
        {
            string a = args[i];
            if (a == "--help") { output.WriteLine(Usage); return 0; }
            if (a == "--json") { json = true; continue; }
            if (i + 1 >= args.Length) throw new Stop(2, $"{a} needs a value");
            string v = args[++i];
            switch (a)
            {
                case "--port": port = Port(v); break;
                case "--token-file": tokenFile = v; break;
                case "--config": config = v; break;
                default: throw new Stop(2, $"unknown option {a}");
            }
        }
        if (i < args.Length && args[i] is "-h" or "help") { output.WriteLine(Usage); return 0; }
        if (i >= args.Length) throw new Stop(2, "no command");
        string command = args[i];
        string[] rest = args[(i + 1)..];

        if (config == null && File.Exists("server.conf")) config = "server.conf";
        if (config != null)
        {
            if (!HostOptions.TryParse(new[] { "--config", config }, out HostOptions o, out string why)) throw new Stop(2, why);
            port ??= o.AdminPort;
            tokenFile ??= o.AdminTokenFile;
        }

        port ??= DefaultPort;
        tokenFile ??= HostOptions.DefaultAdminTokenFile;
        string token;
        try { token = File.ReadAllText(tokenFile).Split('\n')[0].Trim(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new Stop(3, $"cannot read the token file {tokenFile}: {e.Message}"); }

        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}/"), Timeout = Timeout.InfiniteTimeSpan };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var cli = new Session(http, output, json, port.Value, cancel);
        return await cli.Do(command, rest);
    }

    private static int Port(string v) =>
        int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out int p) && p is >= 1 and <= 65535 ? p : throw new Stop(2, $"bad port '{v}'");

    private static int Number(string v, string what, int min, int max) =>
        int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n) && n >= min && n <= max
            ? n : throw new Stop(2, $"{what} is a whole number {min}-{max}, not '{v}'");

    private sealed class Session
    {
        private readonly HttpClient _http;
        private readonly TextWriter _out;
        private readonly bool _json;
        private readonly int _port;
        private readonly CancellationToken _cancel;

        public Session(HttpClient http, TextWriter output, bool json, int port, CancellationToken cancel)
        {
            _http = http;
            _out = output;
            _json = json;
            _port = port;
            _cancel = cancel;
        }

        public async Task<int> Do(string command, string[] a)
        {
            switch (command)
            {
                case "status": return Print(await Get("api/status"), Status);
                case "players": return Print(await Get("api/players"), Players);
                case "log": return await Log(a);
                case "kick":
                    Need(a, 1, 99, "kick <id|name> [reason]");
                    return await Act(HttpMethod.Post, $"api/players/{await Who(a[0])}/kick", new JsonObject { ["reason"] = Join(a, 1) });
                case "host": Need(a, 1, 1, "host <id|name>"); return await Act(HttpMethod.Post, $"api/players/{await Who(a[0])}/host");
                case "to-list": Need(a, 1, 1, "to-list <id|name>"); return await Act(HttpMethod.Post, $"api/players/{await Who(a[0])}/to-list");
                case "captain":
                {
                    Need(a, 1, 2, "captain <id|name> [side 1|2]");
                    var body = new JsonObject();
                    if (a.Length == 2) body["side"] = Number(a[1], "side", 1, 2) - 1;
                    return await Act(HttpMethod.Post, $"api/players/{await Who(a[0])}/captain", body);
                }
                case "free-slot": Need(a, 1, 1, "free-slot <number>"); return await Act(HttpMethod.Post, $"api/slots/{Number(a[0], "number", 1, 12)}/free");
                case "settings": Need(a, 1, 99, "settings <key=value>..."); return await Act(HttpMethod.Put, "api/room/settings", Settings(a));
                case "reset-draft": return await Simple(a, "api/room/reset-draft");
                case "force-start": return await Simple(a, "api/room/force-start");
                case "abort": return await Simple(a, "api/room/abort-match");
                case "release-pause": return await Simple(a, "api/room/release-pause");
                case "end-break": return await Simple(a, "api/room/end-break");
                case "next-game":
                    if (a.Length > 1 || a.Length == 1 && a[0] != "--new-series") throw new Stop(2, "next-game [--new-series]");
                    return await Act(HttpMethod.Post, "api/room/next-game", new JsonObject { ["newSeries"] = a.Length == 1 });
                case "name": Need(a, 1, 99, "name <text>"); return await Act(HttpMethod.Put, "api/room", new JsonObject { ["name"] = Join(a, 0) });
                case "lock": return await Act(HttpMethod.Put, "api/room", new JsonObject { ["locked"] = true });
                case "unlock": return await Act(HttpMethod.Put, "api/room", new JsonObject { ["locked"] = false });
                case "max-players":
                    Need(a, 1, 1, "max-players <n>");
                    return await Act(HttpMethod.Put, "api/room", new JsonObject { ["maxPlayers"] = Number(a[0], "max-players", 1, 32) });
                case "rotate-key": return await RotateKey(a);
                case "reset-state": return await Act(HttpMethod.Delete, "api/state");
                case "ban": return await Ban(a);
                case "unban": Need(a, 1, 1, "unban <id>"); return await Act(HttpMethod.Delete, $"api/bans/{Number(a[0], "id", 1, int.MaxValue)}");
                case "bans": return Print(await Get("api/bans"), Bans);
                case "allow": return await Allow(a);
                case "say": Need(a, 1, 99, "say <text>"); return await Act(HttpMethod.Post, "api/notice", new JsonObject { ["text"] = Join(a, 0) });
                case "shutdown":
                    if (a.Length == 1 && a[0] == "--cancel") return await Act(HttpMethod.Delete, "api/shutdown");
                    return await Countdown(a, "api/shutdown", "shutdown [seconds] | shutdown --cancel");
                case "restart": return await Countdown(a, "api/room/restart", "restart [seconds]");
                default: throw new Stop(2, $"unknown command '{command}'");
            }
        }

        // ---- HTTP ----

        private async Task<Answer> Send(HttpMethod method, string path, JsonNode? body = null, bool stream = false)
        {
            var request = new HttpRequestMessage(method, path);
            if (body != null) request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
            HttpResponseMessage r;
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_cancel);
                if (!stream) timeout.CancelAfter(TimeSpan.FromSeconds(10));
                r = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                if (stream && r.IsSuccessStatusCode) return new Answer(r.StatusCode, "") { Response = r };
                string text = await r.Content.ReadAsStringAsync(timeout.Token);
                r.Dispose();
                var answer = new Answer(r.StatusCode, text);
                if (r.StatusCode == HttpStatusCode.Unauthorized) throw new Stop(3, "the admin token was refused (401)");
                if (r.StatusCode == HttpStatusCode.TooManyRequests) throw new Stop(3, "too many failed attempts; wait a minute (429)");
                if ((int)r.StatusCode >= 300)
                {
                    if (_json) _out.WriteLine(text);
                    JsonNode? j = Try(text);
                    throw new Stop(1, $"{(int)r.StatusCode} {j?["error"]}: {j?["message"]}");
                }
                return answer;
            }
            catch (HttpRequestException e) { throw new Stop(3, $"the server is not reachable on 127.0.0.1:{_port}: {e.Message}"); }
            catch (TaskCanceledException) when (!_cancel.IsCancellationRequested) { throw new Stop(3, $"no answer from 127.0.0.1:{_port} in 10 s"); }
        }

        private static JsonNode? Try(string text)
        {
            try { return text.Length == 0 ? null : JsonNode.Parse(text); }
            catch (JsonException) { return null; }
        }

        private Task<Answer> Get(string path) => Send(HttpMethod.Get, path);

        private async Task<int> Act(HttpMethod method, string path, JsonNode? body = null, Func<JsonNode, string>? extra = null)
        {
            Answer a = await Send(method, path, body ?? new JsonObject());
            if (_json) _out.WriteLine(a.Body);
            else _out.WriteLine(extra != null && a.Json is JsonNode j ? extra(j) : "ok");
            return 0;
        }

        private Task<int> Simple(string[] a, string path)
        {
            if (a.Length != 0) throw new Stop(2, "no arguments expected");
            return Act(HttpMethod.Post, path);
        }

        private int Print(Answer a, Action<JsonNode> human)
        {
            if (_json || a.Json is not JsonNode j) _out.WriteLine(a.Body);
            else human(j);
            return 0;
        }

        // ---- arguments ----

        private static void Need(string[] a, int min, int max, string usage)
        {
            if (a.Length < min || a.Length > max) throw new Stop(2, "usage: " + usage);
        }

        private static string Join(string[] a, int from) => string.Join(' ', a.Skip(from));

        /// <summary>A player id, or the one player of that name (case-sensitive, then ignoring case).</summary>
        private async Task<int> Who(string who)
        {
            if (int.TryParse(who, NumberStyles.None, CultureInfo.InvariantCulture, out int id)) return id;
            JsonArray players = (await Get("api/players")).Json!.AsArray();
            List<int> Match(StringComparison c) => players.Where(p => string.Equals((string?)p!["name"], who, c)).Select(p => (int)p!["id"]!).ToList();
            List<int> ids = Match(StringComparison.Ordinal);
            if (ids.Count == 0) ids = Match(StringComparison.OrdinalIgnoreCase);
            if (ids.Count == 0) throw new Stop(1, $"no player named '{who}'");
            if (ids.Count > 1) throw new Stop(2, $"several players are named '{who}': ids {string.Join(", ", ids)}; give the id");
            return ids[0];
        }

        private static JsonObject Settings(string[] a)
        {
            var body = new JsonObject();
            foreach (string pair in a)
            {
                int eq = pair.IndexOf('=');
                if (eq <= 0) throw new Stop(2, $"'{pair}' is not key=value");
                string key = pair[..eq], value = pair[(eq + 1)..];
                body[key] = value is "true" or "false" ? JsonValue.Create(value == "true")
                    : int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n) ? JsonValue.Create(n)
                    : JsonValue.Create(value);
            }
            return body;
        }

        private Task<int> Countdown(string[] a, string path, string usage)
        {
            Need(a, 0, 1, usage);
            var body = new JsonObject();
            if (a.Length == 1) body["seconds"] = Number(a[0], "seconds", 0, 600);
            return Act(HttpMethod.Post, path, body);
        }

        private async Task<int> RotateKey(string[] a)
        {
            Need(a, 1, 1, "rotate-key <key>|--random");
            bool random = a[0] == "--random";
            string key = random ? Convert.ToBase64String(RandomNumberGenerator.GetBytes(18)).Replace('+', '-').Replace('/', '_') : a[0];
            await Act(HttpMethod.Post, "api/room/key", new JsonObject { ["key"] = key });
            if (random && !_json) _out.WriteLine($"new room key: {key}");                // printed once, for the players
            return 0;
        }

        private Task<int> Ban(string[] a)
        {
            if (a.Length == 0) throw new Stop(2, "usage: ban <ip|cidr|name> [--minutes n] [reason]");
            string value = a[0];
            int? minutes = null;
            var reason = new List<string>();
            for (int i = 1; i < a.Length; i++)
            {
                if (a[i] == "--minutes")
                {
                    if (i + 1 >= a.Length) throw new Stop(2, "--minutes needs a value");
                    minutes = Number(a[++i], "minutes", 1, int.MaxValue);
                }
                else reason.Add(a[i]);
            }

            string kind = IPAddress.TryParse(value, out _) || value.Contains('/') ? "ip" : "name";
            var body = new JsonObject { ["kind"] = kind, ["value"] = value, ["reason"] = string.Join(' ', reason) };
            if (minutes != null) body["minutes"] = minutes;
            return Act(HttpMethod.Post, "api/bans", body, j =>
                $"ban {j["id"]} ({kind} {value}); kicked: {(j["kicked"]!.AsArray().Count == 0 ? "nobody" : string.Join(", ", j["kicked"]!.AsArray()))}");
        }

        private async Task<int> Allow(string[] a)
        {
            if (a.Length == 0 || a[0] is not ("list" or "add" or "remove") || a[0] == "list" != (a.Length == 1) || a.Length > 2)
                throw new Stop(2, "usage: allow list | allow add <entry> | allow remove <entry>");
            Answer current = await Get("api/allowlist");
            JsonNode list = current.Json!;
            if (!(bool)list["enabled"]!) throw new Stop(1, "the server runs without --allow (no allowlist)");
            List<string> lines = list["lines"]!.AsArray().Select(l => (string)l!).ToList();
            if (a[0] == "list")
            {
                if (_json) _out.WriteLine(current.Body);
                else foreach (string l in lines) _out.WriteLine(l);
                return 0;
            }

            if (a[0] == "add") lines.Add(a[1]);
            else if (lines.RemoveAll(l => l.Trim() == a[1]) == 0) throw new Stop(1, $"'{a[1]}' is not in the allowlist");
            var body = new JsonObject { ["lines"] = new JsonArray(lines.Select(l => (JsonNode)JsonValue.Create(l)!).ToArray()) };
            return await Act(HttpMethod.Put, "api/allowlist", body, j => j["notCovered"]!.AsArray().Count == 0 ? "ok"
                : $"ok; connected players not covered (they stay): {string.Join(", ", j["notCovered"]!.AsArray())}");
        }

        private async Task<int> Log(string[] a)
        {
            bool follow = false;
            int count = 50;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] == "-f") follow = true;
                else if (a[i] == "-n" && i + 1 < a.Length) count = Number(a[++i], "-n", 1, 2000);
                else throw new Stop(2, "usage: log [-f] [-n N]");
            }

            Answer lines = await Get("api/log?after=0&limit=2000");
            JsonArray all = lines.Json!["lines"]!.AsArray();
            foreach (JsonNode? l in all.Skip(Math.Max(0, all.Count - count))) Line(l!);
            if (!follow) return 0;

            long seen = all.Count == 0 ? 0 : (long)all[^1]!["seq"]!;
            Answer events = await Send(HttpMethod.Get, "api/events", stream: true);
            using HttpResponseMessage response = events.Response!;
            using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(_cancel));
            string name = "";
            try
            {
                while (await reader.ReadLineAsync(_cancel) is string line)
                {
                    if (line.StartsWith("event: ", StringComparison.Ordinal)) name = line[7..];
                    else if (line.StartsWith("data: ", StringComparison.Ordinal) && name == "log")
                    {
                        JsonNode l = JsonNode.Parse(line[6..])!;
                        if ((long)l["seq"]! <= seen) continue;
                        seen = (long)l["seq"]!;
                        Line(l);
                    }
                }
            }
            catch (OperationCanceledException) { return 0; }
            catch (IOException) { throw new Stop(3, "the server closed the event stream"); }
            throw new Stop(3, "the server closed the event stream");
        }

        private void Line(JsonNode l)
        {
            if (_json) { _out.WriteLine(l.ToJsonString()); return; }
            string time = (string?)l["time"] ?? "";
            _out.WriteLine($"{(time.Length >= 19 ? time[11..19] : time)}  {l["text"]}");
            _out.Flush();
        }

        // ---- human output ----

        private void Status(JsonNode s)
        {
            JsonNode server = s["server"]!, room = s["room"]!;
            _out.WriteLine($"server  {server["version"]}, protocol {server["protocol"]}, UDP {server["port"]}, up {Duration((long)server["uptimeMs"]!)}" +
                           $", content {server["content"]}" + (server["shutdownAt"] is JsonNode at ? $", {server["shutdownKind"]} at {at}" : ""));
            _out.WriteLine($"room    {room["id"]} '{room["name"]}', {room["phase"]}{((bool)room["locked"]! ? ", locked" : "")}, " +
                           $"players {room["players"]}/{room["maxPlayers"]} (numbers {room["humans"]}, spectators {room["spectators"]}, kept {room["keptSlots"]})");
            if (s["match"] is JsonNode m)
                _out.WriteLine($"match   step {m["step"]}, half {m["half"]}, score {Score(m["score"])}" +
                               ((bool)m["paused"]! ? ", paused" : "") + ((bool)m["breakHeld"]! ? ", break" : ""));
        }

        private static string Score(JsonNode? score) => score is JsonArray a ? $"{a[0]}:{a[1]}" : "-";

        private void Players(JsonNode p)
        {
            _out.WriteLine($"{"id",3}  {"name",-16} {"address",-15} {"no",2}  {"role",-9} {"health",-12} rtt");
            foreach (JsonNode? x in p.AsArray())
            {
                string flags = ((bool)x!["host"]! ? " host" : "") + ((bool)x["captain"]! ? " captain" : "") + (x["keptUntil"] is JsonNode k ? $" kept until {k}" : "");
                _out.WriteLine($"{x["id"],3}  {x["name"],-16} {x["address"] ?? "-",-15} {x["number"] ?? "-",2}  {x["role"],-9} {x["health"],-12} " +
                               $"{((int)x["rttMs"]! < 0 ? "-" : x["rttMs"] + " ms")}{flags}");
            }
        }

        private void Bans(JsonNode b)
        {
            foreach (JsonNode? x in b.AsArray())
                _out.WriteLine($"{x!["id"],3}  {x["kind"],-4} {x["value"],-20} {(x["expires"] is JsonNode e ? "until " + e : "forever"),-30} {x["reason"]}");
        }

        private static string Duration(long ms)
        {
            var t = TimeSpan.FromMilliseconds(ms);
            return t.TotalDays >= 1 ? $"{(int)t.TotalDays}d {t.Hours}h" : t.TotalHours >= 1 ? $"{t.Hours}h {t.Minutes}m" : $"{t.Minutes}m {t.Seconds}s";
        }
    }
}
