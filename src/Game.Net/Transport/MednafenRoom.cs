using System;
using Kunio.Game.Net.Server;

namespace Kunio.Game.Net.Transport
{
    /// <summary>One Play action. Join a running room or become its listen server.
    /// Simultaneous creators back off and check the roster again.</summary>
    public sealed class MednafenRoom : ITransport
    {
        private readonly string _address, _key, _password;
        private readonly int _port;
        private readonly Func<Func<long>, ServerOptions> _options;
        private MednafenIdentity? _candidate;
        private ITransport _endpoint = null!;
        private readonly bool _canCreate;
        private bool _disposed, _connected, _handoffStarted;
        private string? _retry;
        private int _collisions;
        private long _retryAt;
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private MednafenRecovery? _promote;
        public MednafenTransport Relay { get; private set; } = null!;
        public ServerThread? Host { get; private set; }
        public bool Migrating { get; private set; }
        internal string? Candidate => Host == null ? _candidate?.Name : null;
        internal Func<bool, MednafenRecovery?>? Handoff { get; set; }

        public MednafenRoom(string address, int port, string key, string password, bool canCreate,
            Func<Func<long>, ServerOptions> options)
        {
            _address = address;
            _key = key;
            _password = password;
            _port = port;
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _canCreate = canCreate;
            Join();
        }

        public event Action<int>? Connected;
        public event Action<int, string>? Disconnected;
        public event Action<int, int, ReadOnlyMemory<byte>>? Received;
        public string? Address(int peer) => _endpoint.Address(peer);

        private void Join()
        {
            Relay = MednafenTransport.Connect(_address, _port, _key, _password);
            _candidate ??= new MednafenIdentity(_key, host: true);
            Relay.ChangingHost = (name, seats, taken) =>
            {
                if (!_connected || Handoff == null) return;
                bool chosen = name == Candidate;
                _handoffStarted = true;
                Migrating = true;
                _connected = false;
                var recovery = Handoff(chosen);
                if (!chosen) return;
                if (recovery == null) { _retry = "net.med.left"; return; }
                recovery.LateInputs = Relay.LateInputs;
                recovery.Taken = taken;
                foreach (var seat in seats)
                {
                    if (seat.Key == Relay.Identity) recovery.LocalNumber = seat.Value;
                    else recovery.Seats.Add(seat.Key, seat.Value);
                }
                _promote = recovery;
            };
            Attach(Relay);
        }

        private void Create(MednafenRecovery? recovery)
        {
            Relay = new MednafenTransport(_address, _port, _key, _password, hosting: true, identity: _candidate)
            {
                Automatic = true,
                Recovery = recovery,
            };
            _candidate = null;
            Host = ServerThread.Start(_port, _options, Relay);
            Attach(Relay.LocalClient);
        }

        private void Attach(ITransport endpoint)
        {
            _endpoint = endpoint;
            endpoint.Connected += id =>
            {
                _connected = true;
                Migrating = false;
                Connected?.Invoke(id);
            };
            endpoint.Received += (id, channel, data) => Received?.Invoke(id, channel, data);
            endpoint.Disconnected += (id, reason) =>
            {
                if (!_connected && !_handoffStarted && reason == "net.med.absent" && _canCreate) _retry = reason;
                else if (!_connected && (reason == "net.med.taken" || reason == "net.med.left") && RetryLogin()) return;
                else Disconnected?.Invoke(id, reason);
            };
        }

        // Two provisional hosts can see one another and both withdraw. A probing
        // guest may already have sent Hello to one of them. Never retry a handoff.
        internal bool RetryLogin()
        {
            if (!_canCreate || _handoffStarted || ++_collisions > 4) return false;
            _connected = false;
            _retry = "net.med.taken";
            _retryAt = _clock.ElapsedMilliseconds + System.Security.Cryptography.RandomNumberGenerator.GetInt32(80, 400 * _collisions);
            return true;
        }

        public void Poll()
        {
            if (_disposed) return;
            if (_retry == null) _endpoint.Poll();
            if (_disposed || (_promote == null && _retry == null)) return;
            if (_clock.ElapsedMilliseconds < _retryAt) return;
            var recovery = _promote;
            string? why = _retry;
            _promote = null;
            _retry = null;
            _endpoint.Dispose();
            Host?.Dispose();
            Host = null;
            try
            {
                if (why == "net.med.taken") Join();
                else if (why == "net.med.left") Disconnected?.Invoke(-1, why);
                else Create(recovery);
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException ||
                e is System.Net.Sockets.SocketException || e is NotSupportedException)
            {
                Disconnected?.Invoke(-1, "net.med.lost");
            }
        }

        public void Send(int peer, int channel, ReadOnlySpan<byte> data) => _endpoint.Send(peer, channel, data);
        public void Disconnect(int peer) => _endpoint.Disconnect(peer);

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _endpoint.Dispose();
            Host?.Dispose();
            _candidate?.Dispose();
        }
    }
}
