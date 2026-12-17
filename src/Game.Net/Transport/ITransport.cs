using System;

namespace Kunio.Game.Net.Transport
{
    /// <summary>
    /// The two channels of NETPLAY.md §2 between this endpoint and its peers (E5.b): channel <see cref="Reliable"/> is reliable and
    /// ordered (handshake, lobby, menu, start, resync, leave), channel <see cref="Unreliable"/> may lose and reorder packets (input,
    /// confirmed steps, ping). Peer ids are ints chosen by the transport. Events are raised only inside <see cref="Poll"/>, on the caller's
    /// thread. Implementations: <see cref="LiteNetTransport"/> (UDP) and <see cref="MemoryTransport"/> (tests, seeded latency and loss).
    /// </summary>
    public interface ITransport : IDisposable
    {
        /// <summary>Sends <paramref name="data"/> (copied) to <paramref name="peer"/> on channel 0, 1 or 2 (<see cref="Channels"/>). An unknown peer is ignored.</summary>
        void Send(int peer, int channel, ReadOnlySpan<byte> data);

        /// <summary>Delivers what arrived: raises <see cref="Connected"/>, <see cref="Received"/> and <see cref="Disconnected"/>.</summary>
        void Poll();

        /// <summary>A peer connected (a server: a client was accepted; a client: the server answered).</summary>
        event Action<int>? Connected;

        /// <summary>A peer left or timed out: the peer and a reason for logs.</summary>
        event Action<int, string>? Disconnected;

        /// <summary>A packet: the peer, the channel, the bytes (valid during the event only).</summary>
        event Action<int, int, ReadOnlyMemory<byte>>? Received;

        /// <summary>Closes the connection to <paramref name="peer"/>; the other side sees <see cref="Disconnected"/>.</summary>
        void Disconnect(int peer);

        /// <summary>The peer's IP address without the port (E5.d: rate limits per address); null for an unknown peer.</summary>
        string? Address(int peer);

        /// <summary>The round trip time to <paramref name="peer"/> in milliseconds, −1 when unknown (E29.b: the admin panel).</summary>
        int RoundTripMs(int peer) => -1;
    }

    /// <summary>The channel numbers of <see cref="ITransport"/>.</summary>
    public static class Channels
    {
        public const int Reliable = 0, Unreliable = 1;

        /// <summary>E30.g: reliable, unordered, apart from <see cref="Reliable"/> (update packages, docs/UPDATES.md §4): a download
        /// never holds back the lobby's messages. LiteNetLib's ReliableUnordered on the same channel number, so the endpoints'
        /// channel count is unchanged and an older client still receives it (as channel 1; message types, not channels, decide).</summary>
        public const int Bulk = 2;

        internal static void Check(int channel)
        {
            if (channel != Reliable && channel != Unreliable && channel != Bulk) throw new ArgumentOutOfRangeException(nameof(channel), "Channel 0, 1 or 2.");
        }
    }
}
