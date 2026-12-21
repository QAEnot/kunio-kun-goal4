using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Boot;
using Kunio.Client.Settings;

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
        var screen = new MusicScreen(ClientText.For(settings), KunioSession.SoundImage != null, Pad, ReadPads);
        screen.Preview += song => Preview(Player, song);
        screen.Chosen += song =>
        {
            LockerRoomView.Music = song.Tune;
            LockerRoomView.Track = song.Track?.Id ?? "";
            if (ReadPads) GetTree().ChangeSceneToFile(LockerRoomView.ScenePath);
        };
        screen.Closed += () => { if (ReadPads) GetTree().ChangeSceneToFile(LockerRoomView.ScenePath); };
        Preview(Player, screen.Current);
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

    internal static void Preview(MenuMusic player, Song? song) =>
        player.Play(song?.Tune ?? MenuMusic.Menu, song?.Track?.Id ?? "");
}
