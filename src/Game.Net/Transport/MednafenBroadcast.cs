using System;
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Kunio.Game.Net.Transport
{
    // One encrypted Confirmed for the current set of admitted players and spectators.
    // The group can decrypt, but only the authority holds the signing key. Each membership
    // change starts a fresh stream. Its keys travel over the pairwise channels.
    internal sealed class MednafenBroadcast : IDisposable
    {
        public const int KeysChannel = Channels.Bulk + 1;
        public const byte Direction = 2;
        private const int SignatureSize = 64;
        private const int Header = 13; // 8-byte stream id, direction, 4-byte sequence
        public const int Overhead = Header + 16 + SignatureSize;
        private readonly ECDsa _signer;
        private readonly AesGcm _cipher;
        private readonly byte[] _id;
        private uint _sequence;

        private MednafenBroadcast(ECDsa signer, ReadOnlySpan<byte> keys)
        {
            _signer = signer;
            _cipher = new AesGcm(keys.Slice(0, 32));
            _id = keys.Slice(32, 8).ToArray();
        }

        public static MednafenBroadcast Create(out byte[] keys)
        {
            var signer = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            ECPoint q = signer.ExportParameters(false).Q;
            keys = new byte[104];
            RandomNumberGenerator.Fill(keys.AsSpan(0, 40));
            q.X!.CopyTo(keys, 40);
            q.Y!.CopyTo(keys, 72);
            return new MednafenBroadcast(signer, keys);
        }

        public static MednafenBroadcast? Open(ReadOnlySpan<byte> keys)
        {
            if (keys.Length != 104) return null;
            try
            {
                return new MednafenBroadcast(ECDsa.Create(new ECParameters
                {
                    Curve = ECCurve.NamedCurves.nistP256,
                    Q = new ECPoint { X = keys.Slice(40, 32).ToArray(), Y = keys.Slice(72, 32).ToArray() },
                }), keys);
            }
            catch (CryptographicException) { return null; }
            catch (ArgumentException) { return null; }
        }

        public byte[] Packet(ReadOnlySpan<byte> confirmed, int late)
        {
            var packet = new byte[5 + Overhead + 4 + confirmed.Length];
            packet[0] = 0x80;
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(1), packet.Length - 5);
            Span<byte> p = packet.AsSpan(5);
            _id.CopyTo(p);
            p[8] = Direction;
            BinaryPrimitives.WriteUInt32LittleEndian(p.Slice(9), checked(++_sequence));
            var plain = new byte[confirmed.Length + 4];
            BinaryPrimitives.WriteInt32LittleEndian(plain, late);
            confirmed.CopyTo(plain.AsSpan(4));
            _cipher.Encrypt(p.Slice(1, 12), plain, p.Slice(Header + 16, plain.Length), p.Slice(Header, 16), p.Slice(0, Header));
            int signed = packet.Length - SignatureSize;
            _signer.SignData(packet, 5, signed - 5, HashAlgorithmName.SHA256).CopyTo(packet, signed);
            return packet;
        }

        public byte[]? Read(ReadOnlySpan<byte> p)
        {
            if (p.Length <= Overhead + 4 || p[8] != Direction || !p.Slice(0, 8).SequenceEqual(_id) ||
                BinaryPrimitives.ReadUInt32LittleEndian(p.Slice(9)) != _sequence + 1) return null;
            int signed = p.Length - SignatureSize;
            try
            {
                if (!_signer.VerifyData(p.Slice(0, signed), p.Slice(signed), HashAlgorithmName.SHA256)) return null;
                var plain = new byte[p.Length - Overhead];
                _cipher.Decrypt(p.Slice(1, 12), p.Slice(Header + 16, plain.Length), p.Slice(Header, 16), plain, p.Slice(0, Header));
                _sequence++;
                return plain;
            }
            catch (CryptographicException) { return null; }
        }

        public void Dispose()
        {
            _cipher.Dispose();
            _signer.Dispose();
        }
    }
}
