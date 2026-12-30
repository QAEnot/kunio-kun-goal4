using System;
using System.Linq;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Lobbies
{
    public sealed partial class Lobby
    {
        // Start with an empty roster. Only fresh authenticated connections can reclaim a
        // controller. A draft interrupted before kickoff restarts with the room's settings.
        internal void Restore(LobbyState previous)
        {
            if (previous.Career != null) Career?.Restore(previous.Career);
            RoomName = previous.RoomName;
            Series = previous.Series;
            HostInterval = previous.HostInterval;
            _endedEarly = previous.EndedEarly;
            if (previous.Reselecting) _retrySeries = Series;
            if (previous.Phase == LobbyPhase.Match || previous.Phase == LobbyPhase.Result)
            {
                Phase = previous.Phase;
                Config = previous.Config;
                Opening = previous.Opening;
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
            else
            {
                Config = previous.Config.With(humans0: 0, humans1: 0);
                if (previous.Reselecting)
                {
                    Series.ClearPick(0);
                    Series.ClearPick(1);
                }
            }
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

        internal bool StillCaptain(int player)
        {
            int number = HumanNumberOf(player);
            return number != 0 && IsCaptain(number);
        }

        internal void FinishInvitation(bool joined)
        {
            if (!(_seats.Current is SeatInvite seat)) return;
            if (joined)
            {
                int team = seat.Team;
                byte number = TeamLineup.HumanNumber(team, Config.Humans(team));
                UpdateRoster(c => ConfigEdit.AddHuman(c, team, seat.Position, number));
                _slots[number - 1] = (byte)seat.Guest;
                _players[seat.Guest].Spectator = false;
                _at[team, seat.Position] = seat.Guest;
            }
            _seats.Clear();
            Changed();
        }

        private void ResolveVacancies()
        {
            // TeamLineup requires consecutive odd/even numbers. Vacant tails
            // can become AI without changing a single surviving controller.
            int first = Count(0), second = Count(1);
            if (first + second != _slots.Count(id => id != 0))
            {
                // A hole inside the sequence needs an explicit roster check.
                Phase = LobbyPhase.Room;
                Draft();
                return;
            }
            TeamLineup Trim(int team)
            {
                var old = Config.Lineup(team);
                byte[] controllers = old.Controllers.ToArray();
                for (int i = 0; i < controllers.Length; i++)
                    if (controllers[i] != TeamLineup.Ai && HolderOf(controllers[i]) == 0) controllers[i] = TeamLineup.Ai;
                return new TeamLineup(old.Formation, old.Characters, controllers, old.Captain);
            }
            Config = Config.With(humans0: first, humans1: second, lineup0: Trim(0), lineup1: Trim(1));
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
                UpdateRoster(c => ConfigEdit.Captain(c, team, (byte)next));
                _captain[team] = _slots[next - 1];
                return;
            }
        }

        // Tactics: a line-up edit moves humans between positions; the draft follows (the next Room shows them there).
        private void PullLineup(int side)
        {
            ReadOnlySpan<byte> controllers = Config.Lineup(side).Controllers;
            for (int p = 0; p < Positions; p++) _at[side, p] = controllers[p] == TeamLineup.Ai ? 0 : _slots[controllers[p] - 1];
        }

        // Membership and succession affect both sheets. Validate both before publishing either.
        // Ordinary halftime edits intentionally go to Config alone.
        private void UpdateRoster(Func<MatchConfig, MatchConfig> edit)
        {
            var live = edit(Config);
            if (Phase == LobbyPhase.Match && Opening != null)
                Opening = Opening.WithRoster(edit(Opening.Config));
            Config = live;
        }
    }
}
