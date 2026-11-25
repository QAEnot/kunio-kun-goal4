using Kunio.Nes.Oracle;
using System.Text.RegularExpressions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// The menu routes of research/mesen/start_scenarios.lua (E3.4) and their driver, identical to start_capture.lua's:
/// at each main-loop step, given the RAM at 07:C478, the pads for that step.
/// </summary>
internal sealed class StartRoutes
{
    internal sealed record Action(int Screen, int Sub, int State, byte Pad1, byte Pad2, int Until, int Value);

    private readonly List<Action> remaining;
    private bool pressed;

    private StartRoutes(IEnumerable<Action> actions) => remaining = actions.ToList();

    internal static string ScenarioFile => Path.Combine(LocalAssets.RepositoryRoot, "research", "mesen", "start_scenarios.lua");

    internal static IReadOnlyDictionary<string, IReadOnlyList<Action>> Load()
    {
        var result = new Dictionary<string, IReadOnlyList<Action>>();
        List<Action>? current = null;
        foreach (string raw in File.ReadLines(ScenarioFile))
        {
            string line = raw.Split("--")[0].Trim();
            var name = Regex.Match(line, @"^\[""([a-z0-9-]+)""\]\s*=\s*\{$");
            if (name.Success) { current = new List<Action>(); result[name.Groups[1].Value] = current; continue; }
            var entry = Regex.Match(line, @"^\{(.*)\},?$");
            if (!entry.Success || current is null) continue;
            var fields = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(entry.Groups[1].Value, @"(\w+)\s*=\s*(""[^""]*""|-?0x[0-9A-Fa-f]+|-?\d+)"))
                fields[m.Groups[1].Value] = m.Groups[2].Value.Trim('"');
            int Num(string k, int d) => fields.TryGetValue(k, out var v) ? (v.Contains("0x") ? (v.StartsWith("-") ? -Convert.ToInt32(v[3..], 16) : Convert.ToInt32(v[2..], 16)) : int.Parse(v)) : d;
            current.Add(new Action(Num("screen", -1), Num("sub", -1), Num("state", -1),
                Buttons(fields.GetValueOrDefault("p1", "")), Buttons(fields.GetValueOrDefault("p2", "")), Num("till", -1), Num("value", 0)));
        }
        return result;
    }

    internal static StartRoutes For(string scenario) => new(Load()[scenario]);

    internal static byte Buttons(string names)
    {
        byte b = 0;
        foreach (string n in names.Split(',', StringSplitOptions.RemoveEmptyEntries))
            b |= n.Trim() switch
            {
                "a" => 0x80, "b" => 0x40, "select" => 0x20, "start" => 0x10,
                "up" => 0x08, "down" => 0x04, "left" => 0x02, "right" => 0x01,
                _ => throw new InvalidDataException($"Unknown button '{n}'."),
            };
        return b;
    }

    internal bool Done => remaining.Count == 0;

    /// <summary>Pads 1 and 2 for the step that starts with <paramref name="ram"/>.</summary>
    internal (byte, byte) Next(ReadOnlySpan<byte> ram)
    {
        if (pressed) { pressed = false; return (0, 0); }
        while (remaining.Count > 0)
        {
            Action a = remaining[0];
            if (a.Until >= 0 && ram[a.Until] == a.Value) { remaining.RemoveAt(0); continue; }
            bool match = (a.Screen < 0 || ram[0x58] == a.Screen) && (a.Sub < 0 || (ram[0x59] & 0x7F) == a.Sub) && (a.State < 0 || ram[0x5C9] == a.State);
            if (!match) return (0, 0);
            if (a.Until < 0) remaining.RemoveAt(0);
            pressed = true;
            return (a.Pad1, a.Pad2);
        }
        return (0, 0);
    }
}
