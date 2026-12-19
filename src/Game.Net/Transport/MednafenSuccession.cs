using System;
using System.Collections.Generic;
using System.Text;
using Kunio.Game.Net.Lobbies;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Transport
{
    internal sealed class MednafenRecovery
    {
        public MednafenRecovery(LobbyState lobby, Start? start, State? state)
        {
            Lobby = lobby;
            Start = start;
            State = state;
        }

        public LobbyState Lobby { get; }
        public Start? Start { get; }
        public State? State { get; }
        public Dictionary<string, int> Seats { get; } = new Dictionary<string, int>();
        public int LocalNumber { get; set; }
        public int LateInputs { get; set; }
        public int[] Taken { get; set; } = Array.Empty<int>();
    }

    public sealed partial class MednafenTransport
    {
        // Only clients opting in through Hello receive this pairwise encrypted control.
        // The successor's *future* public key pins the next authority before the old one leaves.
        internal const int SuccessionChannel = MednafenBroadcast.KeysChannel + 1;
        private const int NickSize = 108;
        private readonly Dictionary<int, string> _candidates = new Dictionary<int, string>();
        private byte[]? _lastPlan;
        private string? _successor, _expectedHost;
        private readonly Dictionary<string, int> _seats = new Dictionary<string, int>();
        private readonly int[] _taken = new int[LobbyState.Humans];
        internal bool Automatic { get; set; }
        internal MednafenRecovery? Recovery { get; set; }
        internal Action<string, Dictionary<string, int>, int[]>? ChangingHost { get; set; }

        internal void OfferSuccession(int peer, byte[] identity)
        {
            if (!Automatic || !_hosting || identity.Length != NickSize || !_links.ContainsKey(peer)) return;
            string name = Encoding.ASCII.GetString(identity);
            using var check = _identity.Open(name, remoteHost: true);
            if (check != null) _candidates[peer] = name;
        }

        internal void UpdateSuccession(Lobby lobby, Dictionary<int, int> players, int[] taken)
        {
            if (!Automatic || !_hosting || _candidates.Count == 0) return;
            int next = 0, lowest = int.MaxValue;
            var roster = new List<byte>();
            foreach (var pair in _players)
            {
                int peer = pair.Value;
                if (!_candidates.ContainsKey(peer) || !players.TryGetValue(peer, out int id)) continue;
                int number = lobby.HumanNumberOf(id);
                roster.AddRange(Encoding.ASCII.GetBytes(pair.Key));
                roster.Add((byte)number);
                if (id >= lowest || !lobby.Matches(id) || lobby.IsSpectator(id) ||
                    (lobby.Phase == LobbyPhase.Match && number == 0)) continue;
                next = peer;
                lowest = id;
            }

            var plan = new List<byte>();
            if (next != 0) plan.AddRange(Encoding.ASCII.GetBytes(_candidates[next]));
            else plan.AddRange(new byte[NickSize]);
            foreach (int position in taken) plan.Add((byte)(position + 1));
            plan.AddRange(roster);
            byte[] bytes = plan.ToArray();
            if (_lastPlan != null && bytes.AsSpan().SequenceEqual(_lastPlan)) return;
            _lastPlan = bytes;
            foreach (int peer in _candidates.Keys)
            {
                if (!players.ContainsKey(peer)) continue;
                var message = bytes.AsSpan(0, peer == next ? bytes.Length : NickSize);
                if (!_wire.Enqueue(_links[peer].Packet(SuccessionChannel, message))) _failure = "net.med.busy";
            }
        }

        private void ReadSuccession(byte[] data)
        {
            int header = NickSize + LobbyState.Humans;
            if (data.Length != NickSize && (data.Length < header || (data.Length - header) % (NickSize + 1) != 0))
                throw new FormatException("Invalid relay roster.");
            _successor = data[0] == 0 ? null : Encoding.ASCII.GetString(data, 0, NickSize);
            _seats.Clear();
            if (data.Length == NickSize) return;
            for (int i = 0; i < _taken.Length; i++)
            {
                if (data[NickSize + i] > LobbyState.Humans) throw new FormatException("Invalid controller.");
                _taken[i] = data[NickSize + i] - 1;
            }
            for (int i = header; i < data.Length; i += NickSize + 1)
            {
                int number = data[i + NickSize];
                if (number > LobbyState.Humans) throw new FormatException("Invalid relay seat.");
                _seats[Encoding.ASCII.GetString(data, i, NickSize)] = number;
            }
        }

        private void BeginHandoff(int peer)
        {
            _links[peer].Dispose();
            _links.Clear();
            _players.Clear();
            _routes.Clear();
            _broadcast?.Dispose();
            _broadcast = null;
            _expectedHost = _successor;
            _successor = null;
            _lastHostMessage = _time.ElapsedMilliseconds;
            ChangingHost!(_expectedHost!, _seats, _taken);
        }

        internal int RecoveryNumber(int peer)
        {
            if (Recovery == null) return 0;
            if (peer == Local) return Recovery.LocalNumber;
            foreach (var pair in _players)
                if (pair.Value == peer && Recovery.Seats.TryGetValue(pair.Key, out int n)) return n;
            return 0;
        }

        internal string Identity => _identity.Name;
    }
}
