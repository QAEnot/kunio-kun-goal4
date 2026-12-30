using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shows <see cref="InformationScreen"/> (E18.k) to the locker room's captain (<see cref="Pad"/>) and goes back to the locker room.
/// The score: the held match's <c>$052E</c>/<c>$052F</c> (BCD, the left side first) at half time, 00-00 before the first half.</summary>
public partial class InformationView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/Information.tscn";

    public static int Pad { get; internal set; }

    /// <summary>"00-00": the score of the held match, or none yet.</summary>
    public static string Score()
    {
        if (KunioSession.HeldMatch is not { } held) return "00-00";
        var sample = held.ReadState();
        return $"{sample.LeftBcd:X2}-{sample.RightBcd:X2}";
    }

    protected override byte Tune => 0;                                          // the locker room's tune goes on

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        MatchConfig config = KunioSession.Config ?? new MatchConfig();
        var screen = new InformationScreen(ClientText.For(settings), config, LockerRoomView.Half, Score(), Pad);
        screen.Closed += () => { if (ReadPads) GetTree().ChangeSceneToFile(LockerRoomView.ScenePath); };
        return screen;
    }
}
