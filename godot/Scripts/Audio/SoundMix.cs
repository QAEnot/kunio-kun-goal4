using System;
using Godot;
using Kunio.Game.Audio;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core;

namespace Kunio.Client.Audio;

// Keep the original hardware mix at default levels. For a replacement, replay only effect requests
// on private driver RAM. Filtering APU channels would also let the original song's drums through.
internal sealed class SoundMix : IDisposable
{
    internal static int Request(byte sound, bool music, byte field) =>
        int.MinValue | sound | (music ? 256 : 0) | (field << 9);

    // Distinct from raw APU writes and from signed driver requests. Only local frame
    // queues carry these words. No sound controller runs on the render worker.
    private const int Stadium = -1073741824;
    internal const int Running = Stadium, Strike = Stadium + 1, Paused = Stadium + 2;
    internal static int Reaction(StadiumSynth.Reaction reaction) => Stadium + 3 + (int)reaction;
    internal StadiumSynth? Supporters { get; private set; }
    private bool _stadiumPaused;

    internal void UseStadium(StadiumAmbience? sound)
    {
        _stadiumPaused = false;
        Supporters = sound is { Enabled: true } ? new StadiumSynth(sound.Crowd, sound.Chant, sound.Drum) : null;
    }

    private sealed class Voice
    {
        private readonly byte[] _ram = new byte[ClassicMatch.StateSize];
        private readonly ClassicApu _apu = new();
        private readonly ApuSynth _synth;
        private readonly ClassicPrgRom _rom;
        private readonly ClassicSoundImage? _image;

        internal Voice(ClassicPrgRom rom, ClassicSoundImage? image, Func<int, byte> dmc)
        {
            _rom = rom;
            _image = image;
            _synth = new ApuSynth(ApuPlayer.MixRate, dmc);
            _synth.Write(0x4017, 0x40);
            _apu.Write = (a, v) => _synth.Write(a, v);
            Play(0);
        }

        internal void Play(byte sound) => ClassicSoundDriver.Request(_ram, _rom, sound, _apu, _image);
        internal void Render(Span<float> samples)
        {
            ClassicSoundDriver.Update(_ram, _rom, _apu, _image);
            _synth.Render(samples);
        }
    }

    private readonly Voice _effects;
    private readonly Voice? _music;
    private readonly float _musicGain, _effectsGain;
    private readonly float[] _buffer = new float[2048];
    private NsfPlayer? _nsf;
    private float _gain;
    private bool _paused;

    private void StopTrack()
    {
        if (_nsf != null && _music == null) _effects.Play(0);
        Dispose();
    }

    internal Func<string>? MatchKey;
    internal bool Playing => _nsf != null;
    internal bool Ended => _nsf?.Ended == true;

    internal SoundMix(ClassicPrgRom rom, ClassicSoundImage? image, Func<int, byte> dmc)
    {
        _effects = new Voice(rom, image, dmc);
        _musicGain = Soundtrack.Preferences.Music / 100f;
        _effectsGain = Soundtrack.Preferences.Effects / 100f;
        if (_musicGain != _effectsGain) _music = new Voice(rom, image, dmc);
    }

    internal void Replace(string key, MusicTrack? preview = null, byte[]? data = null)
    {
        StopTrack();
        _paused = false;
        if (preview == null && (key.Length == 0 || !Soundtrack.Library.Tracks.TryGetValue(key, out preview))) return;
        try
        {
            _nsf = Soundtrack.Open(data ?? Soundtrack.Library.Read(preview), preview);
            _gain = preview.Volume / 100f;
        }
        catch (Exception e) when (Soundtrack.Error(e))
        {
            if (data != null) throw;
            GD.PushWarning($"NSF {preview.Name}: {e.Message}");
        }
    }

    internal void Apply(int word)
    {
        if (word >= Stadium && word <= Stadium + 3 + (int)StadiumSynth.Reaction.Goal)
        {
            if (word == Paused) _stadiumPaused = true;
            else if (word == Running || word == Strike)
            {
                _stadiumPaused = false;
                if (word == Strike) Supporters?.Strike();
            }
            else Supporters?.React((StadiumSynth.Reaction)(word - Stadium - 3));
            return;
        }
        byte sound = (byte)word;
        if ((word & 256) != 0)
        {
            _music?.Play(sound);
            if (MatchKey != null)
            {
                string key = sound == (byte)(word >> 9) ? MatchKey()
                    : sound == 0x0C ? Soundtrack.Assigned("goal")
                    : sound == 0x09 ? Soundtrack.Assigned("break") : "";
                Replace(key);
            }
            return;
        }
        if (sound == 0 || sound >= 0x80)
        {
            _music?.Play(sound);
            if (MatchKey != null && sound == 0) StopTrack();
            if (sound is 0xFC or 0xFD or 0xFE) _paused = true;
            if (sound == 0xFF) _paused = false;
        }
        if (_music != null || _nsf != null || sound == 0) _effects.Play(sound);
    }

    internal void Render(Span<float> output)
    {
        RenderMusicAndEffects(output);
        if (!_stadiumPaused) Supporters?.Mix(output, Soundtrack.Preferences.Stands);
    }

    private void RenderMusicAndEffects(Span<float> output)
    {
        if (_nsf == null && _music == null)
        {
            if (_musicGain != 1) for (int i = 0; i < output.Length; i++) output[i] *= _musicGain;
            return;
        }
        _effects.Render(output);
        for (int i = 0; i < output.Length; i++) output[i] *= _effectsGain;
        if (_nsf != null)
        {
            if (_paused) return;
            try { _nsf.Mix(output, _gain * _musicGain); }
            catch (System.IO.InvalidDataException e) { GD.PushWarning(e.Message); Dispose(); }
        }
        else
        {
            Span<float> song = _buffer.AsSpan(0, output.Length);
            _music!.Render(song);
            for (int i = 0; i < output.Length; i++) output[i] = Math.Clamp(output[i] + song[i] * _musicGain, -1, 1);
        }
    }

    public void Dispose() { _nsf?.Dispose(); _nsf = null; }
}
