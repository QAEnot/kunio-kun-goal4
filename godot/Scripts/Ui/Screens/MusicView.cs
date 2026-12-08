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

    /// <summary>E14.o: the menu music player plays the cursor's row.</summary>
    public MenuMusic Player { get; private set; } = null!;

    protected override byte Tune => 0;                                          // the cursor's row plays (below)

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        Player = MenuMusic.Get(this);
        var screen = new MusicScreen(ClientText.For(settings), KunioSession.SoundImage != null, Pad);
        screen.Preview += Player.Play;
        screen.Chosen += row =>
        {
            LockerRoomView.Music = TuneOf(screen, row, new RandomNumberGenerator());
            GD.Print($"Music: row {row}, tune ${LockerRoomView.Music:X2}");
            if (ReadPads) GetTree().ChangeSceneToFile(LockerRoomView.ScenePath);
        };
        // B: back without a change; the locker room's tune (the chosen one or the menu's) comes back there.
        screen.Closed += () => { if (ReadPads) GetTree().ChangeSceneToFile(LockerRoomView.ScenePath); };
        Player.Play(T358Music.List[screen.Row]);
        _screen = screen;
        return screen;
    }

    private MusicScreen? _screen;
    private double _time;

    public override void _Process(double delta)
    {
        _time += delta;
        if (_screen != null) _screen.Frame = 1 + (long)(_time * 60);           // E18.n: the cheerleader's animation
        base._Process(delta);
    }

    /// <summary>The tune of a row; Рандом (row 0): one of the other available rows.</summary>
    public static byte TuneOf(MusicScreen screen, int row, RandomNumberGenerator random)
    {
        if (row != 0) return T358Music.List[row];
        var rows = new System.Collections.Generic.List<int>();
        for (int r = 1; r < T358Music.List.Length; r++) if (screen.Available(r)) rows.Add(r);
        return T358Music.List[rows[random.RandiRange(0, rows.Count - 1)]];
    }
}
