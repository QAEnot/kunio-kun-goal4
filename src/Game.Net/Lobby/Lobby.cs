using System;
using System.Collections.Generic;
using System.Linq;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Game.Net.Lobbies
{
    /// <summary>
    /// The server's lobby of NETPLAY.md §5 (E5.e): connected players, the 12 human numbers, ready flags, captains, the phase, the
    /// <see cref="MatchConfig"/> and the <see cref="Series"/>. A pure state machine: the server core (E5.f) feeds it joins, leaves,
    /// PeerInfo, LobbyRequests and MenuEdits and broadcasts <see cref="State"/> whenever <see cref="Revision"/> changes.
    /// </summary>
    /// <remarks>
    /// Rules (NETPLAY.md §5 "Lobby rules"):
    /// <list type="bullet">
    /// <item>E24: the Room is the captains' draft (§5 "Captains' draft"): a common list and 2 × 6 positions; the captains select and
    /// place players in turns (a return to the list owes a pick), hand the captaincy over, ready, and reset with both agreeing. Human
    /// numbers follow from the positions: the k-th occupied position of side t holds 2k + 1 + t (dense, as <see cref="MatchConfig"/>
    /// line-ups expect) and is that position's controller.</item>
    /// <item>Only players whose gameplay hash equals the server's may be placed (or become captains).</item>
    /// <item>Room → Team select when every captain is draft-ready; Team select → Tactics when every taken number is ready and both
    /// sides picked and the kits do not clash (E20.k); Tactics → Match by the host's <see cref="LobbyAction.StartMatch"/> when <see cref="CanStart"/>; Match → Result by
    /// <see cref="FinishMatch"/>; Result → Team select (next game) or Room (end of series) by the host's MenuEdit 6.</item>
    /// <item>A player who leaves in Team select or Tactics sends the lobby back to the Room; during Match and Result the number stays
    /// reserved (empty) for a reconnect (E5.k).</item>
    /// </list>
    /// </remarks>
    public sealed partial class Lobby
    {
        public const int Humans = LobbyState.Humans;

        private sealed class Player
        {
            public Player(string name) => Name = name;
            public string Name { get; }
            public byte[]? Hash;
            public long Joined;
            public bool Spectator;                                                          // E30.c: not in the list, never drafted
        }

        private readonly SortedDictionary<int, Player> _players = new SortedDictionary<int, Player>();
        private readonly byte[] _slots = new byte[Humans];                  // player id by human number - 1; 0 = nobody
        private readonly bool[] _ready = new bool[Humans];
        private readonly byte[] _hash;
        private readonly Func<uint> _seeds;
        private bool _breakOpen;
        internal CoopCareer? Career { get; set; }
        private bool Cooperative => Career?.Active == true;
        private MatchConfig? _beforeCareer;
        private readonly KitPick[] _picks = { KitPick.Default(0), KitPick.Default(1) };   // E20.k: by config team
        private readonly byte[] _music = new byte[2];                                     // E25.s: the captains' tunes by config team
        private readonly string[] _tracks = { "", "" };
        private string _matchTrack = "";
        private bool _musicFresh;                                                         // a tune chosen since the last TakeMusic
        private readonly bool[] _aiPicked = new bool[2];

        // E24: the draft. Every player is in the list or at one position (by side, position; 0 = empty).
        private const int Positions = TeamLineup.Positions;
        private readonly List<int> _list = new List<int>();
        private readonly int[,] _at = new int[2, Positions];
        private readonly int[] _captain = new int[2], _owed = new int[2], _selected = new int[2];
        private readonly bool[] _draftReady = new bool[2];
        private int _turn, _resetAsk = -1;
        private long _joins;

        /// <param name="gameplayHash">The server's gameplay hash (CONTENT_PACKS.md §6), 32 bytes.</param>
        /// <param name="seeds">Seeds for new series (the server's random source).</param>
        public Lobby(ReadOnlySpan<byte> gameplayHash, string roomName, MatchConfig? config = null, Func<uint>? seeds = null)
        {
            if (gameplayHash.Length != LobbyState.HashSize) throw new ArgumentException("A gameplay hash is 32 bytes.", nameof(gameplayHash));
            _hash = gameplayHash.ToArray();
            RoomName = roomName ?? throw new ArgumentNullException(nameof(roomName));
            _seeds = seeds ?? (() => 1);
            Config = ConfigEdit.Humans(config ?? new MatchConfig(humans0: 0, humans1: 0), 0, 0);
            Series = new Series(_seeds(), Config.AllowSameTeam);
            State = BuildState();
        }

        public string RoomName { get; private set; }

        // Start with an empty roster. Only fresh authenticated connections can reclaim a
        // controller. A draft interrupted before kickoff restarts with the room's settings.
        internal void Restore(LobbyState previous)
        {
            if (previous.Career != null) Career?.Restore(previous.Career);
            RoomName = previous.RoomName;
            Series = previous.Series;
            if (previous.Phase == LobbyPhase.Match || previous.Phase == LobbyPhase.Result)
            {
                Phase = previous.Phase;
                Config = previous.Config;
                Kits = previous.Kits;
                _matchTrack = previous.MatchTrack;
                for (int side = 0; side < 2; side++)
                {
                    _mod[side] = previous.ModTeams[side];
                    _picks[side] = previous.Pick(side);
                    _music[side] = previous.Music[side];
                    _tracks[side] = previous.Tracks[side];
                }
            }
            else Config = ConfigEdit.Humans(previous.Config, 0, 0);
            Changed();
        }

        internal void ReplaceMissingCaptains()
        {
            for (int side = 0; side < 2; side++)
            {
                int n = Config.Lineup(side).Captain;
                if (n != 0 && HolderOf(n) == 0) Succeed(n);
            }
            Changed();
        }
        public ushort Revision { get; private set; }
        public LobbyPhase Phase { get; private set; }
        public MatchConfig Config { get; private set; }

        /// <summary>The live series (do not change it from outside).</summary>
        public Series Series { get; private set; }

        /// <summary>The host's player id, 0 when the room is empty. The first player to join, or assigned by the server operator.</summary>
        public int Host { get; private set; }

        /// <summary>E20.e/E20.k: the match's kits by screen side (side 0 the left: config team <see cref="MatchConfig.HostTeam"/>), from
        /// the picks through <see cref="Kits"/>' table; <see cref="MatchKits.Original"/> without one.</summary>
        public MatchKits Kits { get; private set; } = MatchKits.Original;

        /// <summary>E20.k: the kit rules (T358's kit table, <see cref="KitTable.From"/>). Null: the picks go out as chosen, a side
        /// without humans wears its side's default and no clash is checked.</summary>
        public KitTable? KitTable { get; set; }

        /// <summary>E20.k: config team <paramref name="team"/>'s kit pick (a captain's MenuEdit 3, a random one for a side without
        /// humans, else the side's default <see cref="KitPick.Default"/>).</summary>
        public KitPick Pick(int team) => _picks[team];

        /// <summary>E20.k (developer 2026-12-09): both sides have humans, both teams are picked and their field kits clash: no Tactics,
        /// no Start until a captain changes the kit.</summary>
        public bool KitClash { get; private set; }

        /// <summary>The state to broadcast, rebuilt on every change.</summary>
        public LobbyState State { get; private set; }

        private IReadOnlyList<byte> _looks = Enumerable.Range(0, MatchConfig.TeamCount).Select(t => (byte)t).ToArray();
        private readonly int[] _mod = { -1, -1 };

        /// <summary>
        /// E7.m: the teams the room offers by registry number (CONTENT_PACKS.md §3.19: 0-13 the classic teams, then the mod teams in load
        /// order), each given by its look (the classic team 0-13 the config and the series hold). Clients with the server's gameplay hash
        /// have the same registry, so a number names the same team everywhere. Default: the 14 classic teams.
        /// </summary>
        public IReadOnlyList<byte> TeamLooks
        {
            get => _looks;
            set
            {
                if (value is null) throw new ArgumentNullException(nameof(value));
                if (value.Count < MatchConfig.TeamCount || value.Count > LobbyState.MaxTeams) throw new ArgumentException("14 to 255 teams.", nameof(value));
                for (int t = 0; t < value.Count; t++)
                    if (t < MatchConfig.TeamCount ? value[t] != t : value[t] >= MatchConfig.TeamCount) throw new ArgumentException("Bad look.", nameof(value));
                _looks = value.ToArray();
                State = BuildState();
            }
        }

        /// <summary>E7.m: config team <paramref name="team"/>'s mod team (registry number from 14) while its pick (or, without one, its
        /// config team) is still that team's look, else -1.</summary>
        public int ModTeam(int team)
        {
            int m = _mod[team];
            if (m < 0 || m >= _looks.Count) return -1;
            int look = Series.Pick(team) >= 0 ? Series.Pick(team) : Config.Team(team);
            return look == _looks[m] ? m : -1;
        }

        /// <summary>A player the host kicked: the server disconnects it (with Reject(Kicked)).</summary>
        public event Action<int>? Kicked;

        /// <summary>The players in the room (ids ascending), numbers held or not.</summary>
        public IEnumerable<int> PlayerIds => _players.Keys;

        /// <summary>E5.f: the server holds a half break of the running match: the captains may edit their line-ups (MenuEdit 5) as in
        /// Tactics; the server ends the break with those line-ups.</summary>
        public bool BreakOpen
        {
            get => _breakOpen;
            set
            {
                if (value && Phase != LobbyPhase.Match) throw new InvalidOperationException("A break needs a running match.");
                if (_breakOpen == value) return;
                _breakOpen = value;
                ClearOffer();
                ClearReady();                                                               // E25.q: the slots show break readiness
                Changed();
            }
        }

        /// <summary>E25.q: a captain asked to end the open break (CommandRequest EndBreak): its slot shows Ready until the break ends.</summary>
        public void MarkBreakReady(int humanNumber)
        {
            if (!_breakOpen || humanNumber < 1 || humanNumber > Humans || _ready[humanNumber - 1]) return;
            _ready[humanNumber - 1] = true;
            Changed();
        }

        /// <summary>E25.s (developer 2026-12-15): the tune the captains' choices give, once per choice: both chose: one of the two
        /// (<paramref name="pick"/>(2) = 0 the first config team's); one chose: that one; none, or nothing new since the last call: 0
        /// (the field's default at the start, the tune playing at a break).</summary>
        public byte TakeMusic(Func<int, int> pick)
        {
            if (!_musicFresh) return 0;
            _musicFresh = false;
            int side = _music[0] == 0 ? 1 : _music[1] == 0 || pick(2) == 0 ? 0 : 1;
            if (_matchTrack != _tracks[side])
            {
                _matchTrack = _tracks[side];
                Changed();
            }
            return _music[side];
        }

        public bool HasPlayer(int playerId) => _players.ContainsKey(playerId);
        public string NameOf(int playerId) => _players[playerId].Name;

        /// <summary>The player holding human number 1..12, or 0.</summary>
        public int HolderOf(int humanNumber) => _slots[humanNumber - 1];

        /// <summary>The player's human number, or 0.</summary>
        public int HumanNumberOf(int playerId)
        {
            for (int i = 0; i < Humans; i++)
                if (_slots[i] == playerId) return i + 1;
            return 0;
        }

        /// <summary>False while the player has not sent PeerInfo or its gameplay hash differs: it may only watch.</summary>
        public bool Matches(int playerId) =>
            _players.TryGetValue(playerId, out Player? p) && p.Hash != null && p.Hash.AsSpan().SequenceEqual(_hash);

        /// <summary>Adds a player: to the end of the draft list, or (E30.c) as a spectator, who is in neither the list nor a team.
        /// A spectator becomes the host only when nobody else can.</summary>
        public void Join(int playerId, string name, bool spectator = false)
        {
            if (playerId < 1 || playerId > Welcome.MaxPlayerId) throw new ArgumentOutOfRangeException(nameof(playerId));
            if (_players.ContainsKey(playerId)) throw new InvalidOperationException($"Player {playerId} is already in the lobby.");
            _players[playerId] = new Player(name ?? throw new ArgumentNullException(nameof(name))) { Joined = _joins++, Spectator = spectator };
            if (Host == 0 || (!spectator && IsSpectator(Host))) Host = playerId;
            if (!spectator) _list.Add(playerId);                                            // E24: joins go to the end of the list
            Changed();
        }

        /// <summary>E30.c: the most players in the list and the teams (<see cref="LobbyAction.ToList"/> is refused beyond).</summary>
        public int MaxPlayers { get; set; } = Welcome.MaxPlayers;

        /// <summary>E30.c (developer 2026-12-16: 16 by default): the most spectators.</summary>
        public int MaxSpectators { get; set; } = DefaultMaxSpectators;

        public const int DefaultMaxSpectators = 16;

        public bool IsSpectator(int playerId) => _players.TryGetValue(playerId, out Player? p) && p.Spectator;

        public int SpectatorCount
        {
            get { int n = 0; foreach (Player p in _players.Values) if (p.Spectator) n++; return n; }
        }

        /// <summary>Players in the list and the teams.</summary>
        public int PlayerCount => _players.Count - SpectatorCount;

        // The lowest id that is not a spectator, else the lowest id, else 0.
        private int NextHost(int except)
        {
            int any = 0;
            foreach (KeyValuePair<int, Player> e in _players)
            {
                if (e.Key == except) continue;
                if (!e.Value.Spectator) return e.Key;
                if (any == 0) any = e.Key;
            }

            return any;
        }

        public void SetHost(int playerId)
        {
            if (!_players.ContainsKey(playerId)) throw new ArgumentException($"No player {playerId}.", nameof(playerId));
            Host = playerId;
            Changed();
        }

        public void SetPeerInfo(int playerId, ReadOnlySpan<byte> gameplayHash)
        {
            if (!_players.TryGetValue(playerId, out Player? p)) return;
            p.Hash = gameplayHash.ToArray();
            if (!Matches(playerId) && Placed(playerId)) Unplace(playerId);                // a changed pack goes back to the list
            if (Phase == LobbyPhase.Room)
            {
                if (Cooperative && Matches(playerId)) SeatTeammate(playerId);
                Draft();
            }
            Changed();
        }

        public void Leave(int playerId)
        {
            if (!_players.ContainsKey(playerId)) return;
            if (playerId == _offerBy || playerId == _offerTo) ClearOffer();
            if (Host == playerId) Host = NextHost(playerId);                              // the lowest remaining id, players first (E30.c)

            if (Placed(playerId)) Unplace(playerId);
            _list.Remove(playerId);
            _players.Remove(playerId);
            ForgetSelections();
            if (Phase == LobbyPhase.Result && _players.Count == 0) EmptiedAtResult();
            if (Phase == LobbyPhase.Room) Draft();
            Changed();
        }

        // E25.v: nobody is left to go on from the result (developer's report 2026-12-15: the room waited there until the next day):
        // as the host's "end the series", the room goes back to the draft with a new series; the captains go with their players.
        private void EmptiedAtResult()
        {
            if (Cooperative && Career!.Finished) StopCareer();
            Series = new Series(_seeds(), Config.AllowSameTeam);
            Phase = LobbyPhase.Room;
            Array.Clear(_captain, 0, 2);
            ResetDraft();
            ResetKits();
            ClearReady();
        }

        /// <summary>E5.k: a reconnected player takes back the human number kept for it (Match or Result: the number is reserved,
        /// empty). False with a reason when it cannot (nothing changes).</summary>
        public bool Reclaim(int playerId, int number, out string reason)
        {
            reason = Phase != LobbyPhase.Match && Phase != LobbyPhase.Result ? "no match or result"
                : number < 1 || number > Humans || Cooperative && Team(number) != 0 ? "no such number"
                : !_players.ContainsKey(playerId) ? "not in the room"
                : !Matches(playerId) ? "the gameplay hash differs"
                : HumanNumberOf(playerId) != 0 ? "already holds a number"
                : _slots[number - 1] != 0 ? "the number is held" : "";
            if (reason.Length > 0) return false;
            _slots[number - 1] = (byte)playerId;
            int team = Team(number);                                                        // E24: back at the position of the number
            ReadOnlySpan<byte> controllers = Config.Lineup(team).Controllers;
            for (int p = 0; p < Positions; p++)
                if (controllers[p] == number) _at[team, p] = playerId;
            _list.Remove(playerId);
            _players[playerId].Spectator = false;                                           // E30.c: back to its team
            if (Cooperative && controllers[0] == number)
                Config = ConfigEdit.Captain(Config, team, (byte)number);
            if (Config.Lineup(team).Captain == number) _captain[team] = playerId;
            Changed();
            return true;
        }

                /// <summary>Applies a request of <paramref name="playerId"/>; false with a reason when it is refused (nothing changes).</summary>
        public bool Apply(int playerId, LobbyRequest request, out string reason)
        {
            if (request is null) throw new ArgumentNullException(nameof(request));
            reason = Check(playerId, request);
            if (reason.Length > 0) return false;
            int own = HumanNumberOf(playerId);
            int side = SideOf(playerId);
            switch (request.Action)
            {
                case LobbyAction.Select:
                    _selected[side] = request.A;
                    break;

                case LobbyAction.Place:
                    PlaceSelected(side, request.B);
                    break;

                case LobbyAction.Return:
                    MoveToList(request.A);
                    if (!Cooperative) _owed[side]++;                                       // one owed pick in a two-sided draft
                    TeamChanged(side);
                    break;

                case LobbyAction.Ready:
                case LobbyAction.NotReady:
                    if (Cooperative && Phase == LobbyPhase.Room)
                    {
                        if (request.Action == LobbyAction.Ready) _confirmed.Add(playerId);
                        else _confirmed.Remove(playerId);
                        Draft();
                    }
                    else if (Phase == LobbyPhase.Room) _draftReady[side] = request.Action == LobbyAction.Ready;
                    else _ready[own - 1] = request.Action == LobbyAction.Ready;
                    Advance();
                    break;

                case LobbyAction.GiveCaptaincy:
                    GiveCaptaincy(side, request.A);
                    break;

                case LobbyAction.ResetAsk:
                    if (_captain[side ^ 1] == 0) ResetDraft();
                    else _resetAsk = side;
                    break;

                case LobbyAction.ResetAnswer:
                    if (request.A == 1) ResetDraft();
                    else _resetAsk = -1;
                    break;

                case LobbyAction.Kick:
                    Leave(request.A);
                    Kicked?.Invoke(request.A);
                    return true;                                                            // Leave counted the change

                case LobbyAction.StartMatch:
                    Phase = LobbyPhase.Match;
                    ClearReady();
                    break;

                case LobbyAction.ToSpectators:                                              // E30.c
                    if (playerId == _offerBy || playerId == _offerTo) ClearOffer();
                    if (Placed(playerId)) Unplace(playerId);
                    _list.Remove(playerId);
                    _players[playerId].Spectator = true;
                    ForgetSelections();
                    if (Host == playerId && NextHost(playerId) is int next && next != 0 && !IsSpectator(next)) Host = next;
                    break;

                case LobbyAction.ToList:
                    _players[playerId].Spectator = false;
                    _list.Add(playerId);
                    if (IsSpectator(Host)) Host = playerId;
                    if (Cooperative && Phase == LobbyPhase.Room) SeatTeammate(playerId);
                    break;
            }

            if (Phase == LobbyPhase.Room) Draft();
            Changed();
            return true;
        }

        // E29.c: the operator (docs/ADMIN.md §5) acts with host authority from outside the room, through the same rule code.

        /// <summary>The operator removes a player (as the host's Kick): <see cref="Leave"/>, then <see cref="Kicked"/>.</summary>
        public bool Kick(int playerId, out string reason)
        {
            reason = _players.ContainsKey(playerId) ? "" : "no such player";
            if (reason.Length > 0) return false;
            Leave(playerId);
            Kicked?.Invoke(playerId);
            return true;
        }

        /// <summary>The operator makes <paramref name="playerId"/> captain (Room, Team select, Tactics, Result): a placed player becomes
        /// the captain of its side; in the Room a list player swaps with the captain of <paramref name="side"/>.</summary>
        public bool MakeCaptain(int playerId, int side, out string reason)
        {
            int own = SideOf(playerId);
            reason = !_players.ContainsKey(playerId) ? "no such player"
                : Phase == LobbyPhase.Match ? "not in a match"
                : own >= 0 ? (_captain[own] == playerId ? "already the captain" : "")
                : Phase != LobbyPhase.Room || !_list.Contains(playerId) ? "not in a team"
                : !Matches(playerId) ? "different game data"
                : side != 0 && side != 1 ? "a list player needs a side"
                : _captain[side] == 0 ? "the side has no captain" : "";
            if (reason.Length > 0) return false;
            if (Cooperative) { reason = "use career positions"; return false; }
            GiveCaptaincy(own >= 0 ? own : side, playerId);
            if (Phase == LobbyPhase.Room) Draft();
            Changed();
            return true;
        }

        /// <summary>The operator sends a placed player back to the list: in the Room its position frees (as the captain's Return, without
        /// the owed pick); in Team select and Tactics the room goes back to the Room; in Match and Result it gives up its number as a
        /// quit and watches (the number stays empty, a captain is succeeded inside the team).</summary>
        public bool ToList(int playerId, out string reason)
        {
            reason = !_players.ContainsKey(playerId) ? "no such player" : !Placed(playerId) ? "not placed" : "";
            if (reason.Length > 0) return false;
            Unplace(playerId);
            ForgetSelections();
            if (Phase == LobbyPhase.Room) Draft();
            Changed();
            return true;
        }

        private string Check(int playerId, LobbyRequest r)
        {
            if (!_players.ContainsKey(playerId)) return "unknown player";
            int own = HumanNumberOf(playerId);
            bool host = playerId == Host;
            int side = SideOf(playerId);
            bool captain = side >= 0 && _captain[side] == playerId;
            bool drafting = r.Action == LobbyAction.Select || r.Action == LobbyAction.Place || r.Action == LobbyAction.Return
                || r.Action == LobbyAction.ResetAsk || r.Action == LobbyAction.ResetAnswer;
            if (Cooperative && (drafting || r.Action == LobbyAction.GiveCaptaincy)) return "use career positions";
            if (drafting)
            {
                if (Phase != LobbyPhase.Room) return "the draft is in the room";
                if (!captain) return "only a captain";
            }

            switch (r.Action)
            {
                case LobbyAction.Select:
                    if (r.A == 0) return "";
                    if (_list.Contains(r.A)) return Matches(r.A) ? "" : "different game data";
                    return SideOf(r.A) == side ? "" : "not in the list or the own team";

                case LobbyAction.Place:
                {
                    if (r.A != side) return "not the own side";
                    if (r.B >= Positions) return "no such position";
                    int chosen = _selected[side];
                    if (chosen == 0) return "nobody selected";
                    if (SideOf(chosen) == side) return "";                                 // a move inside the own team
                    if (_at[side, r.B] != 0) return "position taken";
                    return _owed[side] > 0 || _turn == side || !MayPick(_turn) ? "" : "not your turn";
                }

                case LobbyAction.Return:
                    if (SideOf(r.A) != side) return "not in the own team";
                    return r.A == playerId ? "the captain stays" : "";

                case LobbyAction.ResetAsk:
                    return _resetAsk >= 0 ? "a reset is asked" : "";

                case LobbyAction.ResetAnswer:
                    if (_resetAsk < 0 || _resetAsk == side) return "no reset to answer";
                    return r.A > 1 ? "answer 1 yes or 0 no" : "";

                case LobbyAction.Ready:
                case LobbyAction.NotReady:
                    if (Phase == LobbyPhase.Room)
                    {
                        if (Cooperative) return own == 0 ? "no position" : _offerBy != 0 ? "pending exchange" : "";
                        if (!captain) return "only a captain";
                        if (r.Action == LobbyAction.Ready && !Full(side) && Placeable()) return "players left to pick";
                        return "";
                    }

                    if (own == 0) return "no number held";
                    if (Phase != LobbyPhase.TeamSelect && Phase != LobbyPhase.Tactics) return "not now";
                    if (r.Action == LobbyAction.Ready && Phase == LobbyPhase.TeamSelect && IsCaptain(own) && Series.Pick(Team(own)) < 0)
                        return "pick a team first";
                    return "";

                case LobbyAction.GiveCaptaincy:
                {
                    if (Phase != LobbyPhase.Room && Phase != LobbyPhase.TeamSelect && Phase != LobbyPhase.Tactics) return "not now";
                    if (r.A == playerId) return "already the captain";
                    int target = SideOf(r.A);
                    if (Phase == LobbyPhase.Room && _list.Contains(r.A))
                        return !captain ? "only the captain" : !Matches(r.A) ? "different game data" : "";
                    if (target < 0) return "not in a team";
                    return captain && target == side || host ? "" : "only the host or the captain";
                }

                case LobbyAction.Kick:
                    if (!host) return "only the host";
                    if (r.A == playerId || !_players.ContainsKey(r.A)) return "no such player";
                    return "";

                case LobbyAction.StartMatch:
                    if (!host) return "only the host";
                    return CanStart(out string why) ? "" : why;

                // E30.c (docs/UPDATES.md §5): a player on a team cannot leave a running match or its result this way (Leave does);
                // a spectator joins the list only with the room's game data and while the players are fewer than the limit.
                case LobbyAction.ToSpectators:
                    if (IsSpectator(playerId)) return "already a spectator";
                    if (own != 0 && (Phase == LobbyPhase.Match || Phase == LobbyPhase.Result)) return "plays in the match";
                    return SpectatorCount >= MaxSpectators ? "the spectators are full" : "";

                case LobbyAction.ToList:
                    if (!IsSpectator(playerId)) return "not a spectator";
                    if (!Matches(playerId)) return "different game data";
                    return PlayerCount >= MaxPlayers ? "the players are full" : "";

                default:
                    return "unknown action";
            }
        }

        /// <summary>Applies a menu edit; false with a reason when it is stale, unauthorised or invalid (nothing changes).</summary>
        public bool Edit(int playerId, MenuEdit edit, out string reason)
        {
            if (edit is null) throw new ArgumentNullException(nameof(edit));
            reason = "";
            if (!_players.ContainsKey(playerId)) reason = "unknown player";
            else if (edit.BaseRevision != Revision) reason = "stale";
            else
            {
                try
                {
                    reason = ApplyEdit(playerId, edit);
                }
                catch (ArgumentException e)                                                 // an invalid config or line-up
                {
                    reason = "invalid: " + e.Message;
                }
                catch (FormatException e)
                {
                    reason = "invalid: " + e.Message;
                }
            }

            if (reason.Length > 0) return false;
            Changed();
            return true;
        }

        private string ApplyEdit(int playerId, MenuEdit edit)
        {
            ReadOnlySpan<byte> data = edit.Payload;
            int own = HumanNumberOf(playerId);
            bool host = playerId == Host;
            switch (edit.Kind)
            {
                case MenuEditKind.Career:
                    return CareerEdit(playerId, data);

                case MenuEditKind.Settings:
                    if (Phase != LobbyPhase.Room) return "settings are edited in the room";
                    if (!host) return "only the host";
                    return ApplySettings(MatchConfig.Read(data));

                case MenuEditKind.TeamPick:
                {
                    if (Phase != LobbyPhase.TeamSelect) return "not in team select";
                    if (data.Length != 2) return "payload: side, team";
                    int side = data[0], team = data[1];
                    if (side > 1 || team >= _looks.Count) return "no such side or team";     // E7.m: a registry number
                    if (!MayDecide(side, own, host)) return "only that side's captain";
                    if (side == 1 && !SideDone(0)) return "side 0 picks first";
                    int look = _looks[team];                                                    // the series' rules by the look
                    if (!Series.CanPick(side, look)) return "team not available";
                    Series.SetPick(side, look);
                    _mod[side] = team >= MatchConfig.TeamCount ? team : -1;
                    UpdateKits();
                    return "";
                }

                case MenuEditKind.Kit:
                {
                    // E20.k: B config team, B field kit, B keeper kit (T358 kit bytes), in Team select once the side picked, and in Tactics.
                    if (Phase != LobbyPhase.TeamSelect && Phase != LobbyPhase.Tactics) return "kits are chosen in team select and tactics";
                    if (data.Length != 3) return "payload: team, field kit, keeper kit";
                    int team = data[0];
                    if (team > 1) return "no such side";
                    if (own == 0 || Team(own) != team || !IsCaptain(own)) return "only that side's captain";
                    if (Phase == LobbyPhase.TeamSelect && Series.Pick(team) < 0) return "pick a team first";
                    _picks[team] = new KitPick(data[1], data[2]);
                    UpdateKits();
                    Advance();                                                              // a clash ended with everybody ready
                    return "";
                }

                case MenuEditKind.Autoban:
                    if (Phase != LobbyPhase.TeamSelect || Series.Games != 0) return "autoban is drawn before the first game";
                    if (!Config.Autoban) return "autoban is off";
                    if (!host && !(own != 0 && IsCaptain(own))) return "only the host or a captain";
                    if (data.Length != 0) return "no payload";
                    // The draft transition already drew the bans. Repeated requests keep the same picks.
                    return "";

                case MenuEditKind.Lineup:
                {
                    if (Cooperative) return "use career positions";
                    if (Phase != LobbyPhase.Tactics && !(Phase == LobbyPhase.Match && _breakOpen)) return "not in tactics or a break";
                    if (data.Length != 2 + 2 * TeamLineup.Positions + 1) return "payload: side, formation, 6 characters, 6 controllers, captain";
                    int side = data[0];
                    if (side > 1) return "no such side";
                    if (!MayDecide(side, own, host)) return "only that side's captain";
                    var lineup = new TeamLineup((Formation)data[1], data.Slice(2, TeamLineup.Positions),
                        data.Slice(2 + TeamLineup.Positions, TeamLineup.Positions), data[2 + 2 * TeamLineup.Positions]);
                    if (!Config.CaptainMayMoveHumans && MovesOthers(side, own, lineup)) return "moves another human without consent";
                    Config = ConfigEdit.Lineup(Config, side, lineup);                       // validates (TeamLineup.Check)
                    PullLineup(side);
                    return "";
                }

                case MenuEditKind.Music:
                {
                    // Field tunes only. Other driver IDs include effects and reserved commands.
                    if (Phase != LobbyPhase.Tactics && !(Phase == LobbyPhase.Match && _breakOpen)) return "not in tactics or a break";
                    if (data.Length != 2 && data.Length != 30) return "payload: side, tune";
                    string key = System.Text.Encoding.ASCII.GetString(data.Slice(2));
                    if (key.Length != 0 && (data[1] != 4 || !LobbyState.ValidTrack(key))) return "invalid track";
                    if (data[0] > 1) return "no such side";
                    if (data[1] < 1 || data[1] > Simulation.MatchCommands.MaxTune) return "a tune 1-127";
                    if (!(data[1] == 1 || data[1] >= 3 && data[1] <= 7 || data[1] == 0x0D ||
                        data[1] >= 0x51 && data[1] <= 0x56)) return "not a field tune";
                    if (!MayDecide(data[0], own, host)) return "only that side's captain";
                    if (_music[data[0]] != data[1] || _tracks[data[0]] != key) _musicFresh = true;
                    _tracks[data[0]] = key;
                    _music[data[0]] = data[1];
                    return "";
                }

                case MenuEditKind.NextGame:
                    if (Phase != LobbyPhase.Result) return "not at the result";
                    if (Cooperative && Config.Lineup(0).Captain != 0 && HolderOf(Config.Lineup(0).Captain) != 0)
                    {
                        if (!IsTeamCaptain(playerId)) return "only the captain";
                    }
                    else if (!host) return "only the host";
                    if (data.Length != 1 || data[0] > 1) return "payload: 0 next game, 1 end the series";
                    if (Cooperative && Career!.Finished && data[0] == 0) return "season over";
                    GoOn(data[0] == 1);
                    return "";

                default:
                    return "unknown kind";
            }
        }

        // On a mode change, discard old team picks and rebuild positions in join order.
        private void Redraft()
        {
            ResetConfirmations();
            Array.Clear(_captain, 0, 2);
            ResetDraft();
            Series = new Series(_seeds(), Config.AllowSameTeam);
            _mod[0] = _mod[1] = -1;
            if (Cooperative)
            {
                foreach (int id in _list.ToArray()) SeatTeammate(id);
            }
            Draft();
            ResetKits();
        }

        private void SeatTeammate(int id)
        {
            if (!_list.Contains(id) || !Matches(id)) return;
            int position = Array.IndexOf(Row(0), 0);
            if (position < 0) return;
            _list.Remove(id);
            _at[0, position] = id;
            if (_captain[0] == 0) _captain[0] = id;
            TeamChanged(0);
        }

        private void StopCareer()
        {
            Career!.Leave();
            if (_beforeCareer != null) Config = ConfigEdit.Humans(_beforeCareer, 0, 0);
            _beforeCareer = null;
        }

        private string ApplySettings(MatchConfig from)
        {
            if (!Cooperative && from.Mode == Config.Mode && from.SeriesComplete(Series))
                return "target must exceed current wins";
            if (!Cooperative && from.Mode == Config.Mode && Series.Games != 0 && from.AutobanCount != Config.AutobanCount)
                return "autoban is drawn before the first game";
            if (!Cooperative && from.Mode != Config.Mode) Series = new Series(_seeds(), from.AllowSameTeam);
            Config = ConfigEdit.Settings(Config, from);
            if (Cooperative) { ResetConfirmations(); Draft(); }
            return "";
        }

        private void GoOn(bool newSeries)
        {
            if (Cooperative)
            {
                Phase = LobbyPhase.Room;
                if (newSeries || Career!.Finished)
                {
                    StopCareer();
                    Redraft();
                }
                else
                {
                    TeamChanged(0);
                    foreach (int id in _list.ToArray()) SeatTeammate(id);
                    Draft();
                    ResetKits();
                }
                return;
            }
            ResetKits();
            newSeries |= Config.SeriesComplete(Series);
            if (newSeries || HasEmptyNumber())
            {
                if (newSeries) Series = new Series(_seeds(), Config.AllowSameTeam);
                Phase = LobbyPhase.Room;
                Draft();                                                                    // the teams stay for the next draft
            }
            else Phase = LobbyPhase.TeamSelect;

            ClearReady();
        }

        // E29.d: more operator actions (docs/ADMIN.md §5), on the host's rule paths.

        /// <summary>The operator's settings edit (as the host's MenuEdit Settings, in the Room): the settings of <paramref name="from"/>.</summary>
        public bool ChangeSettings(MatchConfig from, out string reason)
        {
            if (from is null) throw new ArgumentNullException(nameof(from));
            reason = Phase != LobbyPhase.Room ? "settings are edited in the room" : "";
            if (reason.Length > 0) return false;
            reason = ApplySettings(from);
            if (reason.Length > 0) return false;
            Changed();
            return true;
        }

        /// <summary>The operator resets the draft (as an agreed reset, in the Room): every non-captain back to the list.</summary>
        public bool RestartDraft(out string reason)
        {
            reason = Phase != LobbyPhase.Room ? "the draft is in the room" : "";
            if (reason.Length > 0) return false;
            ResetDraft();
            if (Cooperative)
            {
                ResetConfirmations();
                foreach (int id in _list.ToArray()) SeatTeammate(id);
            }
            Draft();
            Changed();
            return true;
        }

        /// <summary>As <see cref="CanStart"/> without the ready flags: Tactics, a human number taken, no kit clash.</summary>
        public bool CanForceStart(out string reason)
        {
            reason = Phase != LobbyPhase.Tactics ? "not in tactics" : !HasHuman() ? "no human number taken" : KitClash ? "kits clash" : "";
            return reason.Length == 0;
        }

        /// <summary>The operator starts the match without the ready flags (the host's StartMatch otherwise).</summary>
        public bool ForceStart(out string reason)
        {
            if (!CanForceStart(out reason)) return false;
            Phase = LobbyPhase.Match;
            ClearReady();
            Changed();
            return true;
        }

        /// <summary>The operator goes on from the result (as the host's MenuEdit NextGame).</summary>
        public bool NextGame(bool newSeries, out string reason)
        {
            reason = Phase != LobbyPhase.Result ? "not at the result" : "";
            if (reason.Length > 0) return false;
            GoOn(newSeries);
            Changed();
            return true;
        }

        /// <summary>A new room name (1..<see cref="Wire.MaxStringBytes"/> UTF-8 bytes), in the next LobbyState.</summary>
        public bool Rename(string name, out string reason)
        {
            int bytes;
            try
            {
                bytes = name == null ? 0 : Wire.Utf8.GetByteCount(name);
            }
            catch (System.Text.EncoderFallbackException)
            {
                bytes = -1;                                                                 // a lone surrogate
            }

            reason = bytes < 0 ? "not valid text" : bytes == 0 || name!.Trim().Length == 0 ? "a name is needed"
                : bytes > Wire.MaxStringBytes ? $"at most {Wire.MaxStringBytes} UTF-8 bytes" : "";
            if (reason.Length > 0) return false;
            RoomName = name!;
            Changed();
            return true;
        }

        private bool HasHuman()
        {
            for (int i = 0; i < Humans; i++)
                if (_slots[i] != 0) return true;
            return false;
        }

        /// <summary>True in Tactics when at least one human number is taken and all taken numbers are ready.</summary>
        public bool CanStart(out string reason)
        {
            reason = Phase != LobbyPhase.Tactics ? "not in tactics" : !AllReady() ? "not everybody is ready" : KitClash ? "kits clash" : "";
            return reason.Length == 0;
        }

        /// <summary>The server ends the match: <paramref name="winner"/> 0, 1 or -1 (draw) goes into the series; phase Result.</summary>
        public void FinishMatch(int winner, Simulation.MatchClock? clock = null, byte frame = 0, Appearance[]? players = null, byte[]? conditions = null)
        {
            if (Phase != LobbyPhase.Match) throw new InvalidOperationException("No match is running.");
            if (Cooperative)
            {
                // A fixture with no decisive, consistent server score must be replayed.
                if (!(clock is Simulation.MatchClock score) || score.Score0 == score.Score1 ||
                    (uint)score.Score0 > 99 || (uint)score.Score1 > 99 || winner != (score.Score0 > score.Score1 ? 0 : 1))
                {
                    AbandonMatch();
                    return;
                }
                if (conditions != null) Career!.Book.Season.CaptureConditions(conditions);
                Career!.Finish(score.Score0, score.Score1, frame, players);
            }
            Series.FinishGame(winner);
            Phase = LobbyPhase.Result;
            _breakOpen = false;
            ClearReady();
            Changed();
        }

        /// <summary>E5.q: the server ends the match without a result (everybody gone for 5 minutes): the series is unchanged; phase
        /// Room.</summary>
        public void AbandonMatch()
        {
            if (Phase != LobbyPhase.Match) throw new InvalidOperationException("No match is running.");
            Phase = LobbyPhase.Room;
            if (Cooperative) TeamChanged(0);
            _breakOpen = false;
            ClearReady();
            ResetKits();
            Draft();
            Changed();
        }

        private void Advance()
        {
            if (Phase == LobbyPhase.Room ? !DraftDone() : !AllReady()) return;
            if (Phase == LobbyPhase.Room)
            {
                if (Series.Games == 0)
                {
                    Series = new Series(_seeds(), Config.AllowSameTeam);
                    if (!Cooperative && Config.Mode == MatchMode.Minibattle && Config.Autoban) Series.DrawBans(Config.AutobanCount);
                }
                Phase = LobbyPhase.TeamSelect;
                ClearReady();
                ResetKits();
                if (Cooperative)
                {
                    Series.SetPick(0, Teams.Japan1);
                    Series.SetPick(1, Career!.Rival);
                    Config = ConfigEdit.Career(Config, Career.Rival);
                    var team = Config.Lineup(0);
                    Config = ConfigEdit.Lineup(Config, 0, new TeamLineup(Career.Book.Season.Shape,
                        new byte[] { 0, 1, 2, 3, 4, 5 }, team.Controllers, team.Captain));
                    ResetConfirmations();
                    EnterTactics();
                }
            }
            else if (Phase == LobbyPhase.TeamSelect && Series.Pick(0) >= 0 && Series.Pick(1) >= 0 && !KitClash)
            {
                Config = ConfigEdit.Teams(Config, Series.Pick(0), Series.Pick(1));
                EnterTactics();
            }
        }

        private void EnterTactics()
        {
            Phase = LobbyPhase.Tactics;
            ClearReady();
            _tracks[0] = _tracks[1] = _matchTrack = "";
            Array.Clear(_music, 0, 2);
            _musicFresh = false;
            UpdateKits();
        }

        // A side is decided by its captain, or by the host when the side has no humans (the AI's team).
        private bool MayDecide(int side, int own, bool host) =>
            !(Cooperative && side == 1) && (Count(side) == 0 ? host : own != 0 && Team(own) == side && IsCaptain(own));

        // Side 0 is done when it picked and its captain is ready (a side without humans: when it picked).
        private bool SideDone(int side)
        {
            if (Series.Pick(side) < 0) return false;
            byte captain = Config.Lineup(side).Captain;
            return captain == 0 || _ready[captain - 1];
        }

        private bool MovesOthers(int side, int own, TeamLineup lineup)
        {
            ReadOnlySpan<byte> before = Config.Lineup(side).Controllers, after = lineup.Controllers;
            for (int i = 0; i < TeamLineup.Positions; i++)
            {
                if (before[i] != TeamLineup.Ai && before[i] != own && after[i] != before[i]) return true;
                if (after[i] != TeamLineup.Ai && after[i] != own && after[i] != before[i]) return true;
            }

            return false;
        }

        // E20.k: a new team select: every side in its side's default kit until its captain sends one (the client sends the team's
        // saved kit) or, for a side without humans, the server draws one once the team is picked.
        private void ResetKits()
        {
            for (int team = 0; team < 2; team++)
            {
                _picks[team] = KitPick.Default(team == Config.HostTeam ? 0 : 1);
                _aiPicked[team] = false;
            }

            UpdateKits();
        }

        // E20.k: a side without humans takes a random kit that does not clash once its team is picked, and again when a captain's
        // kit comes to clash with it; then the clash flag of two humans and the match's kits.
        private void UpdateKits()
        {
            bool Decided(int team) => Phase == LobbyPhase.Tactics || Phase == LobbyPhase.Match || Series.Pick(team) >= 0;
            if (KitTable is { } table)
                for (int team = 0; team < 2; team++)
                {
                    if (Count(team) > 0 || !Decided(team)) continue;
                    byte other = _picks[team ^ 1].Field;
                    if (_aiPicked[team] && !table.Clashes(_picks[team].Field, other)) continue;
                    _picks[team] = table.RandomAgainst(other, _seeds());
                    _aiPicked[team] = true;
                }

            KitClash = KitTable != null && Count(0) > 0 && Count(1) > 0 && Decided(0) && Decided(1)
                && KitTable.Clashes(_picks[0].Field, _picks[1].Field);
            int host = Config.HostTeam;
            Kits = KitTable?.ToMatchKits(_picks[host], _picks[host ^ 1]) ?? MatchKits.Original;
        }

        private bool IsCaptain(int number) => Config.Lineup(Team(number)).Captain == number;

        private bool AllReady()
        {
            bool any = false;
            for (int i = 0; i < Humans; i++)
            {
                if (_slots[i] == 0) continue;
                if (!_ready[i]) return false;
                any = true;
            }

            return any;
        }

        private bool HasEmptyNumber()
        {
            for (int team = 0; team < 2; team++)
                for (int i = 0; i < Config.Humans(team); i++)
                    if (_slots[Number(team, i) - 1] == 0) return true;
            return false;
        }

        // ---- E24: the draft ----

        private bool Placed(int playerId) => SideOf(playerId) >= 0;

        /// <summary>The side of a placed player, -1 for one in the list.</summary>
        private int SideOf(int playerId)
        {
            if (playerId == 0) return -1;
            for (int side = 0; side < 2; side++)
                for (int p = 0; p < Positions; p++)
                    if (_at[side, p] == playerId) return side;
            return -1;
        }

        private int PositionOf(int playerId)
        {
            for (int side = 0; side < 2; side++)
                for (int p = 0; p < Positions; p++)
                    if (_at[side, p] == playerId) return p;
            return -1;
        }

        private bool Full(int side)
        {
            for (int p = 0; p < Positions; p++)
                if (_at[side, p] == 0) return false;
            return true;
        }

        // The list holds a player who may still be placed (same gameplay hash).
        private bool Placeable()
        {
            foreach (int id in _list)
                if (Matches(id)) return true;
            return false;
        }

        // A side may pick from the list: it has a captain and a free position.
        private bool MayPick(int side) => _captain[side] != 0 && !Full(side);

        private bool DraftDone()
        {
            bool any = false;
            for (int side = 0; side < 2; side++)
            {
                if (_captain[side] == 0) continue;
                if (!_draftReady[side]) return false;
                any = true;
            }

            return any;
        }

        // A change of the side's team: its captain is no longer ready, a reset request ends.
        private void TeamChanged(int side)
        {
            if (Cooperative) ResetConfirmations();
            _draftReady[side] = false;
            _resetAsk = -1;
        }

        private void PlaceSelected(int side, int position)
        {
            int chosen = _selected[side];
            _selected[side] = 0;
            int from = PositionOf(chosen);
            if (SideOf(chosen) == side)
            {
                _at[side, from] = _at[side, position];                                      // a swap (or a move to an empty place)
                _at[side, position] = chosen;
            }
            else
            {
                _list.Remove(chosen);
                _at[side, position] = chosen;
                if (_owed[side] > 0) _owed[side]--;                                         // an owed pick: the turn stays
                else if (_turn == side && MayPick(side ^ 1)) _turn = side ^ 1;
            }

            TeamChanged(side);
            ForgetSelections();
        }

        private void MoveToList(int playerId)
        {
            int side = SideOf(playerId), p = PositionOf(playerId);
            if (side < 0) return;
            _at[side, p] = 0;
            _list.Add(playerId);
            ForgetSelections();
        }

        // A selection that is no longer in the list or the selecting captain's team clears.
        private void ForgetSelections()
        {
            for (int side = 0; side < 2; side++)
            {
                int id = _selected[side];
                if (id != 0 && !_list.Contains(id) && SideOf(id) != side) _selected[side] = 0;
                if (id != 0 && !_players.ContainsKey(id)) _selected[side] = 0;
            }
        }

        private void GiveCaptaincy(int from, int target)
        {
            int to = SideOf(target);
            if (to >= 0)
            {
                _captain[to] = target;                                                      // inside the team: nobody moves
                if (Phase != LobbyPhase.Room) Config = ConfigEdit.Captain(Config, to, (byte)HumanNumberOf(target));
                TeamChanged(to);
                return;
            }

            int old = _captain[from], p = PositionOf(old);                               // a list player swaps with the captain
            _list.Remove(target);
            _at[from, p] = target;
            _list.Add(old);
            _captain[from] = target;
            TeamChanged(from);
            ForgetSelections();
        }

        // A placed player leaves or loses the matching hash: in the Room the position frees; Team select and Tactics go back to the
        // Room; in Match and Result the number stays reserved (empty) for a reconnect and a captain is succeeded inside the team.
        private void Unplace(int playerId)
        {
            int side = SideOf(playerId);
            int number = HumanNumberOf(playerId);
            if (Phase == LobbyPhase.Match || Phase == LobbyPhase.Result)
            {
                if (number != 0)
                {
                    _slots[number - 1] = 0;
                    _ready[number - 1] = false;
                    Succeed(number);
                }

                _at[side, PositionOf(playerId)] = 0;
                if (_players.ContainsKey(playerId)) _list.Add(playerId);
                return;
            }

            MoveToList(playerId);
            if (!_players.ContainsKey(playerId)) _list.Remove(playerId);
            TeamChanged(side);
            if (_captain[side] == playerId) _captain[side] = Successor(side);
            if (Phase != LobbyPhase.Room)
            {
                Phase = LobbyPhase.Room;
                ClearReady();
                ResetKits();
            }
        }

        // The next player of the side in join order, else 0 (Draft then takes the first of the list).
        private int Successor(int side)
        {
            int best = 0;
            for (int p = 0; p < Positions; p++)
            {
                int id = _at[side, p];
                if (id == 0 || !_players.ContainsKey(id) || !Matches(id)) continue;
                if (best == 0 || _players[id].Joined < _players[best].Joined) best = id;
            }

            return best;
        }

        // Developer 2026-12-09: a captain whose connection fails is replaced by the lowest-numbered human of the team still present
        // (as HumanCommands does inside the match). Nobody left: the captain stays (the number is reserved for a reconnect).
        private void Succeed(int number)
        {
            int team = Team(number);
            if (Config.Lineup(team).Captain != number) return;
            for (int i = 0; i < Humans / 2; i++)
            {
                int next = Number(team, i);
                if (next == number || _slots[next - 1] == 0) continue;
                Config = ConfigEdit.Captain(Config, team, (byte)next);
                _captain[team] = _slots[next - 1];
                return;
            }
        }

        private void ResetDraft()
        {
            for (int side = 0; side < 2; side++)
                for (int p = 0; p < Positions; p++)
                {
                    int id = _at[side, p];
                    if (id != 0 && id != _captain[side]) _list.Add(id);
                    _at[side, p] = 0;
                }

            for (int side = 0; side < 2; side++)
                if (_captain[side] != 0) _at[side, 0] = _captain[side];
            _list.Sort((a, b) => _players[a].Joined.CompareTo(_players[b].Joined));
            _turn = 0;
            Array.Clear(_owed, 0, 2);
            Array.Clear(_selected, 0, 2);
            Array.Clear(_draftReady, 0, 2);
            _resetAsk = -1;
        }

        // Tactics: a line-up edit moves humans between positions; the draft follows (the next Room shows them there).
        private void PullLineup(int side)
        {
            ReadOnlySpan<byte> controllers = Config.Lineup(side).Controllers;
            for (int p = 0; p < Positions; p++) _at[side, p] = controllers[p] == TeamLineup.Ai ? 0 : _slots[controllers[p] - 1];
        }

        /// <summary>
        /// The Room's draft after any change: a captain without a placed player or with a different hash is replaced; a side without a
        /// captain takes the first matching player of the list (at position 0, or the first empty one); then the human numbers, the
        /// line-ups' controllers and captains follow from the positions.
        /// </summary>
        private void Draft()
        {
            if (Cooperative)
            {
                int next = _at[0, 0] == 0 ? Successor(0) : 0;
                if (next != 0)
                {
                    _at[0, PositionOf(next)] = 0;
                    _at[0, 0] = next;
                    ResetConfirmations();
                }
                _captain[0] = _at[0, 0];
            }
            for (int side = 0; side < 2; side++)
            {
                if (Cooperative && side == 1) continue;
                int c = _captain[side];
                if (c != 0 && (SideOf(c) != side || !Matches(c))) _captain[side] = Successor(side);
                if (_captain[side] != 0) continue;
                int first = _list.Find(Matches);
                if (first == 0) continue;
                int p = _at[side, 0] == 0 ? 0 : Array.IndexOf(Row(side), 0);
                if (p < 0) continue;
                _list.Remove(first);
                _at[side, p] = first;
                _captain[side] = first;
                TeamChanged(side);
            }

            if (_turn == 1 && _captain[1] == 0) _turn = 0;
            ForgetSelections();                                                             // a selected player may have become a captain
            Array.Clear(_slots, 0, Humans);
            var count = new int[2];
            var lineups = new TeamLineup[2];
            for (int side = 0; side < 2; side++)
            {
                var controllers = new byte[Positions];
                byte captainNumber = 0;
                for (int p = 0; p < Positions; p++)
                {
                    int id = _at[side, p];
                    if (id == 0) continue;
                    byte number = Number(side, count[side]++);
                    _slots[number - 1] = (byte)id;
                    controllers[p] = number;
                    if (id == _captain[side]) captainNumber = number;
                }

                TeamLineup old = Config.Lineup(side);
                lineups[side] = new TeamLineup(old.Formation, old.Characters, controllers, captainNumber);
            }

            Config = ConfigEdit.People(Config, count[0], count[1], lineups[0], lineups[1]);
            ClearReady();
            if (Cooperative)
            {
                _draftReady[0] = _offerBy == 0 && _captain[0] != 0;
                for (int i = 0; i < Humans; i++)
                {
                    if (_slots[i] == 0) continue;
                    _ready[i] = _confirmed.Contains(_slots[i]);
                    if (!_ready[i]) _draftReady[0] = false;
                }
                return;
            }
            for (int side = 0; side < 2; side++)
            {
                int n = HumanNumberOf(_captain[side]);
                if (n != 0) _ready[n - 1] = _draftReady[side];                             // the slots show the captains' draft ready
            }
        }

        private int[] Row(int side)
        {
            var row = new int[Positions];
            for (int p = 0; p < Positions; p++) row[p] = _at[side, p];
            return row;
        }

        private LobbyDraft DraftState() => new LobbyDraft(_list, _at, _captain[0], _captain[1], _turn, _owed[0], _owed[1], _selected[0],
            _selected[1], _draftReady[0], _draftReady[1], _resetAsk);

        private int Count(int team)
        {
            int n = 0;
            while (n < Humans / 2 && _slots[Number(team, n) - 1] != 0) n++;
            return n;
        }

        private void ClearReady() => Array.Clear(_ready, 0, Humans);

        private void Changed()
        {
            Revision++;
            State = BuildState();
        }

        private LobbyState BuildState()
        {
            var slots = new LobbySlot[Humans];
            for (int i = 0; i < Humans; i++)
            {
                int number = i + 1;
                bool captain = _slots[i] != 0 && Config.Lineup(Team(number)).Captain == number;
                slots[i] = new LobbySlot(_slots[i], (_ready[i] ? LobbySlot.ReadyFlag : 0) | (captain ? LobbySlot.CaptainFlag : 0));
            }

            return new LobbyState(Revision, slots, Host, _hash, Config, Series, Phase, RoomName, Kits, _picks, KitClash, DraftState())
            {
                ModTeams = new[] { ModTeam(0), ModTeam(1) },                                // E7.m
                Career = CareerSnapshot(),
                TeamCount = _looks.Count,
                Tracks = (string[])_tracks.Clone(),
                MatchTrack = _matchTrack,
                Music = (byte[])_music.Clone(),                                             // E25.s
            };
        }

        private static int Team(int number) => (number - 1) % 2;
        private static byte Number(int team, int index) => TeamLineup.HumanNumber(team, index);
    }
}
