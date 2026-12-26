using System.Text;
using Kunio.Nes.Oracle.T358;

namespace Kunio.Research.T358Sprites;

/// <summary>
/// E18.a: reference captures of every non-game screen of the hack. Scripted runs of <see cref="T358Machine"/> from power-on;
/// each <see cref="Tour.Shot"/> writes <c>&lt;run&gt;-&lt;nn&gt;-&lt;screen&gt;-&lt;label&gt;.png</c> (256 × 240) and a <c>.txt</c> with the screen
/// id, the cursor bytes, the objects ($7A00 table), the OAM, the palette rows and the background cells.
/// </summary>
public static class Screens
{
    public const byte A = 1, B = 2, Select = 4, Start = 8, Up = 0x10, Down = 0x20, Left = 0x40, Right = 0x80;

    public static void Run(byte[] rom, string outDir, string? only)
    {
        Directory.CreateDirectory(outDir);
        var runs = new (string Name, Action<Tour> Script)[]
        {
            ("menus", Menus),
            ("locker", Locker),
            ("match", Match),
            ("results", Results),
            ("pk", PenaltyTournament),
        };
        foreach (var (name, script) in runs)
        {
            if (only == null ? name == "results" : only != name) continue;
            var t = new Tour(rom, outDir, name);
            try { script(t); }
            catch (InvalidOperationException e) { Console.WriteLine($"{name}: stopped: {e.Message}"); t.Shot("stopped"); }
            Console.WriteLine($"{name}: {t.Count} shots, frame {t.M.Frames}");
        }
    }

    /// <summary>Title, main menu rows, team select lists, settings rows, the presentation animation.</summary>
    private static void Menus(Tour t)
    {
        t.Idle(200); t.Shot("logo");
        t.Idle(140); t.Shot("title");
        for (int i = 0; i < 12 && t.Screen != 0x0281; i++)
        {
            int s = t.Screen;
            t.Press(Start); t.Frames(24);
            if (t.Screen != s) { t.Idle(40); t.Shot("next"); }
        }
        t.WaitScreen(0x0281, 600); t.Idle(60); t.Shot("row1");
        // 02/81: A confirms the row ($05C9) and goes to the next; Right / Left change its value.
        for (int row = 1; row <= 8 && t.Screen == 0x0281; row++)
        {
            t.Press(Right); t.Shot($"row{t.M.Ram[0x5C9]}-right");
            t.Press(Left); t.Shot($"row{t.M.Ram[0x5C9]}-left");
            t.Press(A, 0, 0x0285); if (t.Screen == 0x0281) t.Shot($"row{t.M.Ram[0x5C9]}");
        }
        t.WaitScreen(0x0285, 600);
        t.Idle(60); t.Shot("start");
        for (int i = 1; i <= 3; i++) { t.Press(Down); t.Shot($"p0-down{i}"); }
        for (int i = 1; i <= 2; i++) { t.Press(Down, 1); t.Shot($"p1-down{i}"); }
        for (int i = 0; i < 3; i++) t.Press(Up);
        for (int i = 0; i < 2; i++) t.Press(Up, 1);
        int step = 0;
        while (t.Screen == 0x0285 && step++ < 12) { t.Press(A, 2); t.Shot($"a{step}"); }
        t.WaitScreen(0x0286, 600); t.Idle(60); t.Shot("start");
        for (int i = 1; i <= 9; i++) { t.Press(Down); t.Shot($"down{i}"); }
        for (int i = 0; i < 9; i++) t.Press(Up);
        t.PressUntilScreen(A, 0, 0x0283, 20);
        for (int k = 0; k < 20; k++) { t.Idle(30); t.Shot($"t{(k + 1) * 30:D3}"); }
    }

    /// <summary>The locker room (02/84) and every row it opens. Cursor $05CA: left column 0 tactics, 1 players, 2 play; right column
    /// 3 weather, 4 information, 5 characteristics, 6 music (Down cycles a column, Right switches columns).</summary>
    private static void Locker(Tour t)
    {
        ToLocker(t);
        t.Shot("start");
        for (int i = 1; i <= 3; i++) { t.Press(Down); t.Shot($"down{i}"); }
        t.Press(Right); t.Shot("right");
        for (int i = 1; i <= 4; i++) { t.Press(Down); t.Shot($"right-down{i}"); }
        foreach (int row in new[] { 0, 1, 3, 4, 5, 6 })
        {
            Goto(t, row);
            t.Press(A); t.Idle(30);
            t.Shot($"row{row}");
            for (int i = 1; i <= 3; i++) { t.Press(Down); t.Shot($"row{row}-down{i}"); }
            t.Press(Right); t.Shot($"row{row}-right");
            // Walk on with A (a shot per step) until the locker room is back; then B as the fallback.
            for (int i = 1; i <= 10 && !(t.Screen == 0x0284 && t.M.Ram[0x5C9] == 1); i++) { t.Press(A); t.Idle(20); t.Shot($"row{row}-a{i}"); }
            for (int i = 0; i < 6 && !(t.Screen == 0x0284 && t.M.Ram[0x5C9] == 1); i++) { t.Press(B); t.Idle(20); }
            t.Idle(30);
            t.Shot($"row{row}-back");
            if (t.Screen != 0x0284) return;
        }
        // The second captain's turn: the first one confirms "play".
        Goto(t, 2);
        t.Press(A); t.Idle(30); t.Shot("p1-turn");
        t.Press(Down, 1); t.Shot("p1-down");
    }

    private static void Goto(Tour t, int row)
    {
        for (int i = 0; i < 12 && t.M.Ram[0x5CA] != row; i++)
            t.Press((t.M.Ram[0x5CA] < 3) == (row < 3) ? Down : Right);
        if (t.M.Ram[0x5CA] != row) throw new InvalidOperationException($"cursor {t.M.Ram[0x5CA]} instead of {row}");
    }

    /// <summary>A minibattle with overtime and penalties (defaults), every half cut to 0:02 by poking the clock: the screens
    /// between halves (00/08, 02/84), the end (00/0A, 00/0C) and the penalty series ($57 bit 5), until the main menu.</summary>
    private static void Match(Tour t)
    {
        ToLocker(t);
        Play(t, "m", 60000, tie: true);
    }

    // Optional short path to the post-match cue. The normal tour forces a draw instead.
    private static void Results(Tour t)
    {
        ToLocker(t);
        Play(t, "r", 10000, win: true);
    }

    /// <summary>Runs the match flow: field screens 00/01-00/05 are skipped (one shot each), every other new screen is shot;
    /// the locker room is left with Start of both; the clock is poked to 0:02 at every half's start.</summary>
    private static void Play(Tour t, string tag, long limit, bool tie = false, bool win = false)
    {
        int last = -1, half = -1, kicks = 0;
        var seen = new HashSet<int>();
        while (t.M.Frames < limit && t.Screen != 0x0281)
        {
            int screen = t.Screen;
            bool field = t.M.Ram[0x58] == 0 && t.M.Ram[0x59] is >= 1 and <= 6;
            bool series = (t.M.Ram[0x57] & 0x20) != 0;
            if (screen != last)
            {
                last = screen;
                if (!field || seen.Add(screen) || series && kicks < 12) { t.Idle(field ? 10 : 40); t.Shot($"{tag}{t.M.Ram[0x559]}{(series ? "-pk" : "")}"); if (series) kicks++; }
                continue;
            }
            if (screen == 0x0284) { t.Press(Start, 2); t.Frames(24); continue; }
            if (series && kicks >= 8) break;
            if (!series && field && t.M.Ram[0x559] != half && screen == 0x0002) { half = t.M.Ram[0x559]; t.Clock(2); }
            if (tie && field) { t.M.Poke(0x52E, 0); t.M.Poke(0x52F, 0); }   // the score (T358-MATCH.md "HUD" inputs): forces a draw
            if (win && field) { t.M.Poke(0x52E, 1); t.M.Poke(0x52F, 0); }
            if (win && screen == 0x000A) { t.Idle(1200); break; }
            if ((!field || screen == 0x0001) && t.M.Frames % 120 == 0) { t.Press(A, 2); continue; }
            t.Frames(1);
        }
        t.Shot($"{tag}-end");
    }

    /// <summary>The penalty tournament mode ($005E = 1): its screens up to the first kick.</summary>
    private static void PenaltyTournament(Tour t)
    {
        t.Frames(340);
        for (int i = 0; i < 12 && t.Screen != 0x0281; i++) { t.Press(Start); t.Frames(24); }
        t.WaitScreen(0x0281, 600); t.Idle(60);
        t.Press(A); t.Press(A);                                       // rows 1, 2 (players per team) as they are
        t.Press(Right); t.Shot("mode1");                              // row 3: $005E = 1, PK tournament
        t.PressUntilScreen(A, 0, 0x0285, 20);
        t.PressUntilScreen(A, 2, 0x0286, 20);
        t.Idle(60); t.Shot("settings");
        Play(t, "k", 20000);
    }

    private static void ToLocker(Tour t)
    {
        t.Frames(340);
        for (int i = 0; i < 12 && t.Screen != 0x0281; i++) { t.Press(Start); t.Frames(24); }
        t.WaitScreen(0x0281, 600); t.Idle(60);
        t.PressUntilScreen(A, 0, 0x0285, 20);
        t.PressUntilScreen(A, 2, 0x0286, 20);
        t.PressUntilScreen(A, 0, 0x0283, 20);
        t.PressUntilScreen(A, 2, 0x0284, 30);
        t.Idle(60);
    }

    public sealed class Tour
    {
        private readonly string _dir, _run;
        public T358Machine M { get; }
        public int Count { get; private set; }
        public int Screen => M.Ram[0x58] << 8 | M.Ram[0x59];
        private readonly bool _traceMusic = Environment.GetEnvironmentVariable("KUNIO_T358_MENU_CUES") == "1";
        private int _lastCue = -1;

        private void RunFrame()
        {
            M.RunFrame();
            if (!_traceMusic) return;
            byte tune = M.Read(0x6000); // E14.h.5, the T358 driver moved its state from $0700 to $6000.
            int cue = Screen << 8 | tune;
            if (_lastCue == cue) return;
            _lastCue = cue;
            Console.WriteLine($"{_run} {M.Frames} screen={Screen:X4} tune={tune:X2}");
        }

        public Tour(byte[] rom, string dir, string run)
        {
            M = new T358Machine(rom) { PlanarSprites = true, LatchedOuter = true };
            _dir = Path.Combine(dir, run);
            Directory.CreateDirectory(_dir);
            foreach (string old in Directory.GetFiles(_dir, run + "-*.*"))                // this run's own shots from an earlier run
                if (old.EndsWith(".png") || old.EndsWith(".txt")) File.Delete(old);
            _run = run;
        }

        public void Frames(int n, bool keep = false)
        {
            for (int i = 0; i < n; i++)
            {
                RunFrame();
                if (!keep) M.Pads[0] = M.Pads[1] = 0;
            }
            M.Pads[0] = M.Pads[1] = 0;
        }

        public void Idle(int n) => Frames(n);

        /// <summary>Holds the buttons 6 frames on the port (0, 1, or 2 = both), then 30 frames released.</summary>
        public void Press(byte pad, int port = 0, int stopAt = -1)
        {
            for (int i = 0; i < 6 && Screen != stopAt; i++)
            {
                M.Pads[0] = (byte)(port != 1 ? pad : 0);
                M.Pads[1] = (byte)(port != 0 ? pad : 0);
                RunFrame();
            }
            M.Pads[0] = M.Pads[1] = 0;
            Frames(30);
        }

        public void WaitScreen(int screen, int limit)
        {
            for (int i = 0; i < limit && Screen != screen; i++) Frames(1);
            if (Screen != screen) throw new InvalidOperationException($"no {screen:X4} (at {Screen:X4}, frame {M.Frames})");
        }

        public void UntilScreenChanges(int limit)
        {
            int s = Screen;
            for (int i = 0; i < limit && Screen == s; i++) Frames(1);
        }

        public void PressUntilScreen(byte pad, int port, int screen, int presses)
        {
            for (int i = 0; i < presses && Screen != screen; i++) { Press(pad, port, screen); Frames(24); }
            if (Screen != screen) throw new InvalidOperationException($"no {screen:X4} after {presses} presses (at {Screen:X4}, frame {M.Frames})");
        }

        /// <summary>Sets the match clock $05BE-$05C1 to the given seconds (as <c>MatchStarter.SetClock</c>).</summary>
        public void Clock(int seconds)
        {
            M.Poke(0x5BE, 0);
            M.Poke(0x5BF, (byte)(seconds % 10));
            M.Poke(0x5C0, (byte)(seconds % 60 / 10));
            M.Poke(0x5C1, (byte)(seconds / 60));
        }

        private static int Drawn(byte[] frame)
        {
            byte backdrop = frame[0];
            int n = 0;
            foreach (byte v in frame) if (v != backdrop) n++;
            return n;
        }

        public void Shot(string label)
        {
            string name = Path.Combine(_dir, $"{_run}-{Count:D2}-{Screen:X4}-{label}");
            Count++;
            // Cursors blink (02/84: off one frame in four): keep the fullest of four frames (most pixels off the backdrop).
            byte[] best = (byte[])M.FrameRaw.Clone();
            int bestCount = Drawn(best);
            for (int i = 0; i < 3; i++)
            {
                Frames(1);
                int c = Drawn(M.FrameRaw);
                if (c > bestCount) { bestCount = c; best = (byte[])M.FrameRaw.Clone(); }
            }
            Png.SaveRaw(best, 256, 240, M.Colours, name + ".png");
            var s = new StringBuilder();
            s.AppendLine($"frame {M.Frames} screen {M.Ram[0x58]:X2}/{M.Ram[0x59]:X2} $05C9 {M.Ram[0x5C9]:X2} $05CA {M.Ram[0x5CA]:X2} $57 {M.Ram[0x57]:X2} $5E-61 {M.Ram[0x5E]:X2} {M.Ram[0x5F]:X2} {M.Ram[0x60]:X2} {M.Ram[0x61]:X2} half {M.Ram[0x559]:X2} clock {M.Ram[0x5C1]}:{M.Ram[0x5C0]}{M.Ram[0x5BF]}");
            var w = M.Wram;
            for (int o = 0; o < 32; o++)
                if (w[0x1A40 + o] != 0 || w[0x1A00 + o] != 0)
                    s.AppendLine($"obj {o,2}: type {w[0x1A00 + o]:X2} frame {w[0x1A20 + o]:X2} on {w[0x1A40 + o]:X2}");
            var oam = M.Oam;
            for (int i = 0; i + 3 < oam.Length; i += 4)
                if (oam[i] < 0xEF && (oam[i] | oam[i + 1] | oam[i + 2] | oam[i + 3]) != 0)
                    s.AppendLine($"oam {i / 4,3}: x {oam[i + 3],3} y {oam[i] + 1,3} tile {oam[i + 1]:X2} attr {oam[i + 2]:X2}");
            var pal = M.Palette;
            for (int row = 0; row < pal.Length / 16; row++)
            {
                s.Append($"pal {row:X2}:");
                for (int i = 0; i < 16; i++) s.Append($" {pal[row * 16 + i]:X2}");
                s.AppendLine();
            }
            for (int r = 0; r < 30; r++)
                s.AppendLine($"bg {r:D2}: " + string.Join(" ", M.BackgroundChr.Skip(r * 32).Take(32).Select(c => (c / 16).ToString("X5"))));
            File.WriteAllText(name + ".txt", s.ToString());
        }
    }
}
