using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Transport
{
    // Mednafen-Server 0.5.2 protocol 3. Use a single 4-byte dummy port, no local
    // controllers. Server frames are four value bytes followed by a command.
    internal sealed class MednafenWire : IDisposable
    {
        private const int MaxBody = MessageCodec.MaxSize + MednafenBroadcast.Overhead + 4;
        private const int MaxQueue = 512 * 1024;
        private readonly TcpClient _client = new TcpClient();
        private readonly Task _connecting;
        private Socket? _socket;
        private readonly Stopwatch _time = Stopwatch.StartNew();
        private long _lastFrame, _lastWrite;
        // First observations in ms from opening the wire. A listen server
        // can be polled by a different thread from the one reporting a failed wait.
        private volatile int _connectedMs = -1, _loginMs = -1, _receivedMs = -1;
        internal int ElapsedMs => (int)_time.ElapsedMilliseconds;
        internal string LoginProgress => $"tcp={_connectedMs} login={_loginMs} rx={_receivedMs}";
        private readonly byte[] _input = new byte[MaxBody + 5];
        private int _filled;
        private readonly Queue<byte[]> _output = new Queue<byte[]>();
        private int _queued, _offset;
        private bool _disposed;

        public MednafenWire(string address, int port, MednafenIdentity identity, string password)
        {
            Enqueue(Login(identity, password));
            _connecting = _client.ConnectAsync(address, port);
        }

        private static byte[] Login(MednafenIdentity identity, string password)
        {
            byte[] nick = Encoding.ASCII.GetBytes(identity.Name);
            byte[] app = Encoding.ASCII.GetBytes("Kunio Native Relay 2");
            var login = new byte[4 + 97 + nick.Length + app.Length];
            BinaryPrimitives.WriteInt32LittleEndian(login, login.Length - 4);
            Span<byte> payload = login.AsSpan(4);
            identity.GameId.CopyTo(payload);
            if (password.Length != 0)
            {
                // Optional legacy Mednafen server password, separate from the native room key.
                using var md5 = System.Security.Cryptography.MD5.Create();
                md5.ComputeHash(Encoding.UTF8.GetBytes(password)).CopyTo(payload.Slice(16));
            }
            payload[32] = 3;
            payload[33] = 1;
            BinaryPrimitives.WriteInt32LittleEndian(payload.Slice(36), app.Length);
            payload[48] = 4;
            payload[80] = 1;
            nick.CopyTo(payload.Slice(97));
            app.CopyTo(payload.Slice(97 + nick.Length));
            return login;
        }

        public bool Enqueue(byte[] packet)
        {
            if (_disposed || _queued + packet.Length > MaxQueue) return false;
            _output.Enqueue(packet);
            _queued += packet.Length;
            return true;
        }

        public void Flush()
        {
            if (_socket == null || _disposed) return;
            while (_output.Count > 0)
            {
                byte[] p = _output.Peek();
                int n = _socket.Send(p, _offset, p.Length - _offset, SocketFlags.None, out SocketError error);
                if (error == SocketError.WouldBlock) return;
                if (error != SocketError.Success || n == 0) throw new SocketException((int)error);
                _lastWrite = _time.ElapsedMilliseconds;
                _queued -= n;
                _offset += n;
                if (_offset != p.Length) return;
                _output.Dequeue();
                // The login is always the first packet, even when sent in pieces.
                if (_loginMs < 0) _loginMs = (int)_lastWrite;
                _offset = 0;
            }
        }

        public delegate void Frame(byte command, ReadOnlySpan<byte> payload);

        public void Poll(Frame receive)
        {
            if (_disposed) return;
            long now = _time.ElapsedMilliseconds;
            if (now - _lastFrame > 8000) throw new TimeoutException();
            if (_socket == null)
            {
                if (!_connecting.IsCompleted) return;
                _connecting.GetAwaiter().GetResult();
                _socket = _client.Client;
                _socket.NoDelay = true;
                _socket.Blocking = false;
                _connectedMs = ElapsedMs;
            }
            if (_output.Count == 0 && now - _lastWrite >= 2000) Enqueue(new byte[1]);
            Flush();
            // Bound the work on the simulation or UI thread, including a busy room.
            for (int batch = 0; batch < 32 && !_disposed; batch++)
            {
                int n = _socket.Receive(_input, _filled, _input.Length - _filled, SocketFlags.None, out SocketError error);
                if (error == SocketError.WouldBlock) return;
                if (error != SocketError.Success || n == 0) throw new SocketException((int)error);
                if (_receivedMs < 0) _receivedMs = ElapsedMs;
                _filled += n;
                int pos = 0;
                while (_filled - pos >= 5 && !_disposed)
                {
                    byte cmd = _input[pos + 4];
                    uint length = cmd < 0x80 ? 0 : BinaryPrimitives.ReadUInt32LittleEndian(_input.AsSpan(pos));
                    if (length > MaxBody) throw new FormatException("Oversized Mednafen frame.");
                    if (length + 5 > _filled - pos) break;
                    _lastFrame = now;
                    receive(cmd, _input.AsSpan(pos + 5, (int)length));
                    pos += (int)length + 5;
                }
                _filled -= pos;
                if (_filled != 0 && pos != 0) Buffer.BlockCopy(_input, pos, _input, 0, _filled);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _client.Dispose();
        }
    }
}
