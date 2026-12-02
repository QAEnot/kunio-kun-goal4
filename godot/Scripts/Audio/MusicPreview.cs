using System;
using System.Collections.Generic;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Loop;
using Kunio.Client.Settings;
using Kunio.Game.Core;

namespace Kunio.Client.Audio;

/// <summary>
/// E14.h.5: plays sounds outside a match (the locker room's music list): the original's sound driver (<see cref="ClassicSoundDriver"/>) on
/// its own RAM, once a console frame, with the pack's sound image (<see cref="KunioSession.SoundImage"/>), into an <see cref="ApuPlayer"/>.
/// </summary>
public partial class MusicPreview : Node
{
    private readonly byte[] _ram = new byte[ClassicMatch.StateSize];
    private readonly ClassicApu _apu = new();
    private readonly List<int> _writes = new();
    private readonly NesClock _clock = new();
    private ApuPlayer? _player;

    /// <summary>Driver frames run so far.</summary>
    public long Frames { get; private set; }

    public override void _Ready()
    {
        if (KunioSession.Prg is not { } prg) return;
        _apu.Write = (address, value) => _writes.Add(address << 8 | value);
        _player = new ApuPlayer { Name = "Audio" };
        _player.Init(prg, KunioSession.Content, new SettingsStore().Load().MasterVolume, DisplayServer.GetName() != "headless");
        AddChild(_player);
        _writes.Add(0x4017 << 8 | 0x40);
        ClassicSoundDriver.Request(_ram, prg, 0, _apu, KunioSession.SoundImage);   // silence: the driver's RAM set up
    }

    /// <summary>Starts sound <paramref name="sound"/> (1-$7F) on the next frame.</summary>
    public void Play(byte sound)
    {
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
