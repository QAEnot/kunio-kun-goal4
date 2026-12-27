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
    private const int RepeatGoal = 1 << 17;
    internal static int Request(byte sound, bool music, byte field, bool goalReplays = false) =>
        int.MinValue | sound | (music ? 256 : 0) | (field << 9) | (goalReplays && sound == 0x0C ? RepeatGoal : 0);

    // Distinct from raw APU writes and from signed driver requests. Only local frame
    // queues carry these words. No sound controller runs on the render worker.
    private const int Stadium = -1073741824;
    internal const int Replay = Stadium - 1;
    internal const int Running = Stadium, Strike = Stadium + 1, Paused = Stadium + 2;
    internal static int Reaction(StadiumSynth.Reaction reaction) => Stadium + 3 + (int)reaction;
    internal StadiumSynth? Supporters { get; private set; }
    internal bool MatchPaused { get; private set; }

    internal void UseStadium(StadiumAmbience? sound)
    {
        MatchPaused = false;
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
        // 00:8559 clears $0715 + channel at the end of each stream (effects 4..8).
        internal bool HasEffect => (_ram[0x719] | _ram[0x71A] | _ram[0x71B] | _ram[0x71C] | _ram[0x71D]) != 0;
        internal void Render(Span<float> samples)
        {
            ClassicSoundDriver.Update(_ram, _rom, _apu, _image);
            _synth.Render(samples);
        }
    }

    private readonly Voice _effects;
    private Voice? _music;
    private readonly Func<Voice> _createVoice;
    private readonly bool _hasExtendedMusic;
    private Voice? _separateVoice;
    internal bool BackgroundMusic { get; set; }
    internal float MusicLevel { get; private set; } = 1;
    internal const float BackgroundLevel = 0.25f;
    private readonly float _musicGain, _effectsGain;
    private readonly float[] _buffer = new float[2048];
    private NsfPlayer? _nsf;
    private IsolatedNsf? _online;
    private float _gain;
    private bool _paused;
    private bool _reportedField, _traceFirstMix;
    private long _requestTime;

    private void StopTrack()
    {
        if (Playing && _music == null) _effects.Play(0);
        Dispose();
    }

    internal Func<string>? MatchKey;
    internal bool Playing => _nsf != null || _online != null;
    internal int DecoderFailures { get; private set; }
    private string? _trackKey;
    internal string? MixedTrack { get; private set; }
    internal bool Ended => _nsf?.Ended == true || _online?.Ended == true;

    internal SoundMix(ClassicPrgRom rom, ClassicSoundImage? image, Func<int, byte> dmc)
    {
        _effects = new Voice(rom, image, dmc);
        _musicGain = Soundtrack.Preferences.Music / 100f;
        _effectsGain = Soundtrack.Preferences.Effects / 100f;
        _createVoice = () => new Voice(rom, image, dmc);
        _hasExtendedMusic = image != null;
        if (_musicGain != _effectsGain) _music = _separateVoice = _createVoice();
    }

    internal void Replace(string key, MusicTrack? preview = null, byte[]? data = null, bool loop = false)
    {
        StopTrack();
        _paused = false;
        if (preview == null && (key.Length == 0 || !Soundtrack.Library.Tracks.TryGetValue(key, out preview))) return;
        try
        {
            if (Net.NetSession.Client != null && data == null)
                _online = Soundtrack.OpenOnline(preview, loop);
            else
                _nsf = Soundtrack.Open(data ?? Soundtrack.Library.Read(preview), preview, loop);
            _trackKey = preview.Id;
            _gain = preview.Volume / 100f;
        }
        catch (Exception e) when (Soundtrack.Error(e))
        {
            if (data != null) throw;
            GD.PushWarning($"NSF playback unavailable ({e.GetType().Name})");
        }
    }

    internal void Apply(int word)
    {
        if (word >= Replay && word <= Stadium + 3 + (int)StadiumSynth.Reaction.Goal)
        {
            if (word <= Paused) BackgroundMusic = word == Replay;
            if (word == Paused)
            {
                if (!MatchPaused) _effects.Play(0);
                MatchPaused = true;
            }
            else if (word == Running || word == Strike || word == Replay)
            {
                MatchPaused = false;
                if (word == Strike) Supporters?.Strike();
            }
            else Supporters?.React((StadiumSynth.Reaction)(word - Stadium - 3));
            return;
        }
        byte sound = (byte)word;
        if ((word & 256) != 0)
        {
            byte field = (byte)(word >> 9);
            // E42.c.1: the server requests tune 4 for an extended field selection. Only the
            // local mixer can read the optional image, independently of rollback snapshots.
            bool extended = sound == 4 && field is >= 0x51 and <= 0x56 && _hasExtendedMusic;
            if (extended) sound = field;
            // Keep a separate song from its first note so a replay can fade it without
            // changing effects, restarting the tune, or ducking the crowd. Reuse the voice.
            bool canFade = (word & RepeatGoal) != 0 || (MatchKey == null && sound == MenuMusic.Results);
            _music = extended || canFade || _musicGain != _effectsGain
                ? _separateVoice ??= _createVoice() : null;
            _music?.Play(sound);
            if (MatchKey != null)
            {
                string key = sound == field ? MatchKey()
                    : sound == 0x0C ? Soundtrack.Assigned("goal")
                    : sound == 0x09 ? Soundtrack.Assigned("break") : "";
                bool trace = !_reportedField && sound == field && Net.NetSession.Client?.Match != null;
                long before = trace ? Net.NetSession.Now : 0;
                if (trace) GD.Print($"NET field audio request tune={field} custom={key.Length != 0}");
                // A custom goal track has its own length. Let it loop independently of
                // the original driver so each repeat does not restart the NSF worker.
                bool repeat = (word & RepeatGoal) != 0;
                if (!repeat || _trackKey != key || !Playing) Replace(key, loop: repeat);
                if (trace)
                {
                    _reportedField = true;
                    _traceFirstMix = Playing;
                    _requestTime = before;
                    string source = _online != null ? "worker-pending" : Playing ? "NSF" : key.Length == 0 ? "driver" : "fallback";
                    GD.Print($"NET field audio source={source} setup_ms={Net.NetSession.Now - before}");
                }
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
        if (_music != null || Playing || sound == 0 || MatchPaused && sound == 0x2D) _effects.Play(sound);
    }

    internal void Render(Span<float> output)
    {
        if (MatchPaused)
        {
            // Only the pause whistle. A corrected register image cannot reproduce
            // the transient $4015 disable that ended the previous notes.
            if (!_effects.HasEffect) { output.Clear(); return; }
            _effects.Render(output);
            for (int i = 0; i < output.Length; i++) output[i] *= _effectsGain;
            return;
        }
        // One call per console frame. A twelve-frame ramp avoids a sudden change at either boundary.
        MusicLevel = BackgroundMusic ? Math.Max(BackgroundLevel, MusicLevel - 1f / 16)
            : Math.Min(1, MusicLevel + 1f / 16);
        RenderMusicAndEffects(output, _musicGain * MusicLevel);
        Supporters?.Mix(output, Soundtrack.Preferences.Stands);
    }

    private void RenderMusicAndEffects(Span<float> output, float musicGain)
    {
        // A custom main-menu track can already be playing when the room connects.
        if (_nsf != null && _trackKey != null && Net.NetSession.Client != null) Replace(_trackKey);
        if (_online?.Failed == true)
        {
            DecoderFailures++;
            GD.Print("NET field audio source=fallback (NSF worker unavailable)");
            StopTrack();
        }
        if (!Playing && _music == null)
        {
            // The first field frame can return to the combined hardware mix during the fade up.
            // That buffer also contains effects, so always use its unmodified preference.
            if (_musicGain != 1) for (int i = 0; i < output.Length; i++) output[i] *= _musicGain;
            return;
        }
        _effects.Render(output);
        for (int i = 0; i < output.Length; i++) output[i] *= _effectsGain;
        if (_online != null)
        {
            if (!_paused && _online.Mix(output, _gain * musicGain))
            {
                MixedTrack = _trackKey;
                if (_traceFirstMix) GD.Print($"NET field audio source=NSF first_mix_ms={Net.NetSession.Now - _requestTime}");
                _traceFirstMix = false;
            }
        }
        else if (_nsf != null)
        {
            if (_paused) return;
            long before = _traceFirstMix ? Net.NetSession.Now : 0;
            try
            {
                _nsf.Mix(output, _gain * musicGain);
                MixedTrack = _trackKey;
                if (_traceFirstMix) GD.Print($"NET field audio first_mix_ms={Net.NetSession.Now - before}");
            }
            catch (System.IO.InvalidDataException) { GD.PushWarning("NSF mix failed, using sound driver"); Dispose(); }
            _traceFirstMix = false;
        }
        else
        {
            Span<float> song = _buffer.AsSpan(0, output.Length);
            _music!.Render(song);
            for (int i = 0; i < output.Length; i++) output[i] = Math.Clamp(output[i] + song[i] * musicGain, -1, 1);
        }
    }

    public void Dispose()
    {
        _nsf?.Dispose();
        _nsf = null;
        _online?.Dispose();
        _online = null;
        MixedTrack = _trackKey = null;
    }
}
