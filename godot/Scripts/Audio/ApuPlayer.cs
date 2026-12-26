using System;
using System.Collections.Generic;
using Godot;
using Kunio.Game.Audio;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core;

namespace Kunio.Client.Audio;

/// <summary>
/// Plays the match sound: per console frame the APU writes of that frame go to <see cref="ApuSynth"/>, which renders
/// the number of samples <see cref="AudioPacer"/> picks (48000 / 60.0988 ± 1 %, fraction carried) so the
/// <see cref="AudioStreamGenerator"/> (mix rate 48000, buffer 0.1 s) stays near <see cref="TargetSamples"/> (E4.9).
/// When the buffer has nearly run dry (start, a stalled window) silence up to the target goes first
/// (<see cref="Refills"/>); a frame that does not fit is dropped (<see cref="DroppedFrames"/>); the generator's own
/// underruns are <see cref="Underruns"/>. Without Godot output (headless smoke) the synth still runs and counts samples.
/// </summary>
public partial class ApuPlayer : Node
{
    public const int MixRate = 48000;
    public const double NesFrameRate = 1_789_773.0 / 29_780.5;               // NTSC: 60.0988 frames per second
    /// <summary>Target fill: 40 ms (E4.9 had 50 ms; E4.11 lowered it, the sound of a press came late). A host frame
    /// can bring several console frames at once; the measured fill swings about ±15 ms around the target.</summary>
    public const int TargetSamples = 1920;
    /// <summary>A fill below this (5 ms) before a push counts as a stall: silence up to the target goes first.</summary>
    public const int StallSamples = 240;

    internal SoundMix Mix { get; private set; } = null!;
    public override void _ExitTree() => Mix?.Dispose();

    private ApuSynth _synth = null!;
    private readonly AudioPacer _pacer = new(MixRate, NesFrameRate, TargetSamples);
    private ClassicPrgRom? _prg;
    private ResolvedContent? _content;
    private AudioStreamPlayer? _player;
    private AudioStreamGeneratorPlayback? _playback;
    private int _capacity;
    private float _gain = 0.8f;
    private float[] _samples = new float[1024];
    private readonly Dictionary<int, Vector2[]> _stereo = new();

    public long Samples { get; private set; }
    public long Writes { get; private set; }
    public long Frames { get; private set; }
    public long DroppedFrames { get; private set; }
    public long Refills { get; private set; }
    public long DmcMissing { get; private set; }
    public float Peak { get; private set; }
    public long Underruns => _playback != null ? _playback.GetSkips() : 0;

    /// <summary>With <c>--audio-log</c>: once per second (60 frames) prints the fill range seen before each push.</summary>
    public bool Log { get; set; }
    private int _logMin = int.MaxValue, _logMax, _logFrames;
    private long _logSum, _logRefills, _logDrops, _logSkips;

    /// <summary>Call before adding the node. <paramref name="content"/> is the loaded pack (null in ROM mode): its DMC
    /// samples are read first. <paramref name="volume"/> is the settings' master volume 0..100.</summary>
    public void Init(ClassicPrgRom prg, ResolvedContent? content, int volume, bool godotOutput, ClassicSoundImage? sound = null)
    {
        _prg = prg;
        _content = content;
        _synth = new ApuSynth(MixRate, ReadDmc);
        Mix = new SoundMix(prg, sound, ReadDmc);
        _gain = Math.Clamp(volume, 0, 100) / 100f;
        if (!godotOutput) return;
        _player = new AudioStreamPlayer { Stream = new AudioStreamGenerator { MixRate = MixRate, BufferLength = 0.1f } };
        AddChild(_player);
    }

    public override void _Ready()
    {
        if (_player == null) return;
        _player.Play();
        _playback = (AudioStreamGeneratorPlayback)_player.GetStreamPlayback();
        _capacity = _playback.GetFramesAvailable();
    }

    /// <summary>Applies writes without producing samples (frames skipped by a fast-forward).</summary>
    public void Apply(List<int> writes)
    {
        foreach (int w in writes)
            if (w < 0)
            {
                if (w == SoundMix.Paused && !Mix.MatchPaused)
                {
                    // Reproduce the stop edge even when a late pause was only replayed quietly.
                    _synth.Write(0x4015, 0);
                    _synth.Write(0x4015, 0x0F);
                }
                Mix.Apply(w);
            }
            else _synth.Write(w >> 8, (byte)w);
        Writes += writes.Count;
    }

    /// <summary>One console frame: its writes, then its samples.</summary>
    public void PushFrame(List<int> writes)
    {
        Apply(writes);
        // Headless (no output): the nominal frame length, as if the buffer sat at the target.
        int available = _playback?.GetFramesAvailable() ?? _capacity;
        int buffered = _playback != null ? _capacity - available : TargetSamples;
        if (_playback != null && buffered < StallSamples)
        {
            int silenceLength = Math.Max(0, Math.Min(available, TargetSamples) - buffered - (int)(MixRate / NesFrameRate));
            if (silenceLength > 0)
            {
                _playback.PushBuffer(new Vector2[silenceLength]);                   // rare: start and stalls
                Refills++;
                available -= silenceLength;
                buffered += silenceLength;
            }
            _pacer.Reset(buffered);
        }
        if (Log && _playback != null) LogFill(buffered);
        int n = _pacer.NextFrame(buffered);
        if (_samples.Length < n) _samples = new float[n];
        Span<float> span = _samples.AsSpan(0, n);
        _synth.Render(span);
        Mix.Render(span);
        Samples += n;
        Frames++;
        for (int i = 0; i < n; i++) Peak = Math.Max(Peak, Math.Abs(span[i]));
        if (_playback == null) return;

        if (available < n)
        {
            DroppedFrames++;
            return;
        }
        if (!_stereo.TryGetValue(n, out Vector2[]? stereo)) _stereo[n] = stereo = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            float v = span[i] * _gain;
            stereo[i] = new Vector2(v, v);
        }
        _playback.PushBuffer(stereo);
    }

    private void LogFill(int buffered)
    {
        _logMin = Math.Min(_logMin, buffered);
        _logMax = Math.Max(_logMax, buffered);
        _logSum += buffered;
        if (++_logFrames < 60) return;
        long skips = Underruns;
        GD.Print($"KUNIO AUDIO fill_ms min={_logMin / 48.0:F1} avg={_logSum / 48.0 / _logFrames:F1} max={_logMax / 48.0:F1} " +
            $"adjust={_pacer.Adjust * 100:+0.00;-0.00}% refills+{Refills - _logRefills} drops+{DroppedFrames - _logDrops} skips+{skips - _logSkips}");
        _logMin = int.MaxValue; _logMax = 0; _logFrames = 0; _logSum = 0;
        _logRefills = Refills; _logDrops = DroppedFrames; _logSkips = skips;
    }

    /// <summary>DMC fetches: $C000-$FFFF is the fixed bank (PRG 0x1C000 + addr - 0xC000). $8000-$BFFF (only reached
    /// by a wrap) is switchable and not tracked here: it reads 0. The pack's DMC samples (E8.e) come first, then the
    /// PRG; a byte in neither reads 0 and is counted.</summary>
    private byte ReadDmc(int address)
    {
        if (_prg == null || address < 0xC000) return 0;
        if (_content != null && _content.TryReadSample(0x1C000 + address - 0xC000, out byte sample)) return sample;
        try
        {
            return _prg.ReadByte(ClassicRomAddress.Physical(14 + ((address - 0xC000) >> 13), (ushort)address));
        }
        catch (ClassicDataMissingException)
        {
            DmcMissing++;
            return 0;
        }
    }
}
