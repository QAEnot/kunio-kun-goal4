using System;
using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Boot;
using Kunio.Client.Settings;
using Kunio.Client.Ui;
using Kunio.Client.Ui.Screens;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.Net;

/// <summary>
/// E25.s: the network locker room's Музыка (the lobby's Tactics phase and a held half break): <see cref="MusicScreen"/> with the cursor's
/// tune playing, as offline (<see cref="MusicView"/>); A wishes the row's tune for the captain's side (MenuEdit 7, <see cref="NetWishes"/>),
/// Рандом one of the available tunes. The server decides the match's tune from both captains' choices (NETPLAY.md §5). A and B raise
/// <see cref="Close"/>.
/// </summary>
public partial class NetMusicView : UiScreenView
{
    private MusicScreen? _screen;
    private double _time;

    public NetWishes Wishes { get; set; } = null!;

    public event Action? Close;

    protected override byte Tune => 0;                                          // the cursor's row plays (below)

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        MenuMusic player = MenuMusic.Get(this);
        var screen = new MusicScreen(ClientText.For(settings), KunioSession.SoundImage != null, 0);
        screen.Preview += player.Play;
        screen.Chosen += row =>
        {
            byte tune = MusicView.TuneOf(screen, row, new RandomNumberGenerator());
            Wishes.Music = tune;
            NetSession.AddLog($"music: row {row}, tune ${tune:X2}");
            Close?.Invoke();
        };
        screen.Closed += () => Close?.Invoke();
        player.Play(T358Music.List[screen.Row]);
        _screen = screen;
        return screen;
    }

    public override void _Process(double delta)
    {
        _time += delta;
        if (_screen != null) _screen.Frame = 1 + (long)(_time * 60);
        base._Process(delta);
    }
}
