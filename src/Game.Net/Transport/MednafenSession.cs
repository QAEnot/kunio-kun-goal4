using System;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Kunio.Game.Net.Transport
{
    // All Mednafen participants receive every LOADSTATE. Each connection advertises a fresh
    // P-256 point and a room-key proof in the nickname. Only the host and that guest share a
    // traffic key. The login's public 16-byte game ID is derived in a separate domain.
    internal sealed class MednafenIdentity : IDisposable
    {
        private readonly ECDiffieHellman _private = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        private readonly HMACSHA256 _proof;
        public string Name { get; }
        public byte[] GameId { get; }

        public MednafenIdentity(string key, bool host)
        {
            using var sha = SHA256.Create();
            _proof = new HMACSHA256(sha.ComputeHash(Encoding.UTF8.GetBytes("Kunio/Mednafen/v2/" + key)));
            GameId = _proof.ComputeHash(Encoding.ASCII.GetBytes("room")).AsSpan(0, 16).ToArray();
            ECPoint q = _private.ExportParameters(false).Q;
            var bytes = new byte[81];
            bytes[0] = host ? (byte)'H' : (byte)'P';
            q.X!.CopyTo(bytes, 1);
            q.Y!.CopyTo(bytes, 33);
            _proof.ComputeHash(bytes, 0, 65).AsSpan(0, 16).CopyTo(bytes.AsSpan(65));
            Name = Convert.ToBase64String(bytes);
        }

        public MednafenSession? Open(string name, bool remoteHost)
        {
            if (name.Length != Name.Length || name == Name) return null;
            var bytes = new byte[81];
            if (!Convert.TryFromBase64String(name, bytes, out int size) || size != bytes.Length ||
                bytes[0] != (remoteHost ? 'H' : 'P') ||
                !CryptographicOperations.FixedTimeEquals(_proof.ComputeHash(bytes, 0, 65).AsSpan(0, 16), bytes.AsSpan(65)))
                return null;

            try
            {
                using var other = ECDiffieHellman.Create(new ECParameters
                {
                    Curve = ECCurve.NamedCurves.nistP256,
                    Q = new ECPoint { X = bytes.AsSpan(1, 32).ToArray(), Y = bytes.AsSpan(33, 32).ToArray() },
                });
                using var pub = other.PublicKey;
                string pair = remoteHost ? name + Name : Name + name;
                byte[] key = _private.DeriveKeyFromHash(pub, HashAlgorithmName.SHA256, null, Encoding.ASCII.GetBytes(pair));
                try
                {
                    byte[] guest = remoteHost ? Convert.FromBase64String(Name) : bytes;
                    return new MednafenSession(key, BinaryPrimitives.ReadUInt64LittleEndian(guest.AsSpan(65)), !remoteHost);
                }
                finally { CryptographicOperations.ZeroMemory(key); }
            }
            catch (CryptographicException) { return null; }
            catch (ArgumentException) { return null; }
        }

        public void Dispose()
        {
            _private.Dispose();
            _proof.Dispose();
        }
    }

    internal sealed class MednafenSession : IDisposable
    {
        // Routing id, direction, channel, nonce (random prefix + strict counter), tag, ciphertext.
        public const int Overhead = 38;
        private readonly AesGcm _cipher;
        private readonly byte[] _salt = new byte[8];
        private readonly byte _direction;
        private uint _sent, _received;
        public ulong Id { get; }

        public MednafenSession(byte[] key, ulong id, bool host)
        {
            _cipher = new AesGcm(key);
            RandomNumberGenerator.Fill(_salt);
            _direction = host ? (byte)1 : (byte)0;
            Id = id;
        }

        // All endpoints are observers, so no local pad bytes precede the command length.
        public byte[] Packet(int channel, ReadOnlySpan<byte> data)
        {
            var packet = new byte[5 + Overhead + data.Length];
            packet[0] = 0x80;
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(1), packet.Length - 5);
            Span<byte> p = packet.AsSpan(5);
            BinaryPrimitives.WriteUInt64LittleEndian(p, Id);
            p[8] = _direction;
            p[9] = (byte)channel;
            _salt.CopyTo(p.Slice(10));
            BinaryPrimitives.WriteUInt32LittleEndian(p.Slice(18), checked(++_sent));
            _cipher.Encrypt(p.Slice(10, 12), data, p.Slice(Overhead), p.Slice(22, 16), p.Slice(0, 10));
            return packet;
        }

        public byte[]? Read(ReadOnlySpan<byte> p)
        {
            if (p.Length < Overhead || BinaryPrimitives.ReadUInt64LittleEndian(p) != Id || p[8] != 1 - _direction ||
                p[9] > (_direction == 0 ? MednafenTransport.SuccessionChannel : Channels.Bulk) ||
                BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(18)) != _received + 1) return null;
            var result = new byte[p.Length - Overhead];
            try { _cipher.Decrypt(p.Slice(10, 12), p.Slice(Overhead), p.Slice(22, 16), result, p.Slice(0, 10)); }
            catch (CryptographicException) { return null; }
            _received++;
            return result;
        }

        public void Dispose() => _cipher.Dispose();
    }
}
