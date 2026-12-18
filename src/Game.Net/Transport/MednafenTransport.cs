using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Transport
{
    /// <summary>Experimental native rooms over Mednafen-Server. The host runs ServerCore
    /// with an optional local player. Each remote participant opens one TCP connection.</summary>
    public sealed class MednafenTransport : ITransport
    {
        public const int DefaultPort = 4046;
        private const int Local = 1;
        private readonly MednafenIdentity _identity;
        private readonly MednafenWire _wire;
        private readonly LocalEndpoint? _local;
        private readonly bool _hosting;
        private readonly HashSet<int> _members = new HashSet<int>();
        private MednafenBroadcast? _broadcast;
        private long _echoAt;
        private bool _awaitingEcho;
        private volatile int _relayRtt = -1, _late;
        public int RelayRtt => _relayRtt;
        public int LateInputs => _late;
        public string? Failure => _failure;
        public bool Ready => _joined && !_disposed;
        private readonly Dictionary<int, MednafenSession> _links = new Dictionary<int, MednafenSession>();
        private readonly Dictionary<ulong, int> _routes = new Dictionary<ulong, int>();
        private readonly Dictionary<string, int> _players = new Dictionary<string, int>();
        private readonly Queue<int> _closed = new Queue<int>();
        private readonly Stopwatch _time = Stopwatch.StartNew();
        private int _next = Local;
        private long _lastHostMessage;
        private bool _joined, _disposed;
        private string? _failure;

        public static MednafenTransport Host(string address, int port, string key, string password = "") =>
            new MednafenTransport(address, port, key, password, true);

        public static MednafenTransport Dedicated(string address, int port, string key, string password = "") =>
            new MednafenTransport(address, port, key, password, true, dedicated: true);

        public static MednafenTransport Connect(string address, int port, string key, string password = "") =>
            new MednafenTransport(address, port, key, password, false);

        public ITransport LocalClient => _local ?? throw new InvalidOperationException("Only a host has a local client.");

        private MednafenTransport(string address, int port, string key, string password, bool hosting, bool dedicated = false)
        {
            if (string.IsNullOrWhiteSpace(address) || string.IsNullOrWhiteSpace(key) || port < 1 || port > 65535)
                throw new ArgumentException("Expected a Mednafen address, port and room key.");
            _hosting = hosting;
            if (hosting && !dedicated) _local = new LocalEndpoint();
            _identity = new MednafenIdentity(key, hosting);
            try { _wire = new MednafenWire(address, port, _identity, password); }
            catch { _identity.Dispose(); throw; }
        }

        public event Action<int>? Connected;
        public event Action<int, string>? Disconnected;
        public event Action<int, int, ReadOnlyMemory<byte>>? Received;

        public string? Address(int peer) => peer == Local && _local != null ? "local"
            : _links.TryGetValue(peer, out var link) ? "mednafen-" + link.Id.ToString("x16") : null;

        public void Send(int peer, int channel, ReadOnlySpan<byte> data)
        {
            if (_disposed || _failure != null || data.IsEmpty) return;
            Channels.Check(channel);
            if (data.Length > MessageCodec.MaxSize) throw new ArgumentException("Message too long.", nameof(data));
            if (peer == Local && _local != null)
            {
                if (!_local.ToClient.TryAdd((channel, data.ToArray()))) _failure = "net.med.busy";
            }
            else if (_links.TryGetValue(peer, out var link))
            {
                if (!_wire.Enqueue(link.Packet(channel, data))) _failure = "net.med.busy";
            }
        }

        internal void Confirm(ICollection<int> peers, ReadOnlySpan<byte> data, int late)
        {
            if (_disposed || !_hosting || _failure != null) return;
            _late = late;
            if (_local != null && peers.Contains(Local)) Send(Local, Channels.Unreliable, data);
            if (!_members.SetEquals(peers))
            {
                _members.Clear();
                _members.UnionWith(peers);
                _broadcast?.Dispose();
                _broadcast = null;
                if (_members.Count == 0 || (_members.Count == 1 && _members.Contains(Local))) return;
                _broadcast = MednafenBroadcast.Create(out byte[] keys);
                try
                {
                    foreach (int peer in peers)
                        if (_links.TryGetValue(peer, out var link) &&
                            !_wire.Enqueue(link.Packet(MednafenBroadcast.KeysChannel, keys))) _failure = "net.med.busy";
                }
                finally { CryptographicOperations.ZeroMemory(keys); }
            }
            if (_broadcast != null && !_wire.Enqueue(_broadcast.Packet(data, late))) _failure = "net.med.busy";
        }

        public void Poll()
        {
            if (_disposed) return;
            if ((!_joined || !_hosting) && _time.ElapsedMilliseconds - _lastHostMessage >= 8000)
                _failure ??= "net.med.timeout";
            if (_failure == null)
            {
                try
                {
                    _wire.Poll(OnFrame);
                    if (_joined && _time.ElapsedMilliseconds - _echoAt >= (_awaitingEcho ? 4000 : 1000))
                    {
                        if (_awaitingEcho) _relayRtt = -1;
                        _echoAt = _time.ElapsedMilliseconds;
                        var echo = new byte[13];
                        echo[0] = 0x94;
                        echo[1] = 8;
                        BinaryPrimitives.WriteInt64LittleEndian(echo.AsSpan(5), _echoAt);
                        _awaitingEcho = _wire.Enqueue(echo);
                    }
                    if (_local != null && _joined)
                        while (_local.ToHost.TryTake(out var m)) Received?.Invoke(Local, m.Channel, m.Data);
                    _wire.Flush();
                }
                catch (SocketException) { _failure ??= _joined ? "net.med.lost" : "net.med.server"; }
                catch (ArgumentException) when (!_joined) { _failure = "net.med.address"; }
                catch (TimeoutException) { _failure = "net.med.timeout"; }
                catch (FormatException) { _failure = "net.med.protocol"; }
            }
            while (_closed.Count > 0) Disconnected?.Invoke(_closed.Dequeue(), "net.med.lost");
            if (_failure == null) return;

            if (_local != null) _local.Failed = _failure;
            else if (!_hosting) Disconnected?.Invoke(_joined ? Local : -1, _failure);
            Dispose();
        }

        private void OnFrame(byte command, ReadOnlySpan<byte> body)
        {
            if (_failure != null) return;
            switch (command)
            {
                case 0: case 0x81: return;  // port sample and emulator state request, handled by our own Start/State
                case 0x94:
                    if (_awaitingEcho && body.Length == 8 && BinaryPrimitives.ReadInt64LittleEndian(body) == _echoAt)
                    {
                        _awaitingEcho = false;
                        _relayRtt = (int)(_time.ElapsedMilliseconds - _echoAt);
                    }
                    return;
                case 0x90: case 0x93:
                    if (!_joined) _failure = "net.med.refused";
                    return;
                case 0xa0: case 0xa1: case 0xb0:
                    if (body.Length < 8 || body.Length > 158) throw new FormatException("Invalid player announcement.");
                    string name = Encoding.ASCII.GetString(body.Slice(8));
                    if (command == 0xb0)
                    {
                        if (_joined || name != _identity.Name || BinaryPrimitives.ReadUInt32LittleEndian(body) != 0)
                        { _failure = "net.med.protocol"; return; }
                        if (!_hosting && !_links.ContainsKey(Local)) { _failure = "net.med.absent"; return; }
                        _joined = true;
                        _lastHostMessage = _time.ElapsedMilliseconds;
                        if (!_hosting || _local != null) Connected?.Invoke(Local);
                        if (_local != null) _local.Ready = true;
                    }
                    else if (command == 0xa0) Announce(name);
                    else if (_players.TryGetValue(name, out int peer)) Remove(peer);
                    return;
                case 0x80:
                    if (!_joined || body.Length < MednafenSession.Overhead) return;
                    if (body[8] == MednafenBroadcast.Direction)
                    {
                        if (!_hosting && _broadcast?.Read(body) is byte[] plain)
                        {
                            _lastHostMessage = _time.ElapsedMilliseconds;
                            _late = BinaryPrimitives.ReadInt32LittleEndian(plain);
                            Received?.Invoke(Local, Channels.Unreliable, plain.AsMemory(4));
                        }
                        return;
                    }
                    if (body.Length > MessageCodec.MaxSize + MednafenSession.Overhead ||
                        !_routes.TryGetValue(BinaryPrimitives.ReadUInt64LittleEndian(body), out int from)) return;
                    byte[]? data = _links[from].Read(body);
                    if (data == null) return;
                    if (data.Length == 0) { Remove(from); return; }
                    if (!_hosting) _lastHostMessage = _time.ElapsedMilliseconds;
                    if (body[9] == MednafenBroadcast.KeysChannel)
                    {
                        _broadcast?.Dispose();
                        _broadcast = MednafenBroadcast.Open(data);
                        CryptographicOperations.ZeroMemory(data);
                        if (_broadcast == null) _failure = "net.med.protocol";
                        return;
                    }
                    Received?.Invoke(from, body[9], data);
                    return;
                case 0x43: case 0xb1: case 0xb8:
                    // Renaming or assigning controllers changes the negotiated identity or TCP record size.
                    _failure = "net.med.protocol";
                    return;
            }
        }

        private void Announce(string name)
        {
            if (_players.ContainsKey(name)) return;
            if (_hosting && !_joined)
            {
                // A second host sees the existing authority in the initial roster.
                using var previous = _identity.Open(name, remoteHost: true);
                if (previous != null) _failure = "net.med.taken";
                return;
            }
            if (!_hosting && (_joined || _links.Count > 0)) return;
            MednafenSession? link = _identity.Open(name, remoteHost: !_hosting);
            if (link == null) return;
            if (_routes.ContainsKey(link.Id) || _links.Count >= 31) { link.Dispose(); return; }
            int peer = _hosting ? ++_next : Local;
            _players.Add(name, peer);
            _links.Add(peer, link);
            _routes.Add(link.Id, peer);
            if (_hosting) Connected?.Invoke(peer);
        }

        public void Disconnect(int peer)
        {
            if (_disposed) return;
            if (peer == Local && _local != null) { _local.Failed = "net.med.lost"; return; }
            if (!_links.TryGetValue(peer, out var link)) return;
            _wire.Enqueue(link.Packet(Channels.Reliable, ReadOnlySpan<byte>.Empty));
            Remove(peer);
        }

        private void Remove(int peer)
        {
            if (!_hosting) { _failure ??= "net.med.left"; return; }
            MednafenSession link = _links[peer];
            _routes.Remove(link.Id);
            _links.Remove(peer);
            foreach (var pair in _players)
                if (pair.Value == peer) { _players.Remove(pair.Key); break; }
            link.Dispose();
            _closed.Enqueue(peer);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { _wire.Flush(); }
            catch (SocketException) { }
            _wire.Dispose();
            _identity.Dispose();
            _broadcast?.Dispose();
            foreach (var link in _links.Values) link.Dispose();
            _links.Clear();
            if (_local != null) _local.Failed ??= "net.med.left";
        }

        // Cross the server thread boundary without making the host round-trip through the relay.
        private sealed class LocalEndpoint : ITransport
        {
            public readonly BlockingCollection<(int Channel, byte[] Data)> ToClient = new BlockingCollection<(int, byte[])>(512);
            public readonly BlockingCollection<(int Channel, byte[] Data)> ToHost = new BlockingCollection<(int, byte[])>(512);
            public volatile bool Ready;
            public volatile string? Failed;
            private bool _connected, _done;
            public event Action<int>? Connected;
            public event Action<int, string>? Disconnected;
            public event Action<int, int, ReadOnlyMemory<byte>>? Received;
            public string Address(int peer) => "local";
            public void Send(int peer, int channel, ReadOnlySpan<byte> data)
            {
                if (!_done && !ToHost.TryAdd((channel, data.ToArray()))) Failed = "net.med.busy";
            }

            public void Poll()
            {
                if (_done) return;
                if (Ready && !_connected) { _connected = true; Connected?.Invoke(Local); }
                while (ToClient.TryTake(out var m)) Received?.Invoke(Local, m.Channel, m.Data);
                if (Failed is { } why)
                {
                    _done = true;
                    Disconnected?.Invoke(_connected ? Local : -1, why);
                }
            }

            public void Disconnect(int peer) => _done = true;
            public void Dispose() => _done = true;
        }
    }
}
