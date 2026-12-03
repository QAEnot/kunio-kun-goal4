using System.Collections.Generic;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Input;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;

namespace Kunio.Client.Debug;

/// <summary>
/// E14.g smoke (<c>--smoke-flow</c>): drives the new menus through a whole game with synthetic presses, as a player would: the main menu
/// (1 against CPU), team select, settings, weather, the versus screen, the locker room before each half (В игру), the match (random pads,
/// <see cref="AutoPads"/>), the results. It lives on the scene tree's root, so it survives the scene changes; it prints the screens it saw
/// and quits with 0 when the results screen shows, 1 on a timeout.
/// </summary>
public partial class FlowPilot : Node
{
    private const int Every = 8;                                                // Godot frames between presses
    private const double TimeoutSeconds = 900;                                  // real time

    private readonly List<string> _seen = new();
    private readonly byte[] _pads = new byte[PadBindings.Pads];
    private ulong _start;
    private long _frame;
    private int _press;

    public override void _Ready() => _start = Time.GetTicksMsec();

    public override void _Process(double delta)
    {
        Node? scene = GetTree().CurrentScene;
        if (scene == null) return;
        string name = scene.Name;
        if (_seen.Count == 0 || _seen[^1] != name) { _seen.Add(name); _press = 0; GD.Print($"KUNIO FLOW screen {name}"); }
        int rooms = 0;
        for (int i = 1; i < _seen.Count; i++) if (_seen[i] == "LockerRoom" && _seen[i - 1] != "LockerRoom") rooms++;
        if (rooms > 8)
        {
            GD.PrintErr($"KUNIO SMOKE FLOW FAILED: {rooms} locker rooms (a loop); screens {string.Join(" > ", _seen)}");
            GetTree().Quit(1);
            return;
        }
        if ((Time.GetTicksMsec() - _start) / 1000.0 > TimeoutSeconds)
        {
            GD.PrintErr($"KUNIO SMOKE FLOW FAILED: timeout; screens {string.Join(" > ", _seen)}");
            GetTree().Quit(1);
            return;
        }
        if (scene is ResultsView results)
        {
            var screen = (ResultsScreen)results.Screen;
            (Game.Core.Flow.MatchConfig config, int[] goals, int winner) = ResultsView.Last!.Value;
            bool flow = _seen.Contains("MainMenu") && _seen.Contains("TeamSelect") && _seen.Contains("Weather") && _seen.Contains("LockerRoom") && _seen.Contains("MatchRunner");
            int lockers = 0;
            for (int i = 1; i < _seen.Count; i++) if (_seen[i] == "LockerRoom" && _seen[i - 1] != "LockerRoom") lockers++;
            bool ok = flow && lockers >= 2 && screen.Winner == winner;
            if (System.Environment.GetEnvironmentVariable("KUNIO_SCREENSHOTS") is { } shots)
            {
                System.IO.Directory.CreateDirectory(shots);
                results.Redraw();
                results.SavePng(System.IO.Path.Combine(shots, "e14g-results.png"));
            }
            GD.Print($"KUNIO SMOKE FLOW {(ok ? "ok" : "FAILED")}: {goals[0]}-{goals[1]}, winner {winner + 1}, locker rooms {lockers}; screens {string.Join(" > ", _seen)}");
            GetTree().Quit(ok ? 0 : 1);
            return;
        }
        if (scene is not UiScreenView view || ++_frame % Every != 0) return;
        if (view is TeamSelectView && view.Screen is TeamSelectScreen { Autoban: false } select && Teams() is { } teams && TeamSelectView.Series is { } series)
        {
            // KUNIO_FLOW_TEAMS="a,b": pick these teams (T358 ids) for sides 0 and 1 (E16.c screenshots), then start.
            int side = series.Pick(0) < 0 ? 0 : series.Pick(1) < 0 ? 1 : -1;
            Press(view, side < 0 ? PadBits.Start : select.Under(side) != teams[side] ? PadBits.Down : PadBits.A);
            return;
        }
        // The press of this screen: the locker room B (the cursor on В игру) then A; elsewhere A then Start (team select picks with A,
        // the settings advance with A and end with Start).
        byte bits = view is LockerRoomView ? (_press % 2 == 0 ? PadBits.B : PadBits.A)
            : view is TacticsView or ForecastView or MusicView ? PadBits.B
            : _press % 2 == 0 ? PadBits.A : PadBits.Start;
        _press++;
        Press(view, bits);
    }

    private void Press(UiScreenView view, byte bits)
    {
        _pads[0] = bits;
        view.Screen.Update(_pads);
        _pads[0] = 0;
        view.Screen.Update(_pads);
    }

    private static int[]? Teams() =>
        System.Environment.GetEnvironmentVariable("KUNIO_FLOW_TEAMS") is { } v && v.Split(',') is { Length: 2 } p
            && int.TryParse(p[0], out int a) && int.TryParse(p[1], out int b) ? new[] { a, b } : null;
}
