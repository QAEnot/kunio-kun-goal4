using System;
using System.Collections.Generic;

namespace Kunio.Game.Core
{
    /// <summary>
    /// E3.3.f: the RAM at the first match step ($58 = $59 = 0 at 07:C478) for menu options, built by running the native
    /// path (E3.3.e.1) from power-on with a menu route generated from the options — the profile of E3.3.e.2:
    /// <list type="bullet">
    /// <item>power-on RAM all zeros (the AllZeros power-on state of the reference captures; only 35 untouched zero-page
    /// bytes keep it, and the match does not read them);</item>
    /// <item>the RNG state $45/$46 after power-on (07:FE0B) is <see cref="ClassicMatchOptions.Seed"/>; the ROM ORs $25 into
    /// both bytes, so other values are rejected;</item>
    /// <item>the route: Start on the title, then the menus as in research/mesen/start_scenarios.lua (one press per two
    /// steps); the presentation leaves are skipped (<see cref="ClassicHeadlessHost"/>), so the scratch/sprite bytes they
    /// write differ from the original (E3.3.e.2: not read by the match).</item>
    /// </list>
    /// Supported: menu family $80 (menu 1 entry 0: mode $81, one player, team 0 = 0, team 1 one of the twelve teams of
    /// 05:89F9, environment chosen by the ROM) and families $40/$20 (entries 1/2: difficulty bits 0..2, players as the
    /// side choice gives them, both teams from 05:8CFE, the environment from the options menu or as it stands).
    /// </summary>
    public static class ClassicStartBuilder
    {
        private const int StepLimit = 20000;

        private sealed class Action
        {
            public int Screen, Sub, State;
            public byte Pad1, Pad2;
            public Func<byte[], bool>? Till;
            /// <summary>Pads from the RAM, or null when the action is finished (then the next action is looked at).</summary>
            public Func<byte[], (byte, byte)?>? Dynamic;
        }

        public static byte[] Build(ClassicPrgRom rom, ClassicMatchOptions options)
        {
            if (rom is null) throw new ArgumentNullException(nameof(rom));
            if (options is null) throw new ArgumentNullException(nameof(options));
            if ((options.Seed & 0x2525) != 0x2525)
                throw new NotSupportedException($"RNG state ${options.Seed:X4} after power-on is not reachable: 07:FDFF..FE04 sets bits $25 of both bytes.");
            var route = Route(rom, options);
            byte[] ram = new byte[ClassicMatch.StateSize];
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            ClassicPowerOn.Run(ram, rom);
            cpu.RandomLow = (byte)options.Seed;
            cpu.RandomHigh = (byte)(options.Seed >> 8);
            var host = new ClassicHeadlessHost();
            bool pressed = false;
            int index = 0;
            for (int step = 0; !(cpu.Screen == 0 && cpu.Subscreen == 0); step++)
            {
                if (step >= StepLimit)
                    throw new NotSupportedException($"The menu route for these options did not reach the match in {StepLimit} steps (stuck at screen {cpu.Screen:X2}/{cpu.Subscreen:X2} state {menu.State}, cursor {menu.Cursor:X2}, team {menu.Team}, $5B {cpu.NextSubscreen:X2}, $57 {cpu.Mode:X2}, action {index}).");
                host.Pads[0] = host.Pads[1] = 0;
                if (pressed) pressed = false;
                else
                {
                    while (index < route.Count)
                    {
                        Action a = route[index];
                        if (a.Till != null && a.Till(ram)) { index++; continue; }
                        bool match = (a.Screen < 0 || cpu.Screen == a.Screen) && (a.Sub < 0 || (cpu.Subscreen & 0x7F) == a.Sub) && (a.State < 0 || menu.State == a.State);
                        if (!match) break;
                        byte p1 = a.Pad1, p2 = a.Pad2;
                        if (a.Dynamic != null)
                        {
                            var pads = a.Dynamic(ram);
                            if (pads is null) { index++; continue; }
                            (p1, p2) = pads.Value;
                            if (p1 == 0 && p2 == 0) break;                      // waiting: no press, no release step
                        }
                        else if (a.Till == null) index++;
                        host.Pads[0] = p1;
                        host.Pads[1] = p2;
                        pressed = true;
                        break;
                    }
                }
                ClassicMatchStep.Run(ram, rom, host);
            }
            Check(rom, ram, options);
            return ram;
        }

        private const byte A = 0x80, Start = 0x10, Down = 0x04, Right = 0x01;

        private static List<Action> Route(ClassicPrgRom rom, ClassicMatchOptions o)
        {
            int family = o.Mode & 0xF0;
            var r = new List<Action>();
            void Press(int screen, int sub, int state, byte p1, byte p2 = 0, Func<byte[], bool>? till = null) =>
                r.Add(new Action { Screen = screen, Sub = sub, State = state, Pad1 = p1, Pad2 = p2, Till = till });
            // Moves a cursor until done(ram): right four times, then down, and again (a grid is at most 4 wide); the
            // first presses are those of the recorded routes.
            void Seek(int screen, int sub, int state, bool pad2, Func<byte[], bool> done, string what)
            {
                int presses = 0;
                r.Add(new Action
                {
                    Screen = screen, Sub = sub, State = state,
                    Dynamic = ram =>
                    {
                        if (done(ram)) return null;
                        if (presses >= 40) throw new NotSupportedException($"The menu cursor cannot reach {what}.");
                        byte pad = presses++ % 5 == 4 ? Down : Right;
                        return pad2 ? ((byte)0, pad) : (pad, (byte)0);
                    },
                });
            }
            Func<byte[], bool> Limited(Func<byte[], bool> done, string what)
            {
                int presses = 0;
                return ram =>
                {
                    if (done(ram)) return true;
                    if (++presses > 32) throw new NotSupportedException($"The menu cursor cannot reach {what}.");
                    return false;
                };
            }

            Press(1, -1, -1, Start, 0, ram => ClassicImage.From(ram).Screen == 2);                // title: Start until the menus
            if (family == 0x80)
            {
                if (o.Mode != 0x81) throw new NotSupportedException("Menu family $80 has mode $81 only (05:860C/8673; state 3 is skipped).");
                if (o.HumanCount != 1) throw new NotSupportedException("Menu family $80 is supported with one player.");
                if (o.Team0 != 0) throw new NotSupportedException("Menu family $80 plays team 0 (05:8731 sets $052C = 0).");
                if (o.Environment != null) throw new NotSupportedException("Menu family $80 takes its environment from the ROM (05:BB47 → B9C4).");
                if (!MenuTwoTeam(rom, o.Team1)) throw new NotSupportedException($"Team {o.Team1} is not in the team choice 05:89F9.");
                Press(2, 1, 1, A);                                              // menu 1: entry 0
                Press(2, 1, 2, A);                                              // side: as it stands; → password
                Press(2, 1, 4, Start);                                          // 86AA → sub E → sub 2
                Seek(2, 2, 1, false, ram => (Bank05(rom, 0x89F9 + 2 * MenuTwoCursor(rom, ram)) & 0x0F) == o.Team1, $"team {o.Team1}");
                Press(2, 2, 1, A);
                Press(2, 3, 1, Start);                                          // match-up screen
                Press(2, 4, 1, A, 0, ram => ClassicImage.From(ram).Screen == 0);                  // confirmation menu
                return r;
            }
            if (family != 0x40 && family != 0x20) throw new NotSupportedException($"Menu family ${family:X2} has no route (menu 1 entry 3 is not reachable with the pad).");
            int entry = family == 0x40 ? 1 : 2;
            // 05:863A/868F: the side choices of entry 1 give 2..4 players (05:865B[4..7] → 05:8698), of entry 2 1..2.
            if (family == 0x40 ? o.HumanCount < 2 : o.HumanCount > 2)
                throw new NotSupportedException($"Menu family ${family:X2} has no side choice for {o.HumanCount} players (05:865B, 8698).");
            int difficulty = o.Mode & 0x07;
            if (difficulty > 2) throw new NotSupportedException("Menu 1 state 3 sets difficulty bits 0..2 only (05:86A0).");
            if (!SelectTeam(rom, o.Team0) || !SelectTeam(rom, o.Team1)) throw new NotSupportedException("Both teams must be in the team choice 05:8CFE.");
            Press(2, 1, 1, Down, 0, Limited(ram => new ClassicMenuState(ram).Cursor == entry, $"menu 1 entry {entry}"));   // 05:85AA: 0 → 1 → 2
            Press(2, 1, 1, A);
            Seek(2, 1, 2, false, ram => new ClassicMenuState(ram).Cursor < 0x80 && ClassicImage.From(ram).PadCount == o.HumanCount, $"{o.HumanCount} players");
            Press(2, 1, 2, A);
            Seek(2, 1, 3, false, ram => new ClassicMenuState(ram).Cursor == difficulty, $"difficulty {difficulty}");
            Press(2, 1, 3, A);                                                  // 86AA → sub 5
            bool onePad = family == 0x20 && o.HumanCount == 1;                  // 05:8B80
            Func<byte[], int, int, bool> team = (ram, c, t) => Bank05(rom, 0x8CFE + (new ClassicMenuState(ram).CursorAt(c) & 0x0F)) == t;
            Seek(2, 5, 1, false, ram => team(ram, 0, o.Team0), $"team {o.Team0}");
            if (onePad)
            {
                Press(2, 5, 1, A);
                Seek(2, 5, 1, false, ram => team(ram, 1, o.Team1), $"team {o.Team1}");
                Press(2, 5, 1, A);
            }
            else
            {
                Seek(2, 5, 1, true, ram => team(ram, 1, o.Team1), $"team {o.Team1}");
                Press(2, 5, 1, A, A);
            }
            Options(r, rom, o.Environment, Limited);                            // menu 6
            if (family == 0x40)
            {
                Press(2, 3, 1, Start);
                Press(2, 4, 1, A, o.HumanCount >= 2 ? A : (byte)0, ram => ClassicImage.From(ram).Screen == 0);
            }
            return r;
        }

        // Menu 6 (05:9357): on rows 2..9 move the cursor right until the row has its value; then down while a later row
        // still differs from its value (as 05:955D reads it), else Start (97C3). Without an environment: Start at once.
        private static void Options(List<Action> r, ClassicPrgRom rom, ClassicMatchEnvironment? e, Func<Func<byte[], bool>, string, Func<byte[], bool>> limited)
        {
            if (e == null) { r.Add(new Action { Screen = 2, Sub = 6, State = 2, Pad1 = Start }); return; }
            int[] target = new int[10];
            target[2] = e.Field; target[3] = e.Ground; target[4] = Array.IndexOf(new[] { 0x00, 0x10, 0x40, 0x50 }, e.Wetness);
            target[5] = e.Rain; target[6] = e.Wind; target[7] = e.Direction; target[8] = e.Lightning; target[9] = e.Tornado;
            int presses = 0;
            bool started = false;
            r.Add(new Action
            {
                Screen = 2, Sub = 6, State = -1,
                Till = _ => started,                                            // done once Start was pressed (sub 6 is left)
                Dynamic = ram =>
                {
                    var menu = new ClassicMenuState(ram);
                    int row = menu.State;
                    if (row < 2) return (0, 0);                                 // fade-in
                    if (++presses > 64) throw new NotSupportedException("The options menu cannot reach the requested environment.");
                    if (menu.Cursor != target[row]) return (Right, 0);
                    for (int next = row + 1; next <= 9; next++)
                        if (RowValue(rom, ram, next) != target[next]) return (Down, 0);
                    started = true;
                    return (Start, 0);
                },
            });
        }

        // 05:955D: the cursor value a row loads from the option bytes.
        private static int RowValue(ClassicPrgRom rom, byte[] ram, int row)
        {
            var cpu = ClassicImage.From(ram);
            return row switch
            {
                2 => cpu.Continent & 0x03,
                3 => cpu.Surface & 0x0F,
                4 => ClassicHalfTimeMenu.Read(ram, rom, 0x959F + (cpu.Surface >> 4)),
                5 => cpu.WeatherOptions & 0x0F,
                6 => cpu.WeatherOptions >> 4,
                7 => cpu.WeatherDirection & 0x03,
                8 => (cpu.WeatherDirection & 0x0C) >> 2,
                _ => (cpu.WeatherDirection & 0x30) >> 4,
            };
        }

        // The cursor of menu 2; on the first step of its state 1 it is still off ($FF) and 05:882F will set it from $052D.
        private static int MenuTwoCursor(ClassicPrgRom rom, byte[] ram)
        {
            var cpu = ClassicImage.From(ram);
            var menu = new ClassicMenuState(ram);
            if (menu.Cursor < 0x80) return menu.Cursor;
            for (int i = 0; i < 12; i++) if ((Bank05(rom, 0x89F9 + 2 * i) & 0x0F) == (cpu.Team(1).Identity & 0x0F)) return i;
            return 0;
        }

        private static bool MenuTwoTeam(ClassicPrgRom rom, int team)
        {
            for (int i = 0; i < 12; i++) if ((Bank05(rom, 0x89F9 + 2 * i) & 0x0F) == team) return true;
            return false;
        }

        private static bool SelectTeam(ClassicPrgRom rom, int team)
        {
            for (int i = 0; i < 12; i++) if (Bank05(rom, 0x8CFE + i) == team) return true;
            return false;
        }

        // The route must have produced the requested options; anything else is an unsupported combination.
        private static void Check(ClassicPrgRom rom, byte[] ram, ClassicMatchOptions o)
        {
            var cpu = ClassicImage.From(ram);
            var wrong = new List<string>();
            if ((cpu.Team(0).Identity & 0x0F) != o.Team0) wrong.Add("team 0");
            if ((cpu.Team(1).Identity & 0x0F) != o.Team1) wrong.Add("team 1");
            if ((cpu.Mode & 0xF7) != o.Mode) wrong.Add("mode");
            if (cpu.PadCount != o.HumanCount) wrong.Add("players");
            if (o.Environment is ClassicMatchEnvironment e)
            {
                if ((cpu.Continent & 3) != e.Field || (cpu.Surface & 3) != e.Ground || (cpu.WeatherOptions & 0x0F) != e.Rain ||
                    (cpu.WeatherOptions >> 4) != e.Wind || (cpu.WeatherDirection & 3) != e.Direction || ((cpu.WeatherDirection >> 2) & 3) != e.Lightning || ((cpu.WeatherDirection >> 4) & 3) != e.Tornado)
                    wrong.Add("environment");
            }
            if (wrong.Count > 0) throw new NotSupportedException("The menu route did not produce the requested " + string.Join(", ", wrong) + ".");
        }

        private static byte Bank05(ClassicPrgRom rom, int address) => rom.ReadByte(ClassicRomAddress.Source(5, (ushort)address));
    }
}
