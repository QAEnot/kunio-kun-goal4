using System.Text;
using Kunio.Nes.Oracle.T358;
using Xunit;

namespace Kunio.Nes.Oracle.Tests;

/// <summary>
/// E32.b probe (research/notes/T358-SKILLS.md): the seven roster skills and the shot from the ball on <see cref="T358Machine"/>.
/// Skipped unless KUNIO_T358_SKILL_PROBE names an output directory; each scenario writes &lt;dir&gt;/skill-&lt;name&gt;.txt.
/// KUNIO_T358_SKILL_PROBE_ONLY (a regex) selects scenarios.
/// </summary>
public sealed class T358SkillProbe
{
    private const string Env = "KUNIO_T358_SKILL_PROBE";
    private const byte A = 1, B = 2, Up = 0x10, Down = 0x20, Left = 0x40, Right = 0x80;

    [SkippableTheory]
    [InlineData("explore")]
    [InlineData("lift2-8-B-60-N")]
    [InlineData("step-walk-B-3-F-F-6")]
    [InlineData("step-walk-B-3-F-F-9")]
    [InlineData("step-walk-B-3-F-F-12")]
    [InlineData("step-walk-B-3-N-N-12")]
    [InlineData("step-walk-B-3-F-UF-12")]
    [InlineData("step-hold-none-0-N")]
    [InlineData("step-hold-B-3-N")]
    [InlineData("step-hold-B-26-N")]
    [InlineData("step-hold-B-26-F")]
    [InlineData("step-hold-A-28-N")]
    [InlineData("step-hold-A-28-F")]
    [InlineData("step-hold-B-3-N-U")]
    [InlineData("step-hold-B-3-N-F")]
    [InlineData("step-loose-none-0-N")]
    [InlineData("step-loose-B-4-N")]
    [InlineData("step-loose-B-4-F")]
    [InlineData("step-loose-A-4-N")]
    [InlineData("step-loose-AH-4-F")]
    [InlineData("hold-jump-00")]
    [InlineData("hold-jump-04")]
    [InlineData("hold-jump-00-ctx0")]
    [InlineData("hold-jump-04-ctx0")]
    [InlineData("holdrun-jump-00")]
    [InlineData("holdrun-jump-04")]
    [InlineData("ballshot-B-8")]
    [InlineData("ballshot-B-16")]
    [InlineData("ballshot-A-8")]
    [InlineData("ballshot-lift-B")]
    [InlineData("ballshot-lift-A")]
    [InlineData("ballshot-ride-B")]
    [InlineData("ballshot-ride-A")]
    [InlineData("dodge-00-g3")]
    [InlineData("dodge-80-g3")]
    [InlineData("dodge-80-g6")]
    [InlineData("dodge-80-g10")]
    [InlineData("knee-00")]
    [InlineData("knee-40")]
    [InlineData("knee-40-walk")]
    [InlineData("knee-40-stand")]
    [InlineData("knee-00-land")]
    [InlineData("knee-40-land")]
    [InlineData("krut-00")]
    [InlineData("krut-02")]
    [InlineData("drill-00")]
    [InlineData("drill-08")]
    [InlineData("drill-08-dribble")]
    [InlineData("drill-00-run")]
    [InlineData("drill-08-run")]
    [InlineData("drill-08-loose")]
    [InlineData("drill-00-loose")]
    [InlineData("volley-w0-R")]
    [InlineData("volley-w0-L")]
    [InlineData("volley-w0-sadzhi-L")]
    [InlineData("volley-w1-L")]
    [InlineData("volley-w1-stand-L")]
    [InlineData("volley-w2-stand-L")]
    [InlineData("volley-w2-stand-R")]
    [InlineData("volley-w2-stand-N")]
    [InlineData("volley-w2-L")]
    [InlineData("spinner-00")]
    [InlineData("spinner-10")]
    public void Scenario(string name)
    {
        string? dir = Environment.GetEnvironmentVariable(Env);
        Skip.If(string.IsNullOrEmpty(dir), $"E32.b research probe: set {Env}=<output dir> to run.");
        string? only = Environment.GetEnvironmentVariable(Env + "_ONLY");
        Skip.If(!string.IsNullOrEmpty(only) && !System.Text.RegularExpressions.Regex.IsMatch(name, only), "not selected by " + Env + "_ONLY");
        string path = Path.Combine(LocalAssets.RepositoryRoot, "research", "roms", "Goal 3 NST [T358].nes");
        Skip.IfNot(File.Exists(path), "Private T358 ROM not available.");
        var log = new StringBuilder();
        var m = new T358Machine(File.ReadAllBytes(path)) { LatchedOuter = true };
        switch (name)
        {
            case "explore": Explore(m, log); break;
            case var n when n.StartsWith("lift2"): Lift2(m, log, name); break;
            case var n when n.StartsWith("step"): Steps(m, log, name); break;
            default: Run(m, log, name); break;
        }
        Directory.CreateDirectory(dir!);
        File.WriteAllText(Path.Combine(dir!, $"skill-{name}.txt"), log.ToString());
    }

    private static int X(T358Machine m, int o) => m.Wram[0x18C0 + o] << 8 | m.Wram[0x18A0 + o];
    private static int Y(T358Machine m, int o) => m.Wram[0x1920 + o] << 8 | m.Wram[0x1900 + o];
    private static int Z(T358Machine m, int o) => m.Wram[0x19E0 + o] - m.Wram[0x19C0 + o];

    private static string Obj(T358Machine m, int o) =>
        $"o{o} mv={m.Ram[0x459 + o]:X2} st={m.Ram[0x486 + o]:X2} act={m.Ram[0x479 + o]:X2} sk={m.Ram[0x4F1 + o]:X2} ch={m.Ram[0x532 + o]:X2} " +
        $"740={m.Ram[0x740 + o]:X2} 7A40={m.Wram[0x1A40 + o]:X2} face={m.Ram[0x4A3 + o]:X2} x={X(m, o):X4} y={Y(m, o):X4} z={Z(m, o)}";

    private static string Common(T358Machine m) =>
        $"f{m.Frames} own={m.Ram[0x4D6]:X2} 52A/B={m.Ram[0x52A]:X2}/{m.Ram[0x52B]:X2} 785={m.Ram[0x785]:X2} 5FC={m.Ram[0x5FC]:X2} " +
        $"ctl={m.Wram[0x1800]:X2}/{m.Wram[0x1801]:X2} ball mv={m.Ram[0x465]:X2} x={X(m, 12):X4} y={Y(m, 12):X4} z={Z(m, 12)} 1D={m.Ram[0x1D]:X2}";

    private static void Explore(T358Machine m, StringBuilder log)
    {
        long start = T358Menus.ToMatch(m, 8, 12);
        while (m.Frames < start + 600)
        {
            m.Pads[0] = m.Pads[1] = 0;
            m.RunFrame();
            if (m.Frames % 20 == 0)
            {
                log.AppendLine(Common(m));
                for (int o = 0; o < 12; o++) log.AppendLine("  " + Obj(m, o));
            }
        }
    }

    // E32.h: holder standing (object 0), A+B for <ab> frames, then <button> (B/A/AH = A held) with <dir> (N/F = right/forward,
    // U = up) after <delay> frames; per-frame log with the router entry count (09:B4C9).
    private static void Lift2(T358Machine m, StringBuilder log, string name)
    {
        string[] part = name.Split('-');
        int ab = int.Parse(part[1]), delay = int.Parse(part[3]);
        string button = part[2];
        byte dir = part[4] switch { "F" => Right, "U" => Up, "B" => Left, _ => 0 };
        byte abDir = part.Length > 5 && part[5] == "ABF" ? Right : (byte)0;
        T358Menus.ToMatch(m, 8, 12);
        for (int i = 0; i < 30; i++) m.RunFrame();
        int routes = 0;
        m.OnStep = mm => { if (mm.Cpu.PC == 0xB4C9 && mm.PrgBank(1) == 0x09) routes++; };
        int phase = 0, t0 = 0;
        bool wasLoose = false;
        for (int r = 0; r < 900; r++)
        {
            if (Loose(m)) wasLoose = true;
            m.Poke(0x4F1, 0);
            byte p0 = 0;
            if (phase == 0) { p0 = B; if (r >= 1) phase = 1; }
            else if (phase == 1)
            {
                bool ready = wasLoose && m.Ram[0x4D6] == 0 && (m.Ram[0x52A] & 0x80) != 0 && (m.Ram[0x459] & 0x7F) is 0x01 or 0x0B;
                if (!ready && Loose(m) && Z(m, 12) == 0) Place(m, 0, X(m, 12), Y(m, 12));
                if (ready) { phase = 2; t0 = r + 1; routes = 0; log.AppendLine($"ready r{r}"); }
            }
            else
            {
                int k = r - t0;
                if (k < ab) p0 = (byte)(A | B | abDir);
                int hold = button == "AH" ? 40 : 8;
                if (k >= ab + delay && k < ab + delay + hold) p0 |= (byte)((button == "B" ? B : A) | dir);
                if (k > 400) break;
            }
            m.Pads[0] = p0;
            m.RunFrame();
            if (phase == 2)
                log.AppendLine($"k{r - t0} rt={routes} pad={p0:X2} mv0={m.Ram[0x459]:X2} st0={m.Ram[0x486]:X2} act0={m.Ram[0x479]:X2} ball={m.Ram[0x465]:X2} " +
                               $"h={m.Ram[0x392]:X2} z={Z(m, 12)} own={m.Ram[0x4D6]:X2} 52A={m.Ram[0x52A]:X2} 570={m.Ram[0x570]:X2} 04={m.Ram[0x04]:X2} 08={m.Ram[0x08]:X2}");
        }
    }

    /// <summary>E32.h: the script of a "step-..." scenario by logic step (the machine runs one field step every 4 frames):
    /// A+B (with <c>abDir</c>) at steps 0-1, then <c>button</c> (B, A, AH = A held 12 steps) with <c>dir</c> from step <c>at</c>.</summary>
    public static byte StepPad(string name, int step)
    {
        string[] part = name.Split('-');
        string button = part[2];
        int at = int.Parse(part[3]);
        byte dir = part[4] switch { "F" => Right, "U" => Up, "K" => Left, _ => 0 };
        byte abDir = part.Length > 5 ? part[5] switch { "F" => Right, "U" => Up, "UF" => (byte)(Up | Right), _ => (byte)0 } : (byte)0;
        byte p = step < 2 ? (byte)(A | B | abDir) : (byte)0;
        int hold = button == "AH" ? 12 : 2;
        if (button != "none" && step >= at && step < at + hold) p |= (byte)((button == "B" ? B : A) | dir);
        return p;
    }

    // E32.h: "step-<hold|loose>-<button>-<at>-<dir>[-<abDir>]", per logic step (router entry 09:B4C9 count / 12).
    private static void Steps(T358Machine m, StringBuilder log, string name)
    {
        bool loose = name.Split('-')[1] == "loose";   // "walk": holder, walks right for the last number of steps first
        T358Menus.ToMatch(m, 8, 12);
        for (int i = 0; i < 30; i++) m.RunFrame();
        int routes = 0;
        m.OnStep = mm => { if (mm.Cpu.PC == 0xB4C9 && mm.PrgBank(1) == 0x09) routes++; };
        int phase = 0, base0 = 0, lastStep = -1;
        bool wasLoose = false;
        for (int r = 0; r < 2400; r++)
        {
            if (Loose(m)) wasLoose = true;
            m.Poke(0x4F1, 0);
            byte p0 = 0;
            if (phase == 0) { p0 = B; if (r >= 1) phase = 1; }
            else if (phase == 1)
            {
                bool ready;
                if (!loose)
                {
                    ready = wasLoose && m.Ram[0x4D6] == 0 && (m.Ram[0x52A] & 0x80) != 0 && (m.Ram[0x459] & 0x7F) is 0x01 or 0x0B;
                    if (!ready && Loose(m) && Z(m, 12) == 0) Place(m, 0, X(m, 12), Y(m, 12));
                }
                else ready = r > 30 && (m.Ram[0x459] & 0x7F) == 1 && Loose(m) && Z(m, 12) == 0 && (m.Ram[0x465] & 0x7F) is 0x03 or 0x07 or 0x09;
                if (ready && routes % 12 == 0 && routes > 0)
                {
                    phase = 2; base0 = routes / 12;
                    if (loose) Place(m, 0, X(m, 12) - 4, Y(m, 12));
                    log.AppendLine($"ready r{r} ball mv={m.Ram[0x465]:X2}");
                }
            }
            int step = phase == 2 ? routes / 12 - base0 : -1;
            int walk = name.Contains("walk") ? int.Parse(name.Split('-')[^1]) : 0;
            if (phase == 2) { p0 = step < walk ? Right : StepPad(name, step - walk); if (step > 45 + walk) break; }
            m.Pads[0] = p0;
            m.RunFrame();
            int now = phase == 2 ? routes / 12 - base0 : -1;
            if (phase == 2 && now != lastStep)
            {
                lastStep = now;
                log.AppendLine($"s{now - 1} pad={p0:X2} mv0={m.Ram[0x459]:X2} st0={m.Ram[0x486]:X2} act0={m.Ram[0x479]:X2} ball={m.Ram[0x465]:X2} z={Z(m, 12)} pz={Z(m, 0)} own={m.Ram[0x4D6]:X2} 52A={m.Ram[0x52A]:X2}");
            }
        }
    }

    private static void Place(T358Machine m, int o, int x, int y)
    {
        m.Write((ushort)(0x78A0 + o), (byte)x); m.Write((ushort)(0x78C0 + o), (byte)(x >> 8));
        m.Write((ushort)(0x7900 + o), (byte)y); m.Write((ushort)(0x7920 + o), (byte)(y >> 8));
    }

    private static bool Loose(T358Machine m) => ((m.Ram[0x52A] | m.Ram[0x52B]) & 0x80) == 0;

    /// <summary>
    /// Kick-off shot (B), then a set-up phase (an object takes the loose ball: it is placed on it every frame; or object 0 waits
    /// for a loose ball), then the scenario script from frame k = 0. Logs every change of the watched state.
    /// </summary>
    private static void Run(T358Machine m, StringBuilder log, string name)
    {
        string[] part = name.Split('-');
        string kind = part[0];
        bool japan = kind is "volley" or "spinner";
        T358Menus.ToMatch(m, japan ? 0 : 8, 12);
        for (int i = 0; i < 30; i++) m.RunFrame();
        int me = kind == "spinner" ? 10 : 0;
        int holder = name.StartsWith("ballshot-ride") ? -1 : kind is "hold" or "holdrun" or "ballshot" or "dodge" ? 0 : kind is "knee" or "krut" or "drill" && !name.EndsWith("loose") ? 1 : -1;
        byte sk = kind switch { "hold" or "holdrun" => Convert.ToByte(part[2], 16), "ballshot" or "volley" => 0, _ => Convert.ToByte(part[1], 16) };
        byte wind = kind == "volley" ? (byte)(part[1][1] - '0') : (byte)0;
        int phase = 0, t0 = 0, rr = 0;
        bool wasLoose = false;
        // PC hooks (bank checked): the rule action after the T358 router hook, the $0740 store, the $6710 test, A03F (skill index Y).
        m.OnStep = mm =>
        {
            ushort pc = mm.Cpu.PC; int x = mm.Cpu.X;
            if (phase < 2 || x != me && x != 1) return;
            if (mm.PrgBank(1) == 0x09)
            {
                if (pc == 0xBD45) log.AppendLine($"    k{rr - t0} x{x} rule act={mm.Ram[0x479 + x]:X2} 1D={mm.Ram[0x1D]:X2} st={mm.Ram[0x486 + x]:X2} 52C={mm.Ram[0x52C]:X2} ch={mm.Ram[0x532 + x]:X2} 57={mm.Ram[0x57]:X2}");
                else if (pc == 0xB6BC && mm.Ram[0x21] != 0) log.AppendLine($"    k{rr - t0} x{x} B6BC 21={mm.Ram[0x21]:X2} st={mm.Ram[0x486 + x]:X2}");
                else if (pc == 0xB70F) log.AppendLine($"    k{rr - t0} x{x} fixed act={mm.Cpu.A:X2}");
                else if (pc == 0xBD7A) log.AppendLine($"    k{rr - t0} x{x} 6710->{mm.Cpu.A:X2}");
                else if (pc == 0xBDA1) log.AppendLine($"    k{rr - t0} x{x} 740:={mm.Cpu.A:X2} act={mm.Ram[0x479 + x]:X2}");
            }
            else if (mm.PrgBank(1) == 0x0D && pc == 0xA03F) log.AppendLine($"    k{rr - t0} x{x} A03F y={mm.Cpu.Y} mv={mm.Ram[0x459 + x]:X2} 740={mm.Ram[0x740 + x]:X2}");
        };
        byte Run(int k, byte dir) => k < 3 || k >= 6 ? dir : (byte)0;   // double tap, then hold: running
        Func<int, byte> script = kind switch
        {
            "hold" => k => k is >= 20 and < 22 ? (byte)(A | B) : (byte)0,
            "holdrun" => k => k < 30 ? Run(k, Right) : k < 32 ? (byte)(A | B | Right) : Right,
            "ballshot" when part[1] is "lift" => k => k is >= 20 and < 22 or >= 32 and < 34 ? (byte)(A | B) : k is >= 38 and < 40 ? (part[2] == "B" ? B : A) : (byte)0,
            "ballshot" when part[1] is "ride" => k =>
            {
                // Jump (A+B) next to the loose ball and be placed on it while airborne; after the landing: A+B, then B / A.
                if (k < 2) return (byte)(A | B);
                if (k < 40) { if ((m.Ram[0x486] & 0x80) != 0) Place(m, 0, X(m, 12), Y(m, 12)); return 0; }
                return k is >= 50 and < 52 ? (byte)(A | B) : k is >= 58 and < 60 ? (part[2] == "B" ? B : A) : (byte)0;
            },
            "ballshot" => k => k is >= 20 and < 22 ? (byte)(A | B) : k >= 20 + int.Parse(part[2]) && k < 22 + int.Parse(part[2]) ? (part[1] == "B" ? B : A) : (byte)0,
            // Running continues after the release; the double tap needs every direction released in between (FB5F).
            "dodge" => k => { int g = int.Parse(part[2][1..]); return k < 30 ? Run(k, Right) : k is >= 34 and < 37 || k >= 37 + g && k < 40 + g ? Up : (byte)0; },
            "volley" => k =>
            {
                bool stand = name.Contains("stand");
                byte dir = part[^1] switch { "L" => Left, "N" => 0, "U" => Up, _ => Right };
                if (!stand && k < 30) return Run(k, Right);
                int j = stand ? k : k - 30;
                if (j < 2) return (byte)(A | B | (stand ? 0 : Right));
                if (j is >= 8 and < 10) return (byte)(B | dir);
                return 0;
            },
            "spinner" => k => k is >= 0 and < 2 ? (byte)(Right | B) : k < 30 ? Right : (byte)0,
            _ => k => 0,
        };
        int frames = 600;
        string? last = null;
        for (int r = 0; r < frames; r++)
        {
            rr = r;
            if (Loose(m)) wasLoose = true;
            m.Poke(0x4F1 + me, sk);
            m.Poke(0x5FC, wind);
            if (name.EndsWith("ctx0") && phase == 2 && r - t0 is >= 18 and < 26) m.Poke(0x52A, 0);   // experiment: context 0 with the ball at the feet
            if (name.Contains("sadzhi")) m.Poke(0x532, 2);   // T358 Sadzhi = team id 0, roster 2 (09:$BDA5)
            byte p0 = 0, p1 = 0;
            if (phase == 0) { p0 = B; if (r >= 1) phase = 1; }
            else if (phase == 1)
            {
                bool ready;
                if (holder >= 0)
                {
                    ready = wasLoose && m.Ram[0x4D6] == holder && (m.Ram[0x52A + (holder & 1)] & 0x80) != 0 && (m.Ram[0x459] & 0x7F) is 0x01 or 0x0B;
                    if (!ready && Loose(m) && Z(m, 12) == 0) Place(m, holder, X(m, 12), Y(m, 12));
                }
                else ready = r > 30 && (m.Ram[0x459 + me] & 0x7F) == 1 && Loose(m) && (kind is "volley" or "spinner" || Z(m, 12) == 0);
                if (kind == "spinner" && r == 20) m.Write(0x7800, 0x0A);
                if (ready)
                {
                    phase = 2; t0 = r + 1;
                    if (holder == 1) Place(m, 0, X(m, 1) - 0x50, Y(m, 1));
                    if (name.EndsWith("loose")) Place(m, 0, X(m, 12) - 0x50, Y(m, 12) + 0x30);
                    if (name.StartsWith("ballshot-ride")) Place(m, 0, X(m, 12) - 4, Y(m, 12));
                    log.AppendLine($"ready r{r}");
                }
            }
            else if (kind is "knee" or "krut" or "drill")
            {
                // Approach styles: run (default), walk, stand (placed next to the carrier), land (jump, then B on the landing $02).
                string style = part.Length > 2 && part[2] is "walk" or "stand" or "land" ? part[2] : "run";
                int k = r - t0;
                int target = holder == 1 ? 1 : 12;
                int dx = X(m, target) - X(m, 0), dy = Y(m, target) - Y(m, 0);
                byte v = dy > 3 ? Down : dy < -3 ? Up : (byte)0;
                byte act = kind == "krut" ? (byte)(A | B) : B;
                if (phase == 2 && name.EndsWith("loose"))
                {
                    // Loose ball (context 0): run, then B with up held (rule 8 -> T358 $31 when on screen).
                    p0 = k < 20 ? Run(k, Right) : k < 23 ? (byte)(B | Up | Right) : Right;
                }
                else if (phase == 2)
                {
                    if (style == "stand") { if (k == 0) Place(m, 0, X(m, 1) - 0x14, Y(m, 1)); if (k >= 10) { phase = 3; t0 = r; } }
                    else
                    {
                        p0 = (byte)((style == "walk" ? Right : Run(k, Right)) | (k >= 6 ? v : 0));
                        bool runner = part.Length > 2 && part[2] == "run";
                        if (k > 10 && Math.Abs(dx) < (style == "land" ? 0x48 : kind == "krut" ? 0x28 : 0x30) && (!runner || Loose(m) || Math.Abs(dx) < 0x14)) { phase = style == "land" ? 4 : 3; t0 = r; }
                    }
                }
                else if (phase == 3) { int j = r - t0; p0 = j < 2 ? (byte)(act | (style == "stand" ? 0 : Right)) : kind == "drill" ? Right : (byte)0; }
                else if (phase == 4) { int j = r - t0; p0 = j < 2 ? (byte)(A | B | Right) : (byte)0; if (j > 4 && (m.Ram[0x459] & 0x7F) == 0x02) { phase = 3; t0 = r; } }
                if (name.EndsWith("dribble")) p1 = Left;
                if (name.EndsWith("-run")) p1 = Run(k, Left);
            }
            else p0 = script(r - t0);
            m.Pads[0] = p0; m.Pads[1] = p1;
            m.RunFrame();
            string key = $"{m.Ram[0x4D6]:X2}{m.Ram[0x52A]:X2}{m.Ram[0x52B]:X2}{m.Ram[0x785]:X2}{m.Wram[0x1800]:X2}" +
                         string.Concat(new[] { me, 1 }.Select(o => $"{m.Ram[0x459 + o]:X2}{m.Ram[0x486 + o]:X2}{m.Ram[0x479 + o]:X2}{m.Ram[0x740 + o]:X2}"));
            if (key == last || phase < 2) continue;
            last = key;
            log.AppendLine($"k{r - t0} pad={p0:X2}/{p1:X2} " + Common(m));
            log.AppendLine("  " + Obj(m, me));
            if (me != 1) log.AppendLine("  " + Obj(m, 1));
            if (r - t0 > 200 && phase >= 2) break;
        }
    }
}
