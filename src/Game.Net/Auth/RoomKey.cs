using System;
using System.Security.Cryptography;
using System.Text;

namespace Kunio.Game.Net.Authentication
{
    /// <summary>
    /// The room key of NETPLAY.md §4: the bytes are SHA-256(UTF-8(text)) of whatever the user typed. The key is never sent; both sides
    /// prove they know it with <see cref="ClientProof"/> and <see cref="ServerProof"/>.
    /// </summary>
    public sealed class RoomKey
    {
        public const int Size = 32;
        private static readonly byte[] ClientDomain = Encoding.ASCII.GetBytes("KNNP1-C"), ServerDomain = Encoding.ASCII.GetBytes("KNNP1-S");
        private readonly byte[] _bytes;

        // Bouncy Castle clears the supplied PSK after use. Never expose the backing bytes.
        internal byte[] CopyForDtls() => (byte[])_bytes.Clone();

        internal string? TicketId { get; private set; }

        public static RoomKey ForInvitation(string credential)
        {
            if (credential == null || credential.Length != 32) throw new ArgumentException(nameof(credential));
            RoomKey key = FromText(credential);
            key.TicketId = credential.Substring(0, 8);
            return key;
        }

        private RoomKey(byte[] bytes) => _bytes = bytes;

        public static RoomKey FromText(string text)
        {
            if (text is null) throw new ArgumentNullException(nameof(text));
            using var sha = SHA256.Create();
            return new RoomKey(sha.ComputeHash(Encoding.UTF8.GetBytes(text)));
        }

        /// <summary>HMAC-SHA256(key, "KNNP1-C" ‖ serverNonce ‖ clientNonce ‖ UTF-8(name)).</summary>
        public byte[] ClientProof(ReadOnlySpan<byte> serverNonce, ReadOnlySpan<byte> clientNonce, string name) =>
            Hmac(ClientDomain, serverNonce, clientNonce, Encoding.UTF8.GetBytes(name ?? throw new ArgumentNullException(nameof(name))));

        /// <summary>HMAC-SHA256(key, "KNNP1-S" ‖ clientNonce ‖ serverNonce).</summary>
        public byte[] ServerProof(ReadOnlySpan<byte> clientNonce, ReadOnlySpan<byte> serverNonce) =>
            Hmac(ServerDomain, clientNonce, serverNonce, default);

        private byte[] Hmac(byte[] domain, ReadOnlySpan<byte> a, ReadOnlySpan<byte> b, ReadOnlySpan<byte> c)
        {
            var message = new byte[domain.Length + a.Length + b.Length + c.Length];
            domain.CopyTo(message, 0);
            a.CopyTo(message.AsSpan(domain.Length));
            b.CopyTo(message.AsSpan(domain.Length + a.Length));
            c.CopyTo(message.AsSpan(domain.Length + a.Length + b.Length));
            using var hmac = new HMACSHA256(_bytes);
            return hmac.ComputeHash(message);
        }

        /// <summary>Constant-time comparison of a received proof with the expected one.</summary>
        internal static bool Same(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> received) =>
            CryptographicOperations.FixedTimeEquals(expected, received);
    }
}
