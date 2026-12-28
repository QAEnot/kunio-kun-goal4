using System.Reflection;
using System.Text.Json;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Text;
using Kunio.Game.Net.Client;
using Kunio.Nes.Oracle.T358;

if (args.Length < 5)
    throw new ArgumentException("R5.nes pack directory version[-check] left,right,side [...]");
var file = File.ReadAllBytes(args[0]);
var content = ContentPack.LoadSet(args[1]);
string dir = Directory.CreateDirectory(args[2]).FullName;
bool verify = args[3].EndsWith("-check", StringComparison.Ordinal);
int version = int.Parse(verify ? args[3][..^6] : args[3]);
var plan = version switch
{
    14 => CoachPlan.Adaptive,
    15 => CoachPlan.Returns,
    16 => CoachPlan.Field,
    17 => CoachPlan.Control,
    18 => CoachPlan.Trained,
    _ => throw new ArgumentException()
};
var text = Strings.Create("ru", content.Text);
using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Replay.html")!);
string template = reader.ReadToEnd();
int[] display = [0x58, 0x59, 0x5C, 0x52A, 0x52E, 0x52F, 0x559, 0x55B, 0x5BF, 0x5C0, 0x5C1, 0x5FD, 0x492, 0x4D6, 0xF2, 0xF3, 0xF5];
var errors = new System.Collections.Concurrent.ConcurrentQueue<string>();
Parallel.ForEach(args.Skip(4).Distinct(), new ParallelOptions { MaxDegreeOfParallelism = 12 }, pair =>
{
    try { Play(pair); }
    catch (Exception ex) { errors.Enqueue($"{pair}: {ex.Message}"); }
});
foreach (string error in errors) Console.Error.WriteLine(error);
return errors.IsEmpty ? 0 : 1;

void Play(string pair)
{
    var spec = pair.Split(',').Select(int.Parse).ToArray();
    if (spec.Length != 3 || (uint)spec[0] >= MatchConfig.TeamCount || (uint)spec[1] >= MatchConfig.TeamCount)
        throw new ArgumentException("Expected two T358 team IDs and the Prime side");
    int[] team = spec[..2];
    int initial = spec[2], side = initial, swap = 0;
    if (team[0] == team[1] || initial is < 0 or > 1) throw new ArgumentException(pair);
    string name = $"v{version}-{team[0]}-{team[1]}-{side}";
    string dataPath = Path.Combine(dir, name + ".json"), htmlPath = Path.Combine(dir, name + ".html");
    using var recorded = verify ? JsonDocument.Parse(File.ReadAllBytes(dataPath)) : null;
    if (!verify && (File.Exists(dataPath) || File.Exists(htmlPath))) throw new IOException("Use a new fixture or -check.");
    void Log(string message) => Console.WriteLine($"{name} {message}");
    // Only the two player counts at setup and the raw controller samples
    // are configured. R5 owns the clock, contacts, AI, physics and result.
    var m = T358Machine.LoadR5(file);
    m.SkipPixels = true;
    long frame = -1;
    m.OnStep = machine =>
    {
        if (frame == machine.Frames) return;
        frame = machine.Frames;
        if (frame >= 1200 && frame < 1320 && frame % 60 < 6) machine.Pads[0] = 0x80;
    };
    T358Menus.ToMatch(m, team[0], team[1]);
    if (m.Ram[0x70B] != 2 || m.Ram[0x57] != 0x42) throw new InvalidDataException("Expected Turbo minibattle");
    m.Pads[0] = m.Pads[1] = 0;
    // The lineup screen still has the roster. The field reuses parts of
    // this buffer. Both captains leave the initial tactics unchanged.
    for (int o = 0; o < 12; o++)
        if (m.Ram[0x532 + o] != o / 2) throw new InvalidDataException("Unexpected starting roster");
    var humans = new HumanControl();
    void Configure()
    {
        swap = m.Ram[0x52C] == team[0] ? 0 : 1;
        side = initial ^ swap;
        m.Poke(0x757 + side, 6);
        m.Poke(0x758 - side, 0);
    }
    var lineups = new[] { TeamLineup.Default(0, 6), TeamLineup.Default(1, 6) };
    var records = team.Select(t => TeamRecord.FromClassic(content.Rom, Teams.EngineTeam(t))).ToArray();
    CoachTeam Create()
    {
        var c = new CoachTeam(side, records[initial], team[initial], lineups[side], plan);
        c.Scout(records[1 - initial], team[1 - initial], lineups[1 - side]);
        humans.Clear();
        for (int i = side; i < 12; i += 2) humans.SetObject(i + 1, (byte)i);
        return c;
    }
    Configure();
    CoachTeam? coach = null;
    byte[] state = new byte[0x800], pads = new byte[12];
    var frames = new List<int[]>();
    var tape = new List<string>();
    int[] orders = new int[12], reads = new int[12], touches = new int[12];
    int lastHalf = -1, invalid = 0, polls = 0, live = 0;
    void Step()
    {
        var r = m.Ram;
        var w = m.Wram;
        int half = r[0x559];
        if (half != lastHalf)
        {
            if (r[0x52C + side] != team[initial] || r[0x52D - side] != team[1 - initial] || r[0x70B] != 2)
                throw new InvalidDataException("Team assignment changed");

            coach = Create();
            lastHalf = half;
            Log($"half {half} teams {r[0x52C]}/{r[0x52D]} map {Convert.ToHexString(w.Slice(0x1800, 12))} roster {Convert.ToHexString(r.Slice(0x532, 12))}");
        }
        if (r[0x59] == 2 && r[0x5C] == 0)
        {
            live++;
            for (int o = 0; o < 12; o++)
                if ((r[0x650 + o] < 128) != (o % 2 == side)) invalid++;
        }
        foreach (int i in display)
            state[i] = r[i];
        // R5 C091 accepts two 256-pixel pages. Recenter our narrower
        // WideView on that window. CoachField still masks off-camera data.
        int camera = r[0xF0] + (r[0xF1] << 8) + 128;
        state[0xF0] = (byte)camera;
        state[0xF1] = (byte)(camera >> 8);
        var row = new int[44];
        row[0] = r[0x5C1] * 60 + r[0x5C0] * 10 + r[0x5BF];
        row[1] = half + 1;
        row[2] = r[0x52E] / 16 * 10 + r[0x52E] % 16;
        row[3] = r[0x52F] / 16 * 10 + r[0x52F] % 16;
        row[4] = (r[0x492] & 64) != 0 && r[0x4D6] < 12 ? r[0x4D6] : -1;
        if (row[4] >= 0 && r[0x59] == 2) touches[row[4] ^ swap]++;
        for (int o = 0; o <= 12; o++)
        {
            state[0x74 + o] = (byte)((w[0x1B60 + o] & 127) | (w[0x1B70 + o] & 128));
            for (int axis = 0; axis < 3; axis++)
            {
                int source = 0x18A0 + axis * 0x60 + o, dest = 0x314 + axis * 0x39 + o;
                state[dest] = w[source];
                state[dest + 19] = w[source + 32];
                row[5 + 3 * o + axis] = (short)(w[source] + w[source + 32] * 256);
            }
        }
        // Keep the teams on the same side of the diagram across ends.
        if (swap != 0)
        {
            (row[2], row[3]) = (row[3], row[2]);
            if (row[4] >= 0) row[4] ^= 1;
            for (int i = 5; i < 44; i += 3) row[i] = 1024 - row[i];
            for (int i = 5; i < 41; i += 6)
                for (int j = i; j < i + 3; j++) (row[j], row[j + 3]) = (row[j + 3], row[j]);
        }
        frames.Add(row);
        if (recorded == null) coach!.Play(state, humans, pads);
        else Convert.FromHexString(recorded.RootElement.GetProperty("tape")[tape.Count].GetString()!).CopyTo(pads, 0);
        tape.Add(Convert.ToHexString(pads));
    }
    m.OnStep = machine =>
    {
        switch (machine.Cpu.PC)
        {
            // Immediately after the two six-channel serial reads, before
            // the ROM derives edges, held durations, gestures and actions.
            case 0xED8C when m.Ram[0x58] == 0 && m.Ram[0x59] <= 6:
                polls++;
                for (int i = 0; i < 12; i++)
                {
                    int o = m.Wram[0x1800 + i];
                    m.Poke(0x7E0 + i, o < 12 && o % 2 == side ? pads[o] : (byte)0);
                }
                break;
            case 0x8015 when m.PrgBank(0) == 6:
                Step();
                break;
            case 0xB4E3 when m.PrgBank(1) == 9 && m.Ram[0x59] == 2:
                reads[m.Wram[0x1800 + m.Cpu.X] ^ swap]++;
                break;
            case 0x8347 when m.PrgBank(0) == 6 && m.Ram[0x59] == 2:
                orders[m.Cpu.X ^ swap]++;
                break;
        }
    };
    for (int i = 0; ; i++)
    {
        var r = m.Ram;
        int screen = r[0x58] * 256 + r[0x59];
        if (lastHalf == 1 && (screen is 8 or 10 or 12 or 0x284 || r[0x559] > 1)) break;
        if (lastHalf == 0 && swap == 0 && r[0x52C] == team[1] && r[0x52D] == team[0])
        {
            Configure();
            Array.Clear(pads);
        }
        if (i % 5000 == 0) Log($"{i} {screen:X4} {r[0x559]} {r[0x5C1]}:{r[0x5C0]}{r[0x5BF]} {r[0x52E]:X}-{r[0x52F]:X} count {r[0x757]}/{r[0x758]} invalid {invalid} {frames.Count} {live} {polls}");
        if (i > 70000 || r[0x559] > 1) throw new InvalidDataException($"No regulation end {screen:X4}");
        m.Pads[0] = m.Pads[1] = i % 60 < 6 ? screen switch { 0x284 => (byte)8, 8 or 5 or 0x283 => (byte)1, _ => (byte)0 } : (byte)0;
        try { m.RunFrame(); }
        catch (InvalidOperationException failure)
        {
            throw new InvalidDataException($"Discarding incomplete match {name} at frame {m.Frames}, screen {screen:X4}. {failure.Message}", failure);
        }
    }
    if (invalid > 0 || lastHalf != 1 || frames[^1][0] != 0 || frames.Any(f => f[1] is < 1 or > 2))
        throw new InvalidDataException($"Invalid result {name} assignment errors {invalid} clock {frames[^1][0]}");
    for (int o = 0; o < 12; o++)
    {
        bool human = o % 2 == initial;
        if ((reads[o] > 0) != human || (orders[o] > 0) == human)
            throw new InvalidDataException($"Control mismatch {name} object {o}, reads {reads[o]}, orders {orders[o]}");
    }
    string[] teams = team.Select((t, s) => text[$"team.{t}"] + (s == initial ? $" · Прайм {version}" : " · R5 Turbo")).ToArray();
    var names = team.Select(t => Enumerable.Range(0, 6).Select(c => text[$"player.{t}.{c}"]).ToArray()).ToArray();
    string title = string.Join(" — ", teams);
    var json = JsonSerializer.Serialize(new { title, framesPerSecond = 20, teams, lineups = names, secondLineups = names, frames });
    var result = new { version, team, side = initial, score = frames[^1][2..4], invalid, orders, reads, touches, live, polls };
    Log(JsonSerializer.Serialize(result));
    string data = JsonSerializer.Serialize(new { result, tape });
    string html = template.Replace("__REPLAY_JSON__", json);
    if (verify)
    {
        if (File.ReadAllText(dataPath) != data || File.ReadAllText(htmlPath) != html)
            throw new InvalidDataException($"Replay mismatch {name}");
        Log($"Verified {frames.Count} steps");
    }
    else
    {
        File.WriteAllText(dataPath, data);
        File.WriteAllText(htmlPath, html);
    }
}
