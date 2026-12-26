using System.Collections.Generic;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Loop;
using Kunio.Client.Settings;
using Kunio.Game.Core;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.Audio;

/// <summary>
/// E14.o: the music of the new menus, as the original plays its own (developer, 2026-12-02): the original's sound driver
/// (<see cref="ClassicSoundDriver"/>) on its own RAM, once a console frame, with the pack's sound image (T358's tunes, E14.h.5), into an
/// <see cref="ApuPlayer"/>. One player on the scene tree's root for all menu screens, so a tune goes on across them; a screen asks for
/// its tune (<see cref="Want"/>) and only a different one starts. The match scene stops it (the match has its own driver).
/// T358 starts $01 on the story and keeps it through the title. Its main menu, team selection,
/// settings and locker use $02. A preview is local to the music picker.
/// </summary>
public partial class MenuMusic : Node
{
    public const byte Title = 0x01, Menu = 0x02, Results = 0x09; // T358 match scoreboard, 00/0A

    private static MenuMusic? s_player;
    private readonly ClassicPrgRom? _source = KunioSession.Prg;

    private readonly byte[] _ram = new byte[ClassicMatch.StateSize];
    private readonly ClassicApu _apu = new();
    private readonly List<int> _writes = new();
    private readonly NesClock _clock = new();
    private ApuPlayer? _player;

    /// <summary>The tune started last (0: none).</summary>
    public byte Current { get; private set; }
    internal byte ActiveTune => (_ram[0x7E5] & 2) != 0 ? _ram[0x700] : (byte)0;
    internal string Track { get; private set; } = "";
    internal SoundMix? Mixer => _player?.Mix;
    internal System.Action<long>? PreviewFrame;
    internal bool PlayingNsf => _player?.Mix.Playing == true;
    internal static bool PreviewEnded => s_player == null || s_player._player?.Mix.Ended == true;

    /// <summary>Driver frames run so far.</summary>
    public long Frames { get; private set; }

    /// <summary>The player, created on <paramref name="from"/>'s tree root when there is none.</summary>
    public static MenuMusic Get(Node from)
    {
        if (s_player != null && IsInstanceValid(s_player))
        {
            if (ReferenceEquals(s_player._source, KunioSession.Prg)) return s_player;
            Stop(); // A new pack supplies a different sound image and DMC reader.
        }
        s_player = new MenuMusic { Name = "MenuMusic" };
        from.GetTree().Root.CallDeferred(Node.MethodName.AddChild, s_player);
        return s_player;
    }

    /// <summary>Plays <paramref name="sound"/> unless it is the tune playing already.</summary>
    public static void Want(Node from, byte sound, string key = "")
    {
        if (KunioSession.Prg == null) return;
        MenuMusic m = Get(from);
        if (m.Current != sound || m.Track != key) m.Play(sound, key);
    }

    internal static void TitleOrMenu(Node from, bool title) =>
        Want(from, title ? Title : Menu, Soundtrack.Assigned(title ? "title" : "menu"));

    /// <summary>E22.h: sound effects asked for by the menus so far (the smoke counts them).</summary>
    public static long Effects { get; private set; }

    /// <summary>E22.h: a menu's sound effect (the original's driver plays it over the tune, as in its own menus); the tune goes on.</summary>
    public static void Effect(Node from, byte sound)
    {
        Effects++;
        if (KunioSession.Prg is not { } prg) return;
        MenuMusic m = Get(from);
        ClassicSoundDriver.Request(m._ram, prg, sound, m._apu, KunioSession.SoundImage);
    }

    /// <summary>E22.h (smoke): the APU channel writes ($4000-$400F) of <paramref name="sound"/> alone in its first 10 frames, with the
    /// session's sound data: more than 0 when it plays.</summary>
    public static int Probe(byte sound)
    {
        if (KunioSession.Prg is not { } prg) return 0;
        var ram = new byte[ClassicMatch.StateSize];
        int writes = 0;
        var apu = new ClassicApu { Write = (address, value) => { if (address is >= 0x4000 and <= 0x400F) writes++; } };
        ClassicSoundDriver.Request(ram, prg, 0, apu, KunioSession.SoundImage);
        writes = 0;
        ClassicSoundDriver.Request(ram, prg, sound, apu, KunioSession.SoundImage);
        for (int f = 0; f < 10; f++) ClassicSoundDriver.Update(ram, prg, apu, KunioSession.SoundImage);
        return writes;
    }

    /// <summary>The menus are over (a match starts): the player goes.</summary>
    public static void Stop()
    {
        if (s_player != null && IsInstanceValid(s_player))
        {
            s_player._player?.Mix.Dispose();
            s_player.QueueFree();
        }
        s_player = null;
    }

    public MenuMusic()
    {
        _apu.Requested = (id, music) => _writes.Add(SoundMix.Request(id, music, 0));
        _apu.Write = (address, value) => _writes.Add(address << 8 | value);
        _writes.Add(0x4017 << 8 | 0x40);
        if (KunioSession.Prg is not { } prg) return;
        ClassicSoundDriver.Request(_ram, prg, 0, _apu, KunioSession.SoundImage);   // silence: the driver's RAM set up
        // Made here, not in _Ready: the player joins the tree deferred, and a tune may be asked for before.
        _player = new ApuPlayer { Name = "Audio" };
        _player.Init(prg, KunioSession.Content, new SettingsStore().Load().MasterVolume, DisplayServer.GetName() != "headless", KunioSession.SoundImage);
        AddChild(_player);
    }

    /// <summary>Starts sound <paramref name="sound"/> (1-$7F) on the next frame, also when it is playing (from its start).</summary>
    public void Play(byte sound) => Play(sound, "");

    internal void Play(byte sound, string key, MusicTrack? preview = null, byte[]? data = null)
    {
        Current = sound;
        Track = key;
        _player?.Mix.Replace(key, preview, data);
        if (KunioSession.Prg is { } prg) ClassicSoundDriver.Request(_ram, prg, sound, _apu, KunioSession.SoundImage);
    }

    public override void _Process(double delta)
    {
        if (_player == null || KunioSession.Prg is not { } prg) return;
        int frames = _clock.Advance((long)(delta * 1_000_000));
        for (int i = 0; i < frames; i++)
        {
            ClassicSoundDriver.Update(_ram, prg, _apu, KunioSession.SoundImage);
            PreviewFrame?.Invoke(Frames);
            _player.PushFrame(_writes);
            _writes.Clear();
            Frames++;
        }
    }
}
