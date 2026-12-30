using System;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Lobbies
{
    public sealed partial class Lobby
    {
        internal void SaveOpeningMusic(byte tune)
        {
            if (Opening == null || Opening.Tune == tune && Opening.Track == _matchTrack) return;
            Opening = new MatchOpening(Opening.Config, tune, _matchTrack);
            Changed();
        }

        private void EnterMatch()
        {
            _retrySeries = null;
            Opening = !Cooperative && Config.Mode == MatchMode.Minibattle ? new MatchOpening(Config) : null;
            Phase = LobbyPhase.Match;
            ClearReady();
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
                if (!DrawLocked)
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
                Config = Config.With(team0: Series.Pick(0), team1: Series.Pick(1));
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

        private void SetHomeTeam(int completedGames)
        {
            if (Cooperative || Config.Mode != MatchMode.Minibattle) return;
            int next = Series.HostForNextGame(completedGames, HostInterval);
            if (next != Config.HostTeam) Config = Config.With(hostTeam: next);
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
            newSeries |= _endedEarly || Config.SeriesComplete(Series);
            // Keep the result and statistics in the finished game's orientation.
            // Swap only the next fixture, before drawing any new kits.
            SetHomeTeam(newSeries ? 0 : Series.Games);
            ResetKits();
            if (newSeries || HasEmptyNumber())
            {
                if (newSeries) Series = new Series(_seeds(), Config.AllowSameTeam);
                Phase = LobbyPhase.Room;
                Draft();                                                                    // the teams stay for the next draft
            }
            else Phase = LobbyPhase.TeamSelect;

            ClearReady();
        }

        private string ReturnToTeams(int playerId, ReadOnlySpan<byte> data)
        {
            if (Cooperative) return "only a Minibattle captain";
            string error = _vote.TryDecide(this, playerId, data, Clock(), out var approved);
            if (approved == null) return error;
            switch (approved.Value)
            {
                case ReturnAction.EndSeries:
                    EndSeriesEarly();
                    break;
                case ReturnAction.Rematch:
                    if (Opening == null) return "kickoff unavailable";
                    RestartFixture(Opening);
                    break;
                case ReturnAction.Request:
                    ReopenSelection();
                    break;
                default:
                    throw new InvalidOperationException("Unexpected captain decision.");
            }
            return "";
        }

        private void EndSeriesEarly()
        {
            _retrySeries = null;
            _breakOpen = _musicFresh = false;
            Opening = null;
            ClearFixturePicks();
            if (Series.Games == 0) GoOn(true);
            else
            {
                _endedEarly = true;
                Phase = LobbyPhase.Result;
            }
        }

        private void RestartFixture(MatchOpening opening)
        {
            Config = opening.Config;
            PullLineup(0);
            PullLineup(1);
            _breakOpen = _musicFresh = false;
            _matchTrack = opening.Track;
            ClearReady();
            Phase = LobbyPhase.Tactics;
        }

        private void ReopenSelection()
        {
            // Keep the clubs in Config for the initial cursors and preserve the original draw.
            _retrySeries = Series;
            _breakOpen = false;
            Array.Clear(_draftReady, 0, 2);
            ClearFixturePicks();
            Phase = LobbyPhase.TeamSelect;
            if (HasEmptyNumber()) ResolveVacancies();
            ResetKits();
        }

        private void ClearFixturePicks()
        {
            Series.ClearPick(0);
            Series.ClearPick(1);
            ClearReady();
        }
    }
}
