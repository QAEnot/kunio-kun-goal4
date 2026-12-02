using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shows <see cref="MusicScreen"/> (E14.h.5) to the locker room's captain (<see cref="Pad"/>) with the cursor's tune playing; the
/// choice becomes the match's tune (<see cref="LockerRoomView.Music"/>, <c>$055A</c>), Рандом one of the available tunes at random.</summary>
public partial class MusicView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/Music.tscn";

    public static int Pad { get; internal set; }

    public MusicPreview Player { get; private set; } = null!;

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        Player = new MusicPreview { Name = "Preview" };
        AddChild(Player);
        var screen = new MusicScreen(ClientText.For(settings), KunioSession.SoundImage != null, LockerRoomView.Music, Pad);
        screen.Preview += Player.Play;
        screen.Chosen += row =>
        {
            LockerRoomView.Music = Tune(screen, row, new RandomNumberGenerator());
            GD.Print($"Music: row {row}, tune ${LockerRoomView.Music:X2}");
            if (ReadPads) GetTree().ChangeSceneToFile(LockerRoomView.ScenePath);
        };
        screen.Closed += () => { if (ReadPads) GetTree().ChangeSceneToFile(LockerRoomView.ScenePath); };
        Player.Ready += () => Player.Play(T358Music.List[screen.Row]);
        return screen;
    }

    /// <summary>The tune of a row; Рандом (row 0): one of the other available rows.</summary>
    public static byte Tune(MusicScreen screen, int row, RandomNumberGenerator random)
    {
        if (row != 0) return T358Music.List[row];
        var rows = new System.Collections.Generic.List<int>();
        for (int r = 1; r < T358Music.List.Length; r++) if (screen.Available(r)) rows.Add(r);
        return T358Music.List[rows[random.RandiRange(0, rows.Count - 1)]];
    }
}
