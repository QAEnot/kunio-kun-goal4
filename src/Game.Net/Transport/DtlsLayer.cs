using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Kunio.Game.Net.Authentication;
using LiteNetLib;
using LiteNetLib.Layers;
using Org.BouncyCastle.Tls;
using Org.BouncyCastle.Tls.Crypto.Impl.BC;

namespace Kunio.Game.Net.Transport
{
    /// <summary>One DTLS session per UDP endpoint, below LiteNetLib fragmentation, retries and ordering.
    /// The socket thread verifies cookies before allocating a bounded handshake worker. Established sessions
    /// process exactly one datagram at a time. No game data is accepted or sent before Finished.</summary>
    internal sealed class DtlsLayer : PacketLayerBase, IDisposable
    {
        private const int TimeoutMs = 5000, MaxPending = 16, MaxSessions = 96;
        private const int Suite = CipherSuite.TLS_ECDHE_PSK_WITH_CHACHA20_POLY1305_SHA256;
        private static readonly byte[] Identity = { 75, 78, 49 };
        private readonly Func<RoomKey> _key;
        internal InviteBook? Invitations { get; set; }
        internal RoomKey? Ticket(IPEndPoint remote)
        {
            lock (_links) return _links.TryGetValue(Address(remote), out var link) ? link.Ticket : null;
        }
        private readonly DtlsVerifier? _verifier;
        private readonly Action<IPEndPoint, byte[]> _send;
        private readonly Dictionary<IPEndPoint, Link> _links = new Dictionary<IPEndPoint, Link>();
        private readonly AttemptLimiter _failures = new AttemptLimiter();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private int _pending;
        private bool _disposed;
        private long _nextSweep;
        private Link? _client;
        internal bool Ready => _client?.Tls != null;
        internal bool Failed => _client?.Closed == true;

        // Record header plus authentication tag. Reserve a little extra for MTU alignment.
        internal DtlsLayer(bool server, Func<RoomKey> key, Action<IPEndPoint, byte[]> send) : base(32)
        {
            _key = key;
            _send = send;
            if (server) _verifier = new DtlsVerifier(new BcTlsCrypto());
        }

        // Handshake datagrams must use the same UDP socket. SendUnconnectedMessage invokes this
        // layer synchronously. Replace its temporary framing with the exact DTLS record.
        [ThreadStatic] private static byte[]? _record;
        internal static void SendRecord(NetManager manager, IPEndPoint remote, byte[] record)
        {
            _record = record;
            try { manager.SendUnconnectedMessage(record, remote); }
            finally { _record = null; }
        }

        internal void Begin(IPEndPoint remote)
        {
            lock (_links) _client = Start(Address(remote), null);
        }

        private Link Start(IPEndPoint remote, DtlsRequest? request)
        {
            var endpoint = new IPEndPoint(remote.Address, remote.Port);
            var link = new Link(bytes => _send(endpoint, bytes)) { LastSeen = _clock.ElapsedMilliseconds };
            _links.Add(endpoint, link);
            RoomKey key = _key();
            _pending++;
            Task.Factory.StartNew(() =>
            {
                try
                {
                    var tls = request == null
                        ? new DtlsClientProtocol().Connect(new Client(key), link)
                        : new DtlsServerProtocol().Accept(new Server(new Keys(key, Invitations, link)), link, request);
                    lock (link)
                    {
                        link.HandshakeDone();
                        link.Tls = tls;
                    }
                }
                catch (Exception e) when (TransportError(e)) { link.Close(); }
                finally
                {
                    lock (_links)
                    {
                        _pending--;
                        if (link.Tls == null)
                        {
                            link.Close();
                            if (!_disposed && request != null)
                                _failures.Fail(endpoint.Address.ToString(), _clock.ElapsedMilliseconds);
                        }
                    }
                }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            return link;
        }

        private static bool TransportError(Exception e) => e is IOException || e is SocketException ||
            e is InvalidOperationException || e is ArgumentException || e is Org.BouncyCastle.Crypto.CryptoException;

        internal void Forget(IPEndPoint remote)
        {
            lock (_links)
            {
                var endpoint = Address(remote);
                if (!_links.TryGetValue(endpoint, out var link)) return;
                _links.Remove(endpoint);
                link.Close();
            }
        }

        private void Sweep()
        {
            long now = _clock.ElapsedMilliseconds;
            if (now < _nextSweep) return;
            _nextSweep = now + 500;
            var expired = new List<IPEndPoint>();
            foreach (var pair in _links)
                if (pair.Value.Closed || now - pair.Value.LastSeen > 30000) expired.Add(pair.Key);
            foreach (var endpoint in expired)
            {
                _links[endpoint].Close();
                _links.Remove(endpoint);
            }
        }

        private static IPEndPoint Address(IPEndPoint ep) => new IPEndPoint(
            ep.Address.IsIPv4MappedToIPv6 ? ep.Address.MapToIPv4() : ep.Address, ep.Port);

        public override void ProcessInboundPacket(ref IPEndPoint endPoint, ref byte[] data, ref int length)
        {
            int size = length;
            length = 0;
            if (size < 13 || size > Link.Capacity) return;
            var endpoint = Address(endPoint);
            Link link;
            try
            {
                lock (_links)
                {
                    if (_disposed) return;
                    Sweep();
                    if (!_links.TryGetValue(endpoint, out link!))
                    {
                        if (_verifier == null || data[0] != ContentType.handshake || _pending >= MaxPending ||
                            _links.Count >= MaxSessions || _failures.Blocked(endpoint.Address.ToString(), _clock.ElapsedMilliseconds)) return;
                        var sender = new Sender(bytes => _send(endpoint, bytes));
                        var request = _verifier.VerifyRequest(System.Text.Encoding.ASCII.GetBytes(endpoint.ToString()),
                            data, 0, size, sender);
                        if (request != null) Start(endpoint, request);
                        return;
                    }
                }
                lock (link)
                {
                    if (link.Closed) return;
                    if (link.Tls == null)
                    {
                        link.Enqueue(data.AsSpan(0, size).ToArray());
                        return;
                    }
                    link.Input = data.AsSpan(0, size).ToArray();
                    int count = link.Tls.Receive(data, 0, data.Length, 1);
                    link.Input = null;
                    if (count <= 0) return;
                    link.LastSeen = _clock.ElapsedMilliseconds;
                    length = count;
                }
            }
            catch (Exception e) when (TransportError(e)) { length = 0; }
        }

        public override void ProcessOutBoundPacket(ref IPEndPoint endPoint, ref byte[] data, ref int offset, ref int length)
        {
            if (_record != null)
            {
                _record.CopyTo(data, 0);
                offset = 0;
                length = _record.Length;
                return;
            }
            int count = length;
            length = 0;
            Link link;
            lock (_links)
                if (_disposed || !_links.TryGetValue(Address(endPoint), out link!)) return;
            lock (link)
            {
                if (link.Tls == null || link.Closed) return;
                try
                {
                    link.Capture = true;
                    link.Tls.Send(data, offset, count);
                    if (link.Output == null) return;
                    if (data.Length < link.Output.Length) data = new byte[link.Output.Length];
                    link.Output.CopyTo(data, 0);
                    offset = 0;
                    length = link.Output.Length;
                }
                catch (Exception e) when (TransportError(e)) { link.Close(); }
                finally { link.Capture = false; link.Output = null; }
            }
        }

        public void Dispose()
        {
            lock (_links)
            {
                _disposed = true;
                foreach (var link in _links.Values) link.Close();
                _links.Clear();
            }
        }

        // Include Span overloads for the .NET 6+ Bouncy Castle assembly loaded by .NET 8 consumers.
        private class Sender : DatagramSender
        {
            internal const int Capacity = 1536;
            private readonly Action<byte[]> _write;
            internal Sender(Action<byte[]> write) => _write = write;
            public int GetSendLimit() => Capacity;
            public void Send(byte[] buf, int off, int len) => Send(buf.AsSpan(off, len));
            public virtual void Send(ReadOnlySpan<byte> buffer) => _write(buffer.ToArray());
        }

        private class Link : Sender, DatagramTransport
        {
            private readonly BlockingCollection<byte[]> _queue = new BlockingCollection<byte[]>(16);
            internal RoomKey? Ticket;
            internal volatile DtlsTransport? Tls;
            private long _lastSeen;
            internal long LastSeen
            {
                get => Interlocked.Read(ref _lastSeen);
                set => Interlocked.Exchange(ref _lastSeen, value);
            }
            internal volatile bool Closed;
            internal byte[]? Input, Output;
            internal bool Capture;
            internal Link(Action<byte[]> send) : base(send) { }
            internal void Enqueue(byte[] packet) => _queue.TryAdd(packet);
            internal void HandshakeDone() { while (_queue.TryTake(out _)) { } }
            public int GetReceiveLimit() => Capacity;
            public int Receive(byte[] buf, int off, int len, int waitMillis) => Receive(buf.AsSpan(off, len), waitMillis);
            public virtual int Receive(Span<byte> buffer, int waitMillis)
            {
                if (Closed) throw new IOException("Session closed.");
                byte[]? packet = Input;
                Input = null;
                if (packet == null && (Tls != null || !_queue.TryTake(out packet, Math.Min(TimeoutMs, waitMillis)))) return -1;
                if (packet.Length > buffer.Length) return -1;
                packet.AsSpan().CopyTo(buffer);
                return packet.Length;
            }
            public override void Send(ReadOnlySpan<byte> buffer)
            {
                if (Closed) throw new IOException("Session closed.");
                if (Capture) Output = buffer.ToArray();
                else base.Send(buffer);
            }
            public void Close() { Closed = true; _queue.CompleteAdding(); }
        }

        private sealed class Client : PskTlsClient
        {
            internal Client(RoomKey key) : base(new BcTlsCrypto(), key.TicketId == null ? Identity :
                System.Text.Encoding.ASCII.GetBytes("KN2" + key.TicketId), key.CopyForDtls()) { }
            protected override ProtocolVersion[] GetSupportedVersions() => new[] { ProtocolVersion.DTLSv12 };
            protected override int[] GetSupportedCipherSuites() => new[] { Suite };
            public override int GetHandshakeTimeoutMillis() => TimeoutMs;
        }

        private sealed class Server : PskTlsServer
        {
            internal Server(Keys keys) : base(new BcTlsCrypto(), keys) { }
            protected override ProtocolVersion[] GetSupportedVersions() => new[] { ProtocolVersion.DTLSv12 };
            protected override int[] GetSupportedCipherSuites() => new[] { Suite };
            public override int GetHandshakeTimeoutMillis() => TimeoutMs;
        }

        private sealed class Keys : TlsPskIdentityManager
        {
            private readonly RoomKey _key;
            private readonly InviteBook? _invitations;
            private readonly Link _link;
            internal Keys(RoomKey key, InviteBook? invitations, Link link)
            {
                _key = key;
                _invitations = invitations;
                _link = link;
            }
            public byte[] GetHint() => Array.Empty<byte>();
            public byte[] GetPsk(byte[] identity)
            {
                if (identity.AsSpan().SequenceEqual(Identity)) return _key.CopyForDtls();
                if (identity.Length != 11 || _invitations == null) return null!;
                string name = System.Text.Encoding.ASCII.GetString(identity);
                if (!name.StartsWith("KN2", StringComparison.Ordinal)) return null!;
                _link.Ticket = _invitations.Lookup(name.Substring(3));
                return _link.Ticket?.CopyForDtls() ?? null!;
            }
        }
    }
}
