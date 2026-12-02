using System.Collections.Generic;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Loop;
using Kunio.Client.Settings;
using Kunio.Game.Core;

namespace Kunio.Client.Audio;

/// <summary>
/// E14.o: the music of the new menus, as the original plays its own (developer, 2026-12-02): the original's sound driver
/// (<see cref="ClassicSoundDriver"/>) on its own RAM, once a console frame, with the pack's sound image (T358's tunes, E14.h.5), into an
/// <see cref="ApuPlayer"/>. One player on the scene tree's root for all menu screens, so a tune goes on across them; a screen asks for
/// its tune (<see cref="Want"/>) and only a different one starts. The match scene stops it (the match has its own driver).
/// Tunes: the original's title $01 (05:ABB2) on the main menu, its menu tune $02 (menus 1, 5, 6 and the half-time menus) on the others,
/// the results' $0B; the locker room the chosen tune (E14.h.5).
/// </summary>
public partial class MenuMusic : Node
{
    public const byte Title = 0x01, Menu = 0x02, Results = 0x0B;

    private static MenuMusic? s_player;

    private readonly byte[] _ram = new byte[ClassicMatch.StateSize];
    private readonly ClassicApu _apu = new();
    private readonly List<int> _writes = new();
    private readonly NesClock _clock = new();
    private ApuPlayer? _player;

    /// <summary>The tune started last (0: none).</summary>
    public byte Current { get; private set; }

    /// <summary>Driver frames run so far.</summary>
    public long Frames { get; private set; }

    /// <summary>The player, created on <paramref name="from"/>'s tree root when there is none.</summary>
    public static MenuMusic Get(Node from)
    {
        if (s_player != null && IsInstanceValid(s_player)) return s_player;
        s_player = new MenuMusic { Name = "MenuMusic" };
        from.GetTree().Root.CallDeferred(Node.MethodName.AddChild, s_player);
        return s_player;
    }

    /// <summary>Plays <paramref name="sound"/> unless it is the tune playing already.</summary>
    public static void Want(Node from, byte sound)
    {
        MenuMusic m = Get(from);
        if (m.Current != sound) m.Play(sound);
    }

    /// <summary>The menus are over (a match starts): the player goes.</summary>
    public static void Stop()
    {
        if (s_player != null && IsInstanceValid(s_player)) s_player.QueueFree();
        s_player = null;
    }

    public MenuMusic()
    {
        _apu.Write = (address, value) => _writes.Add(address << 8 | value);
        _writes.Add(0x4017 << 8 | 0x40);
        if (KunioSession.Prg is not { } prg) return;
        ClassicSoundDriver.Request(_ram, prg, 0, _apu, KunioSession.SoundImage);   // silence: the driver's RAM set up
        // Made here, not in _Ready: the player joins the tree deferred, and a tune may be asked for before.
        _player = new ApuPlayer { Name = "Audio" };
        _player.Init(prg, KunioSession.Content, new SettingsStore().Load().MasterVolume, DisplayServer.GetName() != "headless");
        AddChild(_player);
    }

    /// <summary>Starts sound <paramref name="sound"/> (1-$7F) on the next frame, also when it is playing (from its start).</summary>
    public void Play(byte sound)
    {
        Current = sound;
        if (KunioSession.Prg is { } prg) ClassicSoundDriver.Request(_ram, prg, sound, _apu, KunioSession.SoundImage);
    }

    public override void _Process(double delta)
    {
        if (_player == null || KunioSession.Prg is not { } prg) return;
        int frames = _clock.Advance((long)(delta * 1_000_000));
        for (int i = 0; i < frames; i++)
        {
            ClassicSoundDriver.Update(_ram, prg, _apu, KunioSession.SoundImage);
            _player.PushFrame(_writes);
            _writes.Clear();
            Frames++;
        }
    }
}
