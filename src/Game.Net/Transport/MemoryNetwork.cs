using System;
using System.Collections.Generic;

namespace Kunio.Game.Net.Transport
{
    /// <summary>Conditions of one direction of a link: one-way latency, jitter added on top (uniform 0..<see cref="JitterMs"/>), and
    /// the share of unreliable packets lost (0..1).</summary>
    public readonly struct LinkConditions
    {
        public LinkConditions(int latencyMs, int jitterMs = 0, double loss = 0)
        {
            if (latencyMs < 0) throw new ArgumentOutOfRangeException(nameof(latencyMs));
            if (jitterMs < 0) throw new ArgumentOutOfRangeException(nameof(jitterMs));
            if (!(loss >= 0 && loss <= 1)) throw new ArgumentOutOfRangeException(nameof(loss));
            LatencyMs = latencyMs;
            JitterMs = jitterMs;
            Loss = loss;
        }

        public int LatencyMs { get; }
        public int JitterMs { get; }
        public double Loss { get; }

        public static LinkConditions Perfect => default;
    }

    /// <summary>
    /// An in-memory network for tests (E5.b): <see cref="MemoryTransport"/> endpoints, a virtual clock (<see cref="Advance"/>) and
    /// per-link latency, jitter and loss drawn from a seeded generator, so a run is reproducible from its seed and the order of calls.
    /// <list type="bullet">
    /// <item>Channel 0 is never lost and stays in order (a packet never arrives before an earlier one of the same direction).</item>
    /// <item>Channel 1 is lost with the link's <see cref="LinkConditions.Loss"/> and may be reordered by jitter.</item>
    /// <item>Channel 2 (E30.g) is never lost and may be reordered by jitter.</item>
    /// <item>A packet arrives at send time + latency + jitter; <see cref="MemoryTransport.Poll"/> delivers the ones due by
    /// <see cref="Now"/>, by arrival time, then send order.</item>
    /// </list>
    /// Per send, one draw decides the loss (channel 1 only), then one the jitter (only when the jitter is not 0).
    /// </summary>
    public sealed class MemoryNetwork
    {
        private readonly Dictionary<(int From, int To), LinkConditions> _links = new Dictionary<(int, int), LinkConditions>();
        private readonly Dictionary<(int From, int To), long> _lastReliable = new Dictionary<(int, int), long>();
        private ulong _state;
        private long _sequence;
        private int _endpoints;

        public MemoryNetwork(int seed) => _state = (ulong)(uint)seed ^ 0x9E3779B97F4A7C15UL;

        /// <summary>Virtual milliseconds since the network was created.</summary>
        public long Now { get; private set; }

        /// <summary>Conditions of links without their own (<see cref="SetLink"/>).</summary>
        public LinkConditions Default { get; set; }

        public void Advance(int ms)
        {
            if (ms < 0) throw new ArgumentOutOfRangeException(nameof(ms));
            Now += ms;
        }

        public MemoryTransport CreateEndpoint() => new MemoryTransport(this, _endpoints++);

        /// <summary>Sets both directions between two endpoints.</summary>
        public void SetLink(MemoryTransport a, MemoryTransport b, LinkConditions conditions)
        {
            SetLink(a, b, conditions, conditions);
        }

        /// <summary>Sets the direction a → b and b → a separately.</summary>
        public void SetLink(MemoryTransport a, MemoryTransport b, LinkConditions aToB, LinkConditions bToA)
        {
            _links[(a.Endpoint, b.Endpoint)] = aToB;
            _links[(b.Endpoint, a.Endpoint)] = bToA;
        }

        /// <summary>Connects <paramref name="client"/> to <paramref name="server"/>: both raise <see cref="ITransport.Connected"/> at
        /// their next poll. Returns the server's peer id on the client.</summary>
        public int Connect(MemoryTransport client, MemoryTransport server)
        {
            if (client.Network != this || server.Network != this) throw new ArgumentException("Endpoints of another network.");
            if (client == server) throw new ArgumentException("An endpoint cannot connect to itself.");
            int atClient = client.AddPeer(server);
            int atServer = server.AddPeer(client);
            client.Link(atClient, atServer);
            server.Link(atServer, atClient);
            client.Enqueue(Now, Next(), MemoryTransport.Kind.Connected, atClient, 0, null);
            server.Enqueue(Now, Next(), MemoryTransport.Kind.Connected, atServer, 0, null);
            return atClient;
        }

        internal long Next() => _sequence++;

        internal int Latency(int from, int to) => (_links.TryGetValue((from, to), out LinkConditions l) ? l : Default).LatencyMs;

        // The arrival time of a packet from → to, or -1 when it is lost.
        internal long Arrival(int from, int to, int channel)
        {
            LinkConditions c = _links.TryGetValue((from, to), out LinkConditions l) ? l : Default;
            if (channel == Channels.Unreliable && c.Loss > 0 && NextDouble() < c.Loss) return -1;
            long at = Now + c.LatencyMs + (c.JitterMs > 0 ? (long)(NextULong() % (ulong)(c.JitterMs + 1)) : 0);
            if (channel != Channels.Reliable) return at;
            if (_lastReliable.TryGetValue((from, to), out long last) && last > at) at = last;
            _lastReliable[(from, to)] = at;
            return at;
        }

        // SplitMix64: defined here, so a seed means the same draws on every runtime.
        private ulong NextULong()
        {
            ulong z = _state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        private double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));
    }
}
