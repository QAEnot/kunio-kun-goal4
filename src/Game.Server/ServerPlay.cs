using System.Globalization;
using Kunio.Game.Content;
using Kunio.Game.Core;

namespace Kunio.Game.Server;

/// <summary>
/// E3.5: <c>play &lt;rom.nes&gt; --team0 N --team1 N --mode M --humans H --seed S [--steps N] --out match.knrp</c> —
/// a match from menu options (<see cref="ClassicMatch.NewMatch"/>), played headless until it is over (see <c>Over</c>)
/// or the step limit, recorded as a <see cref="ClassicReplay"/>; prints the score, steps and hash.
/// </summary>
public static class ServerPlay
{
    public sealed record Result(int ExitCode, int Steps, int Score0, int Score1, ulong Hash, bool Finished);

    /// <summary>Parses the arguments after "play" and runs; messages go to <paramref name="output"/>/<paramref name="error"/>.</summary>
    public static int Execute(string[] args, TextWriter output, TextWriter error)
    {
        if (!TryParse(args, out string rom, out string outPath, out var values, out string message))
        {
            error.WriteLine(message);
            error.WriteLine("Usage: Kunio.Game.Server play <rom.nes> --team0 N --team1 N --mode M --humans H --seed S [--steps N] --out match.knrp");
            return 2;
        }
        ClassicMatchOptions options;
        try
        {
            options = new ClassicMatchOptions(values["team0"], values["team1"], (byte)values["mode"], Math.Max(1, values["humans"]), (ushort)values["seed"]);
        }
        catch (ArgumentOutOfRangeException e)
        {
            error.WriteLine($"Invalid option: {e.ParamName}.");
            return 2;
        }
        return Run(ClassicRomImage.Load(rom), options, values["humans"], values.GetValueOrDefault("steps", 24000), outPath, output, error).ExitCode;
    }

    /// <summary>The play command. Pads: <paramref name="humans"/> = 0 → four zero bytes every step; otherwise pads
    /// 1..humans from the seeded generator of tests/Game.Core.Tests/HeadlessMatchRunTests.cs (<c>SeededPads</c>: an LCG
    /// seed·1103515245 + 12345, a new direction/button choice per port every sixth step), seeded with the RNG seed.</summary>
    public static Result Run(ClassicRomImage rom, ClassicMatchOptions options, int humans, int steps, string outPath, TextWriter output, TextWriter error)
    {
        ClassicMatch match;
        try { match = ClassicMatch.NewMatch(rom.Prg, options); }
        catch (NotSupportedException e)
        {
            error.WriteLine($"Unsupported options: {e.Message}");
            return new Result(1, 0, 0, 0, 0, false);
        }
        byte[] start = match.Ram.ToArray();                                     // a replay starts from RAM (a new match is not frozen)
        var pads = new List<byte[]>();
        var input = new SeededPads(options.Seed, Enumerable.Range(0, Math.Min(humans, 4)).ToArray());
        var screens = new List<string>();
        try
        {
            bool finalScore = false;
            while (match.Steps < steps && !Over(match.Ram, finalScore))
            {
                finalScore |= match.Ram[0x58] == 0 && (match.Ram[0x59] & 0x7F) == 0x0A;
                byte[] p = input.AtStep((int)match.Steps).ToArray();
                match.Step(p);
                pads.Add(p);
                string screen = $"{match.Ram[0x58]:X2}/{match.Ram[0x59] & 0x7F:X2}";
                if (screens.Count == 0 || screens[^1].Split('@')[0] != screen) screens.Add(screen + "@" + match.Steps);
            }
        }
        catch (NotSupportedException e)
        {
            error.WriteLine($"Unported game path after {match.Steps} steps: {e.Message}");
            return new Result(1, (int)match.Steps, 0, 0, 0, false);
        }
        var replay = ClassicReplay.Record(rom.Prg, Convert.FromHexString(rom.Sha256), start, pads);
        if (outPath.Length > 0) File.WriteAllBytes(outPath, replay.Serialize());
        int s0 = Bcd(match.Ram[0x52E]), s1 = Bcd(match.Ram[0x52F]);
        bool finished = match.Steps < steps || Over(match.Ram, true) && match.Ram[0x58] != 0;
        output.WriteLine($"score {s0}-{s1}");
        output.WriteLine($"{match.Steps} steps{(finished ? ", match finished" : ", step limit reached")}, final hash {match.Hash():X16}");
        output.WriteLine("screens " + string.Join(" ", screens.Count > 40 ? screens.Take(20).Concat(new[] { "…" }).Concat(screens.TakeLast(20)) : screens));
        return new Result(0, (int)match.Steps, s0, s1, match.Hash(), finished);
    }

    // The match is over once the game leaves the match screen after its final score screen (match sub-screen $0A, after
    // $09): to the menus ($58 = 2) or the results screen ($58 = 3; finished at its sub-screen $0A as in
    // HeadlessMatchRunTests). The half-time menu (02/04 after 00/07..08) comes back to the match.
    private static bool Over(ReadOnlySpan<byte> ram, bool finalScoreSeen) =>
        (ram[0x58] == 3 && ram[0x59] == 0x0A) || (finalScoreSeen && ram[0x58] == 2);

    private static int Bcd(byte value) => (value >> 4) * 10 + (value & 0x0F);    // $052E + team, BCD (ClassicBallBounds)

    private static bool TryParse(string[] args, out string rom, out string outPath, out Dictionary<string, int> values, out string message)
    {
        rom = ""; outPath = ""; values = new Dictionary<string, int>(); message = "";
        if (args.Length < 1) { message = "Missing <rom.nes>."; return false; }
        rom = args[0];
        for (int i = 1; i < args.Length; i += 2)
        {
            if (i + 1 >= args.Length || !args[i].StartsWith("--", StringComparison.Ordinal)) { message = $"Unexpected argument '{args[i]}'."; return false; }
            string key = args[i][2..], text = args[i + 1];
            if (key == "out") { outPath = text; continue; }
            if (key is not ("team0" or "team1" or "mode" or "humans" or "seed" or "steps")) { message = $"Unknown option --{key}."; return false; }
            bool hex = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) || text.StartsWith('$');
            string digits = text.StartsWith('$') ? text[1..] : hex ? text[2..] : text;
            if (!int.TryParse(digits, hex ? NumberStyles.HexNumber : NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) || v < 0)
            { message = $"Invalid value '{text}' for --{key}."; return false; }
            values[key] = v;
        }
        foreach (string required in new[] { "team0", "team1", "mode", "humans", "seed" })
            if (!values.ContainsKey(required)) { message = $"Missing --{required}."; return false; }
        if (outPath.Length == 0) { message = "Missing --out."; return false; }
        if (values["humans"] > 4) { message = "--humans is 0..4."; return false; }
        if (values["seed"] > 0xFFFF) { message = "--seed is a 16-bit RNG state."; return false; }
        if (values.TryGetValue("steps", out int st) && st <= 0) { message = "--steps must be positive."; return false; }
        return true;
    }

    // tests/Game.Core.Tests/HeadlessMatchRunTests.cs, SeededPads (same algorithm).
    private sealed class SeededPads(uint seed, int[] ports)
    {
        private static readonly byte[] Directions = { 0x00, 0x08, 0x04, 0x02, 0x01, 0x0A, 0x09, 0x06, 0x05 };
        private static readonly byte[] Buttons = { 0x00, 0x80, 0x40, 0xC0 };
        private readonly byte[] _pads = new byte[4];

        public ReadOnlySpan<byte> AtStep(int step)
        {
            if (step % 6 == 0)
                foreach (int port in ports)
                {
                    seed = unchecked(seed * 1103515245 + 12345);
                    int r = (int)(seed >> 16);
                    _pads[port] = (byte)(Directions[r % 9] | Buttons[(r / 9) % 4]);
                }
            return _pads;
        }
    }
}
