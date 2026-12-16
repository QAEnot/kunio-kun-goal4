using System.Net;

namespace Kunio.Game.Server;

/// <summary>
/// E5.l, NETPLAY.md §4 and §11: the dedicated server's IP allowlist. One IPv4 or IPv6 address or CIDR network per line; text after
/// <c>#</c> is a comment; blank lines are skipped. An IPv4 address mapped into IPv6 (<c>::ffff:a.b.c.d</c>, as a dual-mode socket
/// reports it) is checked as IPv4. Immutable: a reload builds a new list and swaps the reference.
/// </summary>
public sealed class Allowlist
{
    private readonly IPNetwork[] _networks;

    private Allowlist(IPNetwork[] networks) => _networks = networks;

    /// <summary>The number of entries.</summary>
    public int Count => _networks.Length;

    /// <summary>Parses the text of an allowlist file. Errors name the line (1-based) and stop the parse.</summary>
    public static bool TryParse(string text, out Allowlist? list, out string error)
    {
        var networks = new List<IPNetwork>();
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            int hash = line.IndexOf('#');
            if (hash >= 0) line = line[..hash];
            line = line.Trim();
            if (line.Length == 0) continue;
            if (!TryEntry(line, out IPNetwork network))
            {
                list = null;
                error = $"line {i + 1}: '{line}' is not an IPv4/IPv6 address or CIDR network";
                return false;
            }
            networks.Add(network);
        }

        list = new Allowlist(networks.ToArray());
        error = "";
        return true;
    }

    /// <summary>Reads and parses a file.</summary>
    public static bool TryLoad(string path, out Allowlist? list, out string error)
    {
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

    public bool Allows(IPAddress address) => Covers(_networks, address);

    internal static bool Covers(IEnumerable<IPNetwork> networks, IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        foreach (IPNetwork n in networks)
            if (n.BaseAddress.AddressFamily == address.AddressFamily && n.Contains(address)) return true;
        return false;
    }

    // An address is a /32 or /128 network; a network's address must have no bits set past the prefix (IPNetwork.TryParse refuses it).
    internal static bool TryEntry(string entry, out IPNetwork network)
    {
        if (entry.Contains('/')) return IPNetwork.TryParse(entry, out network);
        if (IPAddress.TryParse(entry, out IPAddress? address))
        {
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            network = new IPNetwork(address, address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? 32 : 128);
            return true;
        }
        network = default;
        return false;
    }
}
