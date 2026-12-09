using System;
using System.Collections.Generic;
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
    /// <item>Human numbers are dense per team: team t holds numbers 2i + 1 + t for i below its human count (that is what
    /// <see cref="MatchConfig"/> line-ups expect). Taking a number joins the team of its parity at its lowest free number; leaving one
    /// (in the Room) moves the team's higher numbers down.</item>
    /// <item>Only players whose gameplay hash equals the server's may take a number; one number per player.</item>
    /// <item>Room → Team select when every taken number is ready; Team select → Tactics when every taken number is ready and both
    /// sides picked and the kits do not clash (E20.k); Tactics → Match by the host's <see cref="LobbyAction.StartMatch"/> when <see cref="CanStart"/>; Match → Result by
    /// <see cref="FinishMatch"/>; Result → Team select (next game) or Room (end of series) by the host's MenuEdit 6.</item>
    /// <item>A player who leaves in Team select or Tactics sends the lobby back to the Room; during Match and Result the number stays
    /// reserved (empty) for a reconnect (E5.k).</item>
    /// </list>
    /// </remarks>
    public sealed class Lobby
    {
        public const int Humans = LobbyState.Humans;

        private sealed class Player
        {
            public Player(string name) => Name = name;
            public string Name { get; }
            public byte[]? Hash;
        }

        private readonly SortedDictionary<int, Player> _players = new SortedDictionary<int, Player>();
        private readonly byte[] _slots = new byte[Humans];                  // player id by human number - 1; 0 = nobody
        private readonly bool[] _ready = new bool[Humans];
        private readonly byte[] _hash;
        private readonly Func<uint> _seeds;
        private bool _breakOpen;
        private readonly KitPick[] _picks = { KitPick.Default(0), KitPick.Default(1) };   // E20.k: by config team
        private readonly bool[] _aiPicked = new bool[2];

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

        public string RoomName { get; }
        public ushort Revision { get; private set; }
        public LobbyPhase Phase { get; private set; }
        public MatchConfig Config { get; private set; }

        /// <summary>The live series (do not change it from outside).</summary>
        public Series Series { get; private set; }

        /// <summary>The host's player id, 0 when the room is empty. The first player to join, or set by the server (`--admin`).</summary>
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
                Changed();
            }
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

        public void Join(int playerId, string name)
        {
            if (playerId < 1 || playerId > Welcome.MaxPlayerId) throw new ArgumentOutOfRangeException(nameof(playerId));
            if (_players.ContainsKey(playerId)) throw new InvalidOperationException($"Player {playerId} is already in the lobby.");
            _players[playerId] = new Player(name ?? throw new ArgumentNullException(nameof(name)));
            if (Host == 0) Host = playerId;
            Changed();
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
            int number = HumanNumberOf(playerId);
            if (number != 0 && !Matches(playerId)) Vacate(number);                       // a changed pack loses the number
            else Changed();
        }

        public void Leave(int playerId)
        {
            if (!_players.Remove(playerId)) return;
            int number = HumanNumberOf(playerId);
            if (Host == playerId)
            {
                Host = 0;
                foreach (int id in _players.Keys) { Host = id; break; }                 // the lowest remaining id
            }

            if (number != 0) Vacate(number);
            else Changed();
        }

        /// <summary>E5.k: a reconnected player takes back the human number kept for it (Match or Result: the number is reserved,
        /// empty). False with a reason when it cannot (nothing changes).</summary>
        public bool Reclaim(int playerId, int number, out string reason)
        {
            reason = Phase != LobbyPhase.Match && Phase != LobbyPhase.Result ? "no match or result"
                : number < 1 || number > Humans ? "no such number"
                : !_players.ContainsKey(playerId) ? "not in the room"
                : !Matches(playerId) ? "the gameplay hash differs"
                : HumanNumberOf(playerId) != 0 ? "already holds a number"
                : _slots[number - 1] != 0 ? "the number is held" : "";
            if (reason.Length > 0) return false;
            _slots[number - 1] = (byte)playerId;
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
            switch (request.Action)
            {
                case LobbyAction.TakeHumanNumber:
                    int team = Team(request.HumanNumber);
                    if (own != 0 && Team(own) == team) return true;                       // already on that team
                    if (own != 0) Remove(own);
                    int index = Count(team);
                    _slots[Number(team, index) - 1] = (byte)playerId;
                    SyncHumans();
                    break;

                case LobbyAction.LeaveHumanNumber:
                    Remove(own);
                    SyncHumans();
                    break;

                case LobbyAction.Ready:
                case LobbyAction.NotReady:
                    _ready[own - 1] = request.Action == LobbyAction.Ready;
                    Advance();
                    break;

                case LobbyAction.MakeCaptain:
                    Config = ConfigEdit.Captain(Config, Team(request.HumanNumber), request.HumanNumber);
                    break;

                case LobbyAction.Kick:
                    Leave(request.PlayerId);
                    Kicked?.Invoke(request.PlayerId);
                    return true;                                                            // Leave counted the change

                case LobbyAction.StartMatch:
                    Phase = LobbyPhase.Match;
                    ClearReady();
                    break;
            }

            Changed();
            return true;
        }

        private string Check(int playerId, LobbyRequest r)
        {
            if (!_players.ContainsKey(playerId)) return "unknown player";
            int own = HumanNumberOf(playerId);
            bool host = playerId == Host;
            switch (r.Action)
            {
                case LobbyAction.TakeHumanNumber:
                    if (Phase != LobbyPhase.Room) return "numbers are taken in the room";
                    if (!Matches(playerId)) return "different game data";
                    if (r.HumanNumber == 0) return "no number";
                    int team = Team(r.HumanNumber);
                    if (Count(team) == Humans / 2 && (own == 0 || Team(own) != team)) return "team full";
                    return "";

                case LobbyAction.LeaveHumanNumber:
                    if (Phase != LobbyPhase.Room) return "numbers are left in the room";
                    return own == 0 ? "no number held" : "";

                case LobbyAction.Ready:
                case LobbyAction.NotReady:
                    if (own == 0) return "no number held";
                    if (Phase != LobbyPhase.Room && Phase != LobbyPhase.TeamSelect && Phase != LobbyPhase.Tactics) return "not now";
                    if (r.Action == LobbyAction.Ready && Phase == LobbyPhase.TeamSelect && IsCaptain(own) && Series.Pick(Team(own)) < 0)
                        return "pick a team first";
                    return "";

                case LobbyAction.MakeCaptain:
                    if (Phase != LobbyPhase.Room && Phase != LobbyPhase.TeamSelect && Phase != LobbyPhase.Tactics) return "not now";
                    if (r.HumanNumber == 0 || HolderOf(r.HumanNumber) == 0) return "nobody holds that number";
                    bool captainOfTeam = own != 0 && IsCaptain(own) && Team(own) == Team(r.HumanNumber);
                    return host || captainOfTeam ? "" : "only the host or the captain";

                case LobbyAction.Kick:
                    if (!host) return "only the host";
                    if (r.PlayerId == playerId || !_players.ContainsKey(r.PlayerId)) return "no such player";
                    return "";

                case LobbyAction.StartMatch:
                    if (!host) return "only the host";
                    return CanStart(out string why) ? "" : why;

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
                case MenuEditKind.Settings:
                    if (Phase != LobbyPhase.Room) return "settings are edited in the room";
                    if (!host) return "only the host";
                    Config = ConfigEdit.Settings(Config, MatchConfig.Read(data));
                    return "";

                case MenuEditKind.TeamPick:
                {
                    if (Phase != LobbyPhase.TeamSelect) return "not in team select";
                    if (data.Length != 2) return "payload: side, team";
                    int side = data[0], team = data[1];
                    if (side > 1 || team >= MatchConfig.TeamCount) return "no such side or team";
                    if (!MayDecide(side, own, host)) return "only that side's captain";
                    if (side == 1 && !SideDone(0)) return "side 0 picks first";
                    if (!Series.CanPick(side, team)) return "team not available";
                    Series.SetPick(side, team);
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
                    Series.DrawBans(Config.AutobanCount);
                    return "";

                case MenuEditKind.Lineup:
                {
                    if (Phase != LobbyPhase.Tactics && !(Phase == LobbyPhase.Match && _breakOpen)) return "not in tactics or a break";
                    if (data.Length != 2 + 2 * TeamLineup.Positions + 1) return "payload: side, formation, 6 characters, 6 controllers, captain";
                    int side = data[0];
                    if (side > 1) return "no such side";
                    if (!MayDecide(side, own, host)) return "only that side's captain";
                    var lineup = new TeamLineup((Formation)data[1], data.Slice(2, TeamLineup.Positions),
                        data.Slice(2 + TeamLineup.Positions, TeamLineup.Positions), data[2 + 2 * TeamLineup.Positions]);
                    if (!Config.CaptainMayMoveHumans && MovesOthers(side, own, lineup)) return "moves another human without consent";
                    Config = ConfigEdit.Lineup(Config, side, lineup);                       // validates (TeamLineup.Check)
                    return "";
                }

                case MenuEditKind.NextGame:
                    if (Phase != LobbyPhase.Result) return "not at the result";
                    if (!host) return "only the host";
                    if (data.Length != 1 || data[0] > 1) return "payload: 0 next game, 1 end the series";
                    ResetKits();
                    if (data[0] == 1 || HasEmptyNumber())
                    {
                        if (data[0] == 1) Series = new Series(_seeds(), Config.AllowSameTeam);
                        Compact();
                        Phase = LobbyPhase.Room;
                    }
                    else Phase = LobbyPhase.TeamSelect;

                    ClearReady();
                    return "";

                default:
                    return "unknown kind";
            }
        }

        /// <summary>True in Tactics when at least one human number is taken and all taken numbers are ready.</summary>
        public bool CanStart(out string reason)
        {
            reason = Phase != LobbyPhase.Tactics ? "not in tactics" : !AllReady() ? "not everybody is ready" : KitClash ? "kits clash" : "";
            return reason.Length == 0;
        }

        /// <summary>The server ends the match: <paramref name="winner"/> 0, 1 or -1 (draw) goes into the series; phase Result.</summary>
        public void FinishMatch(int winner)
        {
            if (Phase != LobbyPhase.Match) throw new InvalidOperationException("No match is running.");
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
            _breakOpen = false;
            ClearReady();
            ResetKits();
            Changed();
        }

        private void Advance()
        {
            if (!AllReady()) return;
            if (Phase == LobbyPhase.Room)
            {
                if (Series.Games == 0) Series = new Series(_seeds(), Config.AllowSameTeam);   // a series starts with its settings
                Phase = LobbyPhase.TeamSelect;
                ClearReady();
                ResetKits();
            }
            else if (Phase == LobbyPhase.TeamSelect && Series.Pick(0) >= 0 && Series.Pick(1) >= 0 && !KitClash)
            {
                Config = ConfigEdit.Teams(Config, Series.Pick(0), Series.Pick(1));
                Phase = LobbyPhase.Tactics;
                ClearReady();
                UpdateKits();                                                               // the team select's picks stay
            }
        }

        // A side is decided by its captain, or by the host when the side has no humans (the AI's team).
        private bool MayDecide(int side, int own, bool host) =>
            Count(side) == 0 ? host : own != 0 && Team(own) == side && IsCaptain(own);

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

        // A number loses its player: compacted in the Room; Team select and Tactics go back to the Room; reserved in Match and Result.
        private void Vacate(int number)
        {
            if (Phase == LobbyPhase.Match || Phase == LobbyPhase.Result)
            {
                _slots[number - 1] = 0;
                _ready[number - 1] = false;
                Succeed(number);
            }
            else
            {
                Remove(number);
                if (Phase != LobbyPhase.Room)
                {
                    Phase = LobbyPhase.Room;
                    ClearReady();
                    ResetKits();
                }

                SyncHumans();
            }

            Changed();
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
                return;
            }
        }

        // Removes a number and moves the team's higher numbers down one place (with their ready flags).
        private void Remove(int number)
        {
            int team = Team(number);
            for (int i = (number - 1 - team) / 2; i < Humans / 2; i++)
            {
                int at = Number(team, i) - 1;
                bool last = i == Humans / 2 - 1;
                _slots[at] = last ? (byte)0 : _slots[at + 2];
                _ready[at] = !last && _ready[at + 2];
            }
        }

        private void Compact()
        {
            for (int team = 0; team < 2; team++)
                for (int i = Humans / 2 - 1; i >= 0; i--)
                    if (_slots[Number(team, i) - 1] == 0) Remove(Number(team, i));
            SyncHumans();
        }

        private void SyncHumans()
        {
            int h0 = Count(0), h1 = Count(1);
            if (h0 != Config.Humans(0) || h1 != Config.Humans(1)) Config = ConfigEdit.Humans(Config, h0, h1);
        }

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

            return new LobbyState(Revision, slots, Host, _hash, Config, Series, Phase, RoomName, Kits, _picks, KitClash);
        }

        private static int Team(int number) => (number - 1) % 2;
        private static int Number(int team, int index) => TeamLineup.HumanNumber(team, index);
    }
}
