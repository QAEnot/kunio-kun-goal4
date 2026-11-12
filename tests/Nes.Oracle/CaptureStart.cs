using System.Globalization;
using System.Text;

namespace Kunio.Nes.Oracle;

/// <summary>
/// Machine state recorded by research/mesen/capture.lua immediately before the
/// first traced instruction (sidecar "&lt;capture&gt;.csv.start.txt", format
/// kunio-capture-start/1): CPU registers, the physical PRG bank in each CPU
/// window and the 2 KiB internal RAM. Lines are "key=value"; unknown keys are
/// kept in <see cref="Extra"/> (for example raw "state.mapper.*" values).
/// </summary>
public sealed class CaptureStart
{
    public const string Format = "kunio-capture-start/1";
    private const int RamSize = 0x800;
    private const int WindowSize = 0x2000;

    public int Frame { get; private init; }
    public ushort Pc { get; private init; }
    public byte A { get; private init; }
    public byte X { get; private init; }
    public byte Y { get; private init; }
    public byte S { get; private init; }
    public byte P { get; private init; }

    /// <summary>PRG-relative offset of $8000/$A000/$C000/$E000, or null when Mesen reported no PRG mapping.</summary>
    public IReadOnlyList<int?> PrgWindowOffsets { get; private init; } = Array.Empty<int?>();

    public byte[] Ram { get; private init; } = Array.Empty<byte>();

    public IReadOnlyDictionary<string, string> Extra { get; private init; } = new Dictionary<string, string>();

    public static CaptureStart Load(string path) => Parse(File.ReadAllText(path, Encoding.UTF8));

    /// <summary>Sidecar path for a capture CSV.</summary>
    public static string PathFor(string capturePath) => capturePath + ".start.txt";

    public static CaptureStart Parse(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length == 0) continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) throw new InvalidDataException($"Malformed start line: '{Shorten(line)}'.");
            string key = line[..eq];
            if (!values.TryAdd(key, line[(eq + 1)..])) throw new InvalidDataException($"Duplicate key '{key}'.");
        }

        string Required(string key) =>
            values.TryGetValue(key, out string? v) ? v : throw new InvalidDataException($"Missing key '{key}'.");

        if (Required("format") != Format) throw new InvalidDataException($"Unsupported format '{values["format"]}'.");

        var windows = new int?[4];
        for (int w = 0; w < 4; w++)
        {
            string v = Required($"prg_window{w}");
            if (v.Length == 0) continue;
            int offset = Int(v, $"prg_window{w}");
            if (offset < 0 || offset % WindowSize != 0)
                throw new InvalidDataException($"prg_window{w}={v} is not an 8 KiB bank start.");
            windows[w] = offset;
        }

        string hex = Required("ram");
        if (hex.Length != RamSize * 2) throw new InvalidDataException($"ram has {hex.Length / 2} bytes, expected {RamSize}.");
        byte[] ram = Convert.FromHexString(hex);

        string[] known = { "format", "frame", "pc", "a", "x", "y", "sp", "p", "ram",
                           "prg_window0", "prg_window1", "prg_window2", "prg_window3" };
        return new CaptureStart
        {
            Frame = Int(Required("frame"), "frame"),
            Pc = (ushort)Ranged(Required("pc"), "pc", 0xFFFF),
            A = (byte)Ranged(Required("a"), "a", 0xFF),
            X = (byte)Ranged(Required("x"), "x", 0xFF),
            Y = (byte)Ranged(Required("y"), "y", 0xFF),
            S = (byte)Ranged(Required("sp"), "sp", 0xFF),
            P = (byte)Ranged(Required("p"), "p", 0xFF),
            PrgWindowOffsets = windows,
            Ram = ram,
            Extra = values.Where(kv => Array.IndexOf(known, kv.Key) < 0)
                          .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
        };
    }

    /// <summary>
    /// Loads RAM into the bus and seeds the PRG mapping. Returns false when the
    /// window layout could not be seeded (RAM is still loaded; windows are then learned from the trace).
    /// </summary>
    public bool ApplyTo(NesBus bus)
    {
        bus.LoadRam(Ram);
        if (PrgWindowOffsets.Any(o => o is null)) return false;
        return bus.Mapper.TrySeedFromWindows(PrgWindowOffsets.Select(o => o!.Value / WindowSize).ToArray());
    }

    /// <summary>Throws when the snapshot does not describe the trace's first instruction.</summary>
    public void CheckMatches(TraceExec first)
    {
        if (first.Pc != Pc || first.A != A || first.X != X || first.Y != Y || first.S != S || first.P != P || first.Frame != Frame)
        {
            throw new InvalidDataException(
                $"Start snapshot (frame {Frame}, pc ${Pc:X4}) does not match first trace row (line {first.Line}, frame {first.Frame}, pc ${first.Pc:X4}).");
        }
    }

    private static int Int(string s, string key) =>
        int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)
            ? v
            : throw new InvalidDataException($"{key}='{Shorten(s)}' is not a decimal integer.");

    private static int Ranged(string s, string key, int max)
    {
        int v = Int(s, key);
        return v >= 0 && v <= max ? v : throw new InvalidDataException($"{key}={v} is out of range.");
    }

    private static string Shorten(string s) => s.Length <= 40 ? s : s[..40] + "...";
}
