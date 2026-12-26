using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Kunio.Game.Audio
{
    /// <summary>A local NSF stream. The game never waits for a file, decoder, pipe or process exit.</summary>
    public sealed class IsolatedNsf : IDisposable
    {
        public const int BlockSamples = 1024;
        // Bound both the PCM lead and the number of helpers during rapid cursor changes.
        private static readonly SemaphoreSlim Slots = new SemaphoreSlim(2);
        private readonly BlockingCollection<byte[]> _audio = new BlockingCollection<byte[]>(8);
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private byte[]? _block;
        private int _index;
        private readonly Stopwatch _startup = Stopwatch.StartNew();
        private volatile bool _failed, _received;
        // Also bound the wait for a disk read or a free slot before the pipe watchdog starts.
        public bool Failed => _failed || (!_received && !_stop.IsCancellationRequested && _startup.ElapsedMilliseconds > 7000);
        public bool Ended => _block == null && _audio.IsCompleted;
        internal Task Completion { get; }

        public IsolatedNsf(ProcessStartInfo worker, Func<byte[]> read, int number, int seconds, bool loop)
        {
            worker.UseShellExecute = false;
            worker.CreateNoWindow = true;
            worker.RedirectStandardInput = true;
            worker.RedirectStandardOutput = true;
            Completion = Task.Run(() => Produce(worker, read, number, seconds, loop));
        }

        private async Task Produce(ProcessStartInfo worker, Func<byte[]> read, int number, int seconds, bool loop)
        {
            var token = _stop.Token;
            bool entered = false;
            try
            {
                // Debounce previews without blocking the game or spawning a helper per cursor repeat.
                await Task.Delay(60, token).ConfigureAwait(false);
                await Slots.WaitAsync(token).ConfigureAwait(false);
                entered = true;
                byte[] data = read();
                if (data.Length <= 128 || data.Length > 1048576) throw new InvalidDataException();
                token.ThrowIfCancellationRequested();
                using var process = Process.Start(worker) ?? throw new IOException();
                // A native hang must also be interruptible while blocked in a pipe read.
                using var watchdog = CancellationTokenSource.CreateLinkedTokenSource(token);
                using var registration = watchdog.Token.Register(() => { _ = Task.Run(() => Stop(process)); });
                try
                {
                    watchdog.CancelAfter(5000);
                    using (var input = new BinaryWriter(process.StandardInput.BaseStream))
                    {
                        input.Write(number);
                        input.Write(seconds);
                        input.Write(loop);
                        input.Write(data.Length);
                        input.Write(data);
                    }
                    using var output = process.StandardOutput.BaseStream;
                    while (true)
                    {
                        byte[] buffer = new byte[BlockSamples * sizeof(float)];
                        int offset = 0;
                        watchdog.CancelAfter(5000);
                        while (offset < buffer.Length)
                        {
                            int n = output.Read(buffer, offset, buffer.Length - offset);
                            if (n == 0)
                            {
                                if (offset != 0 || loop || !process.WaitForExit(1000) || process.ExitCode != 0)
                                    throw new InvalidDataException();
                                return;
                            }
                            offset += n;
                        }
                        // A full queue while the game is paused is normal.
                        watchdog.CancelAfter(Timeout.Infinite);
                        _audio.Add(buffer, watchdog.Token);
                        _received = true;
                    }
                }
                finally { Stop(process); }
            }
            catch (Exception) { _failed = !token.IsCancellationRequested; }
            finally
            {
                if (entered) Slots.Release();
                _audio.CompleteAdding();
            }
        }

        private static void Stop(Process process)
        {
            try { if (!process.HasExited) process.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        /// <summary>Read available PCM only. A pending decoder is never polled synchronously.</summary>
        public bool Mix(Span<float> output, float gain)
        {
            int done = 0;
            while (done < output.Length)
            {
                if (_block == null && !_audio.TryTake(out _block)) break;
                var samples = MemoryMarshal.Cast<byte, float>(_block.AsSpan());
                int n = Math.Min(output.Length - done, samples.Length - _index);
                for (int i = 0; i < n; i++)
                {
                    float sample = samples[_index + i];
                    if (float.IsFinite(sample)) output[done + i] = Math.Clamp(output[done + i] + sample * gain, -1, 1);
                }
                done += n;
                _index += n;
                if (_index == samples.Length) { _block = null; _index = 0; }
            }
            return done > 0;
        }

        public void Dispose() => _stop.Cancel();
    }
}
