using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Transport;
using Kunio.Game.Net.Update;

namespace Kunio.Game.Net.Server
{
    /// <summary>
    /// The in-client host ticks ServerCore on its own thread. The local client joins over UDP loopback
    /// or, in Mednafen mode, through the relay's local endpoint.
    /// </summary>
    public sealed class ServerThread : IDisposable
    {
        private readonly ITransport _transport;
        private readonly ServerCore _core;
        private readonly Thread _thread;
        private readonly ConcurrentQueue<string> _log = new ConcurrentQueue<string>();
        private readonly ConcurrentQueue<UpdateStore> _lateUpdates = new ConcurrentQueue<UpdateStore>();   // E30.q
        private volatile bool _stop;
        private volatile bool _closed;

        private ServerThread(ITransport transport, ServerCore core, int port)
        {
            Port = port;
            _transport = transport;
            _core = core;
            _core.Log += line => _log.Enqueue(line);
            _core.RoomClosed += () => _closed = true;
            _thread = new Thread(Run) { IsBackground = true, Name = "Kunio server" };
        }

        /// <summary>Listens on <paramref name="port"/> (0: a free port, see <see cref="Port"/>) and starts the thread. The options'
        /// <see cref="ServerOptions.Clock"/> is replaced by this thread's stopwatch.</summary>
        public static ServerThread Start(int port, Func<Func<long>, ServerOptions> options, MednafenTransport? relay = null)
        {
            if (options is null) throw new ArgumentNullException(nameof(options));
            Stopwatch watch = Stopwatch.StartNew();
            ServerOptions o = options(() => watch.ElapsedMilliseconds);
            ITransport transport = (ITransport?)relay ?? LiteNetTransport.Listen(port, () => o.Key);
            try
            {
                var server = new ServerThread(transport, new ServerCore(transport, o),
                    transport is LiteNetTransport udp ? udp.LocalPort : port);
                server._thread.Start();
                return server;
            }
            catch { transport.Dispose(); throw; }
        }

        public int Port { get; }
        public MednafenTransport? Relay => _transport as MednafenTransport;

        /// <summary>The room closed (everybody gone, E5.q) or <see cref="Dispose"/> ran.</summary>
        public bool Closed => _closed;

        /// <summary>Hashes of the server's confirmed states (step, hash), raised on the server thread.</summary>
        public event Action<int, ulong>? Hashed
        {
            add => _core.Hashed += value;
            remove => _core.Hashed -= value;
        }

        public bool TryTakeLog(out string line)
        {
            bool taken = _log.TryDequeue(out string? l);
            line = l ?? "";
            return taken;
        }

        /// <summary>A line for the owner's log, from any thread (after the core's lines queued so far).</summary>
        public void Note(string line) => _log.Enqueue(line);

        /// <summary>E30.q: hands the room its packages from any thread (the listen server's own install, deflated in the background);
        /// <see cref="ServerCore.SetUpdates"/> runs on the server thread before its next tick. <paramref name="lines"/> go to the log
        /// first. The caller keeps the store and disposes it after <see cref="Dispose"/>; after Dispose nothing is applied.</summary>
        public void SetUpdates(UpdateStore store, IEnumerable<string>? lines = null)
        {
            if (store is null) throw new ArgumentNullException(nameof(store));
            if (lines != null) foreach (string line in lines) _log.Enqueue(line);
            _lateUpdates.Enqueue(store);
        }

        /// <summary>Stops the room: Leave(ServerShutdown) to everybody, about a second for it to go out, then the port closes.</summary>
        public void Dispose()
        {
            if (_stop) return;
            _stop = true;
            _thread.Join();
            _transport.Dispose();
            _closed = true;
        }

        private void Run()
        {
            while (!_stop)
            {
                while (_lateUpdates.TryDequeue(out UpdateStore? store))               // E30.q: on this thread, between ticks
                {
                    try { _core.SetUpdates(store); }
                    catch (InvalidOperationException e) { _log.Enqueue("update: " + e.Message); }
                }

                _core.Tick();
                Thread.Sleep(1);
            }

            if (Relay?.Automatic == true)
            {
                // Closing the authority socket triggers the relay's ordered departure event.
                // ServerShutdown would tell the remaining clients to discard their match.
                _core.Dispose();
                return;
            }
            _core.Shutdown();
            var linger = Stopwatch.StartNew();
            while (linger.ElapsedMilliseconds < ServerHandshake.LingerMs + 200)
            {
                _core.Tick();
                Thread.Sleep(1);
            }

            _core.Dispose();
        }
    }
}
