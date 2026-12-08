using System;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shows <see cref="WeatherScreen"/> (E14.e) for the config of the match settings; Start starts the match through
/// <see cref="MatchStarter"/> (what the engine cannot run yet is shown under the rows); B returns to the match settings.</summary>
public partial class WeatherView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/Weather.tscn";
    public const string MatchScene = "res://Scenes/Match.tscn";

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        var screen = new WeatherScreen(ClientText.For(settings), MatchSettingsView.NextMatch ?? new MatchConfig());
        screen.Started += _ =>
        {
            MatchConfig config = screen.ToConfig();
            MatchStart? start = TryStart(config, out string? error);
            if (start == null) { screen.Message = screen.Text.Format("weather.unsupported", error ?? ""); return; }
            if (!ReadPads) return;
            Use(config, start);
            GetTree().ChangeSceneToFile(MatchScene);
        };
        screen.GoBack += () => { if (ReadPads) GetTree().ChangeSceneToFile(MatchSettingsView.ScenePath); };
        return screen;
    }

    /// <summary>The first step of <paramref name="config"/>'s match, or null with the reason.</summary>
    public static MatchStart? TryStart(MatchConfig config, out string? error)
    {
        error = null;
        if (KunioSession.Prg is null) { error = "no game data"; return null; }
        try
        {
            ushort seed = (ushort)(System.Environment.TickCount64 % 0xFFFF + 1);
            MatchStart start = MatchStarter.Start(config, KunioSession.Prg, seed);
            if (start.Extended) { error = "humans on other positions than the four pads' need E6.h"; return null; }   // the client steps 4 pads
            return start;
        }
        catch (NotSupportedException e) { error = e.Message; return null; }
    }

    /// <summary>The session plays <paramref name="config"/>'s match from <paramref name="start"/>.</summary>
    public static void Use(MatchConfig config, MatchStart start)
    {
        KunioSession.Config = config;
        KunioSession.StartState = start.Ram.ToArray();
        KunioSession.PadHumans = start.PadHumans.ToArray();
        KunioSession.PowerOn = false;
        // E14.m: the versus screen first, with the same teams (its RNG does not matter: the match starts from start's own state).
        KunioSession.VersusState = MatchStarter.Versus(config, KunioSession.Prg!, 0x1234);
    }
}
