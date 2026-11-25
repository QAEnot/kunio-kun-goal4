using System;

namespace Kunio.Game.Audio
{
    /// <summary>
    /// Decides how many samples each console frame renders so that an output buffer stays near a target fill
    /// (dynamic rate control). The game produces frames by its own clock (60.0988 Hz, measured with the system timer,
    /// in bursts of whatever frames a host frame finds due) while the sound device consumes by its clock in chunks;
    /// the two drift apart and the fill jitters. A frame renders <c>sampleRate / frameRate × (1 + adjust)</c> samples,
    /// where adjust (at most ±<see cref="MaxAdjust"/>) follows the smoothed fill's distance from the target. Because
    /// <see cref="ApuSynth"/> advances by CPU cycles per sample, a longer frame is a slightly longer frame of APU time,
    /// not a change of pitch.
    /// Engine-free (the Godot player feeds it the fill it reads before each push).
    /// </summary>
    public sealed class AudioPacer
    {
        public const double MaxAdjust = 0.01;
        /// <summary>Weight of a new fill reading in the smoothed fill (readings jitter by device chunks and bursts).</summary>
        public const double Smoothing = 0.02;

        private readonly double _nominal;
        private double _carry;
        private double _fill = double.NaN;

        public AudioPacer(int sampleRate, double frameRate, int targetSamples)
        {
            if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            if (frameRate <= 0) throw new ArgumentOutOfRangeException(nameof(frameRate));
            if (targetSamples <= 0) throw new ArgumentOutOfRangeException(nameof(targetSamples));
            _nominal = sampleRate / frameRate;
            TargetSamples = targetSamples;
        }

        public int TargetSamples { get; }

        /// <summary>The last adjustment (−MaxAdjust..+MaxAdjust).</summary>
        public double Adjust { get; private set; }

        /// <summary>The smoothed fill in samples (NaN before the first frame).</summary>
        public double SmoothedFill => _fill;

        /// <summary>Samples to render for the next frame, given the samples now in the output buffer.</summary>
        public int NextFrame(int buffered)
        {
            _fill = double.IsNaN(_fill) ? buffered : _fill + (buffered - _fill) * Smoothing;
            Adjust = Math.Max(-MaxAdjust, Math.Min(MaxAdjust, MaxAdjust * (TargetSamples - _fill) / TargetSamples));
            _carry += _nominal * (1 + Adjust);
            int n = (int)_carry;
            _carry -= n;
            return n;
        }

        /// <summary>After a stall the buffer was refilled with silence up to about <paramref name="buffered"/>.</summary>
        public void Reset(int buffered) => _fill = buffered;
    }
}
