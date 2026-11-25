using System;
using System.Collections.Generic;
using Godot;
using Kunio.Game.Audio;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core;

namespace Kunio.Client.Audio;

/// <summary>
/// Plays the match sound: per console frame the APU writes of that frame go to <see cref="ApuSynth"/>, which renders
/// 48000 / 60.0988 samples (the fraction is carried), and the samples are pushed into an
/// <see cref="AudioStreamGenerator"/> (mix rate 48000, buffer 0.1 s). To keep the latency at or below
/// <see cref="MaxLatencySeconds"/>, a frame whose samples would overfill that is dropped and counted
/// (<see cref="DroppedFrames"/>); when the buffer would run dry, <see cref="PrefillSamples"/> of silence go first
/// (<see cref="Refills"/>); the generator's own underruns are <see cref="Underruns"/>.
/// Without Godot output (headless smoke) the synth still runs and counts samples.
/// </summary>
public partial class ApuPlayer : Node
{
    public const int MixRate = 48000;
    public const double NesFrameRate = 1_789_773.0 / 29_780.5;               // NTSC: 60.0988 frames per second
    public const double MaxLatencySeconds = 0.06;
    /// <summary>Silence pushed when the buffer is about to run dry (start, stalls): two NES frames, ~33 ms, so the
    /// fill hovers between that and the latency cap instead of at zero.</summary>
    public const int PrefillSamples = 1600;

    private ApuSynth _synth = null!;
    private ClassicPrgRom? _prg;
    private ResolvedContent? _content;
    private AudioStreamPlayer? _player;
    private AudioStreamGeneratorPlayback? _playback;
    private int _capacity;
    private float _gain = 0.8f;
    private double _sampleCarry;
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

    /// <summary>Call before adding the node. <paramref name="content"/> is the loaded pack (null in ROM mode): its DMC
    /// samples are read first. <paramref name="volume"/> is the settings' master volume 0..100.</summary>
    public void Init(ClassicPrgRom prg, ResolvedContent? content, int volume, bool godotOutput)
    {
        _prg = prg;
        _content = content;
        _synth = new ApuSynth(MixRate, ReadDmc);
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
        foreach (int w in writes) _synth.Write(w >> 8, (byte)w);
        Writes += writes.Count;
    }

    /// <summary>One console frame: its writes, then its samples.</summary>
    public void PushFrame(List<int> writes)
    {
        Apply(writes);
        _sampleCarry += MixRate / NesFrameRate;
        int n = (int)_sampleCarry;
        _sampleCarry -= n;
        if (_samples.Length < n) _samples = new float[n];
        Span<float> span = _samples.AsSpan(0, n);
        _synth.Render(span);
        Samples += n;
        Frames++;
        for (int i = 0; i < n; i++) Peak = Math.Max(Peak, Math.Abs(span[i]));
        if (_playback == null) return;

        int available = _playback.GetFramesAvailable();
        int buffered = _capacity - available;
        if (buffered < n && available >= PrefillSamples + n)
        {
            if (!_stereo.TryGetValue(-PrefillSamples, out Vector2[]? silence))
                _stereo[-PrefillSamples] = silence = new Vector2[PrefillSamples];
            _playback.PushBuffer(silence);
            Refills++;
            available -= PrefillSamples;
            buffered += PrefillSamples;
        }
        if (available < n || buffered + n > MaxLatencySeconds * MixRate)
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
