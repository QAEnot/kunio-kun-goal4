using System;

namespace Kunio.Game.Audio
{
    /// <summary>Local supporter voices at 48 kHz. No samples or random state shared with gameplay.</summary>
    public sealed class StadiumSynth
    {
        public enum Reaction { Shot, Save, Post, Goal }
        public const int Rate = 48000;
        private const int Table = 2048, Beat = Rate * 2 / 5;
        private static readonly float[] Sine = Wave(false), Vowel = Wave(true);
        private static readonly int[] Notes = { 0, 0, 3, 5, 5, 3, 0, -1, 0, 3, 5, 7, 5, 3, 0, -1 };
        private static readonly float[] Pitches = { 130.81f, 138.59f, 146.83f, 155.56f, 164.81f, 174.61f, 185f, 196f };
        private static readonly float[] Voices = { 0.974f, 0.991f, 1.005f, 1.018f, 1.031f, 1.493f, 1.994f, 2.032f };
        private readonly float[] _phase = new float[Voices.Length];
        private uint _noise = 0xD8458321;
        private float _low, _mid, _bright, _motion, _pitch, _drumPhase, _body, _snap, _level;
        private int _time, _reactionAge, _duration, _hitAge = Rate;
        private Reaction _reaction;
        private float _crowd, _chant, _drum;

        private static float[] Wave(bool vowel)
        {
            var wave = new float[Table];
            for (int i = 0; i < Table; i++)
            {
                double x = i * (2 * Math.PI / Table);
                wave[i] = (float)(vowel ? 0.34 * Math.Sin(x) + 0.36 * Math.Sin(2 * x) + 0.42 * Math.Sin(3 * x)
                    + 0.19 * Math.Sin(4 * x) + 0.14 * Math.Sin(6 * x) + 0.09 * Math.Sin(7 * x) : Math.Sin(x));
            }
            return wave;
        }

        public StadiumSynth(int crowd, int chant, int drum)
        {
            SetLevels(crowd, chant, drum);
            for (int i = 0; i < _phase.Length; i++) _phase[i] = i * 631 % Table;
        }

        public void SetLevels(int crowd, int chant, int drum)
        {
            if ((uint)crowd > 100 || (uint)chant > 100 || (uint)drum > 100)
                throw new ArgumentOutOfRangeException();
            _crowd = crowd / 100f;
            _chant = chant / 100f;
            _drum = drum / 100f;
        }

        public void React(Reaction cue, bool preview = false)
        {
            if ((uint)cue > (uint)Reaction.Goal) throw new ArgumentOutOfRangeException(nameof(cue));
            if (!preview && _reactionAge < _duration && (cue < _reaction || (cue == _reaction && _reactionAge < Rate / 4))) return;
            _reaction = cue;
            _reactionAge = 0;
            _duration = cue == Reaction.Goal ? 3 * Rate : cue == Reaction.Shot ? Rate : Rate * 3 / 2;
        }

        public void Strike()
        {
            // Several sections can hit at once. Keep one transient and cap very dense rolls.
            if (_hitAge < Rate / 20) return;
            _hitAge = 0;
            _body = _snap = 1;
        }

        private float Choir(float frequency)
        {
            float sum = 0;
            for (int v = 0; v < _phase.Length; v++)
            {
                float p = _phase[v] + frequency * Voices[v] * (Table / (float)Rate);
                if (p >= Table) p -= Table;
                _phase[v] = p;
                sum += Vowel[(int)p];
            }
            return sum;
        }

        /// <summary>Add to the final mono stream. The caller owns pause and master volume.</summary>
        public void Mix(Span<float> samples, int volume)
        {
            if ((uint)volume > 100) throw new ArgumentOutOfRangeException(nameof(volume));
            if (volume == 0 || (_crowd == 0 && _chant == 0 && _drum == 0)) return;
            float gain = volume / 100f;
            for (int i = 0; i < samples.Length; i++)
            {
                // Three bands of filtered noise and a slowly varying swell under the voices.
                _noise ^= _noise << 13;
                _noise ^= _noise >> 17;
                _noise ^= _noise << 5;
                float noise = (_noise >> 8) * (2f / 16777216) - 1;
                _low += 0.034f * (noise - _low);
                _mid += 0.154f * (noise - _mid);
                _bright += 0.38f * (noise - _bright);
                _motion += 0.00009f * (noise - _motion);
                float rise = 0;
                if (_reactionAge < _duration)
                {
                    float age = _reactionAge++ / (float)_duration;
                    rise = Math.Min(1, age * 12) * (1 - age);
                }
                float emphasis = _reaction == Reaction.Goal ? 1f : _reaction == Reaction.Shot ? 0.34f : 0.62f;
                _level += 0.001f * (rise * emphasis - _level);
                float roar = (_mid - _low) * (0.13f + _motion * 3 + _level * 0.64f) +
                    (_bright - _mid) * (0.035f + _level * 0.28f);
                int beat = _time / Beat;
                int note = beat < Notes.Length ? Notes[beat] : -1;
                float part = (_time % Beat) / (float)Beat;
                // Two groups answer each other, then leave room for the music.
                float gate = note < 0 ? 0 : Math.Min(1, part * 12) * Math.Min(1, (1 - part) * 4);
                float target = Pitches[Math.Max(0, note)];
                if (_level > 0.02f)
                    target = _reaction == Reaction.Post ? 127 + _level * 124 : _reaction == Reaction.Save ?
                        164 + _level * 38 : 167 + _level * 72;
                _pitch += 0.0012f * (target - _pitch);
                float voices = Choir(Math.Max(0, _pitch + _motion * 180));
                float sample = _crowd * (roar + voices * _level * 0.038f)
                    + _chant * voices * gate * 0.036f * (1 - _level);
                if (_hitAge < Rate / 3)
                {
                    _drumPhase += (83 + 98 * _snap) * (Table / (float)Rate);
                    if (_drumPhase >= Table) _drumPhase -= Table;
                    sample += _drum * (0.27f * Sine[(int)_drumPhase] * _body + 0.11f * noise * _snap);
                    _body *= 0.99954f;
                    _snap *= 0.995f;
                    _hitAge++;
                }
                if (++_time == Beat * 24) _time = 0;
                samples[i] = Math.Max(-1f, Math.Min(1f, samples[i] + gain * sample));
            }
        }
    }
}
