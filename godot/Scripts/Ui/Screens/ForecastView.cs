using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shows <see cref="ForecastScreen"/> (E14.h.4) to the locker room's captain (<see cref="Pad"/>) and goes back to the locker room.
/// The puddles: before the first half the set humidity; at half time what the held match's break exit will leave
/// (<see cref="ClassicSecondHalfSetup.Wetness"/>).</summary>
public partial class ForecastView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/Forecast.tscn";

    public static int Pad { get; internal set; }

    /// <summary>The puddle level 0-5 of the half to come.</summary>
    public static int Wetness(MatchConfig config)
    {
        if (KunioSession.HeldMatch is { } held && KunioSession.Prg is { } prg) return ClassicSecondHalfSetup.Wetness(held.Ram, prg) >> 4;
        return config.Surface == FieldSurface.Sand ? 0 : config.Humidity / 20;   // 05:BB84 dries sand
    }

    protected override byte Tune => 0;                                          // E14.o: the locker room's tune goes on

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        MatchConfig config = KunioSession.Config ?? new MatchConfig();
        var screen = new ForecastScreen(ClientText.For(settings), config, LockerRoomView.Half, Wetness(config), Pad);
        screen.Closed += () => { if (ReadPads) GetTree().ChangeSceneToFile(LockerRoomView.ScenePath); };
        return screen;
    }
}
