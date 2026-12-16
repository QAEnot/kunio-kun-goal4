using System.Globalization;
using System.Net;

namespace Kunio.Game.Server;

/// <summary>One ban: an IP address or CIDR network, or a player name (compared case-insensitively after trimming).</summary>
public sealed class Ban
{
    internal Ban(bool ip, string value, IPNetwork network, DateTime? expires, string reason)
    {
        Ip = ip;
        Value = value;
        Network = network;
        Expires = expires;
        Reason = reason;
    }

    public bool Ip { get; }
    public string Kind => Ip ? "ip" : "name";
    public string Value { get; }
    internal IPNetwork Network { get; }

    /// <summary>UTC; null: for ever.</summary>
    public DateTime? Expires { get; }
    public string Reason { get; }

    public bool Active(DateTime now) => Expires == null || Expires > now;

    internal string Line() =>
        $"{Kind} {Value}" + (Expires is DateTime e ? $" expires {e.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)}" : "")
        + (Reason.Length > 0 ? $" # {Reason}" : "");
}

/// <summary>
/// E29.f, docs/ADMIN.md §1 and §6: the bans of <c>deny.txt</c>, one per line: <c>&lt;kind&gt; &lt;value&gt; [expires &lt;ISO-8601
/// UTC&gt;] [# reason]</c>, kinds <c>ip</c> (address or CIDR) and <c>name</c>. Immutable: a change builds a new list (the owner swaps
/// the reference). An entry's id is its 1-based position.
/// </summary>
public sealed class Banlist
{
    public const int MaxReason = 200;

    private readonly Ban[] _bans;

    private Banlist(Ban[] bans) => _bans = bans;

    public static Banlist Empty { get; } = new(Array.Empty<Ban>());

    public IReadOnlyList<Ban> Bans => _bans;

    /// <summary>The ban with this id (1-based), or null.</summary>
    public Ban? Of(int id) => id >= 1 && id <= _bans.Length ? _bans[id - 1] : null;

    public static bool TryParse(string text, out Banlist? list, out string error)
    {
        var bans = new List<Ban>();
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i], reason = "";
            int hash = line.IndexOf('#');
            if (hash >= 0)
            {
                reason = line[(hash + 1)..].Trim();
                line = line[..hash];
            }

            line = line.Trim();
            if (line.Length == 0) continue;
            string[] words = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            DateTime? expires = null;
            string why = "";
            if (words.Length == 4 && words[2] == "expires")
            {
                if (DateTime.TryParse(words[3], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                        out DateTime e)) expires = e;
                else why = $"'{words[3]}' is not an ISO-8601 time";
            }
            else if (words.Length != 2) why = "expected '<kind> <value> [expires <time>] [# reason]'";

            Ban? ban = null;
            if (why.Length == 0) TryMake(words[0], words[1], expires, reason, out ban, out why);
            if (ban == null)
            {
                list = null;
                error = $"line {i + 1}: {why}";
                return false;
            }

            bans.Add(ban);
        }

        list = new Banlist(bans.ToArray());
        error = "";
        return true;
    }

    /// <summary>Reads a file; a missing file is an empty list.</summary>
    public static bool TryLoad(string path, out Banlist? list, out string error)
    {
        if (!File.Exists(path))
        {
            list = Empty;
            error = "";
            return true;
        }

        string text;
        try { text = File.ReadAllText(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            list = null;
            error = $"cannot read {path}: {e.Message}";
            return false;
        }

        if (!TryParse(text, out list, out error)) { error = $"{path}: {error}"; return false; }
        return true;
    }

    /// <summary>A new ban: kind <c>ip</c> or <c>name</c>; false with why for a bad kind, address or name.</summary>
    public static bool TryMake(string kind, string value, DateTime? expires, string reason, out Ban? ban, out string error)
    {
        ban = null;
        value = (value ?? "").Trim();
        reason = (reason ?? "").Replace('\r', ' ').Replace('\n', ' ').Replace('#', ' ').Trim();
        if (reason.Length > MaxReason) reason = reason[..MaxReason];
        if (kind == "ip")
        {
            if (!Allowlist.TryEntry(value, out IPNetwork network)) { error = $"'{value}' is not an IPv4/IPv6 address or CIDR network"; return false; }
            ban = new Ban(true, value, network, expires, reason);
        }
        else if (kind == "name")
        {
            if (value.Length == 0 || System.Text.Encoding.UTF8.GetByteCount(value) > HostOptions.MaxNameBytes || value.Any(char.IsWhiteSpace))
            { error = "a name ban is one word of at most 32 UTF-8 bytes"; return false; }
            ban = new Ban(false, value, default, expires, reason);
        }
        else { error = $"kind '{kind}' is not ip or name"; return false; }

        error = "";
        return true;
    }

    public Banlist With(Ban ban) => new(_bans.Append(ban).ToArray());

    public Banlist Without(int id) => new(_bans.Where((_, i) => i != id - 1).ToArray());

    /// <summary>The list without the bans expired at <paramref name="now"/>.</summary>
    public Banlist Active(DateTime now) => _bans.All(b => b.Active(now)) ? this : new(_bans.Where(b => b.Active(now)).ToArray());

    public bool Blocks(IPAddress address, DateTime now) =>
        Allowlist.Covers(_bans.Where(b => b.Ip && b.Active(now)).Select(b => b.Network), address);

    public bool Blocks(string name, DateTime now)
    {
        string n = (name ?? "").Trim();
        return _bans.Any(b => !b.Ip && b.Active(now) && string.Equals(b.Value, n, StringComparison.OrdinalIgnoreCase));
    }

    public string Text() => string.Concat(_bans.Select(b => b.Line() + "\n"));

    /// <summary>Writes the file atomically (a temp file, then a rename).</summary>
    public void Save(string path) => AtomicFile.Write(path, Text());
}

/// <summary>E29.f: a file written whole or not at all: a temp file next to it, then a rename over it.</summary>
public static class AtomicFile
{
    public static void Write(string path, string text)
    {
        string temp = path + ".tmp";
        File.WriteAllText(temp, text);
        File.Move(temp, path, overwrite: true);
    }
}
