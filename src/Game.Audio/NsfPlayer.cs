using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Kunio.Game.Audio
{
    /// <summary>Windows x64 libgme. NSF track numbers exposed to the editor are one-based.</summary>
    public sealed class NsfPlayer : SafeHandleZeroOrMinusOneIsInvalid
    {
        public const string Library = "kunio-gme";
        public const int Rate = 48000;
        private readonly int _index;
        private readonly bool _loop;
        private readonly int _seconds;
        private short[] _pcm = Array.Empty<short>();

        public NsfPlayer(byte[] data, int number, bool loop = true, int seconds = 180) : base(true)
        {
            if (data.Length <= 128 || data.Length > 1048576 || data[0] != 'N' || data[1] != 'E'
                || data[2] != 'S' || data[3] != 'M' || data[4] != 26 || data[5] != 1)
                throw new InvalidDataException("Expected an NSF v1 file up to 1 MiB.");
            if (number < 1 || number > data[6] || seconds < 1 || seconds > 3600)
                throw new ArgumentOutOfRangeException(nameof(number));
            _index = number - 1;
            _loop = loop;
            _seconds = seconds;
            Check(gme_open_data(data, data.Length, out IntPtr p, Rate));
            SetHandle(p);
            try { Start(); }
            catch { Dispose(); throw; }
        }

        private void Start()
        {
            Check(gme_start_track(this, _index));
            if (!_loop) gme_set_fade_msecs(this, _seconds * 1000, 1000);
        }

        public bool Ended => !_loop && gme_track_ended(this) != 0;

        public void Mix(Span<float> output, float volume)
        {
            if (gme_track_ended(this) != 0)
            {
                if (!_loop) return;
                Start();
            }
            int n = checked(output.Length * 2);
            if (_pcm.Length < n) _pcm = new short[Math.Max(2048, n)];
            Check(gme_play(this, n, _pcm));
            for (int i = 0; i < output.Length; i++)
                output[i] = Math.Clamp(output[i] + (_pcm[2*i] + _pcm[2*i+1]) * (volume / 65536f), -1f, 1f);
        }

        private static void Check(IntPtr error)
        {
            if (error != IntPtr.Zero) throw new InvalidDataException(Marshal.PtrToStringAnsi(error));
        }

        protected override bool ReleaseHandle() { gme_delete(handle); return true; }

        [DllImport(Library)] private static extern IntPtr gme_open_data(byte[] data, int size, out IntPtr player, int rate);
        [DllImport(Library)] private static extern IntPtr gme_start_track(NsfPlayer player, int track);
        [DllImport(Library)] private static extern IntPtr gme_play(NsfPlayer player, int count, [Out] short[] output);
        [DllImport(Library)] private static extern int gme_track_ended(NsfPlayer player);
        [DllImport(Library)] private static extern void gme_set_fade_msecs(NsfPlayer player, int start, int duration);
        [DllImport(Library)] private static extern void gme_delete(IntPtr player);
    }
}
