using System;
using System.Collections.Generic;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Lobbies;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;

namespace Kunio.Game.Net.Server
{
    /// <summary>One optional observer per live fixture and report history for the current series.
    /// An observer failure stops recording without stopping the authoritative match.</summary>
    internal sealed class MatchReports
    {
        private readonly ServerOptions _options;
        private readonly Action<int, Message> _send;
        private readonly Action<ReportChunk> _broadcast;
        private readonly Action<string> _log;
        private ClassicNetMatch? _match;
        private Core.IMatchObserver? _referee;
        private string[]? _reportNames;
        private Series? _recordedSeries;
        private readonly Dictionary<int, int> _missedGames = new Dictionary<int, int>();
        private Guid _seriesId;

        public MatchReports(ServerOptions options, Action<int, Message> send, Action<ReportChunk> broadcast, Action<string> log)
        {
            _options = options;
            _send = send;
            _broadcast = broadcast;
            _log = log;
        }

        public void Joined(int peer, int completed)
        {
            if (_options.EarlierReports != null && completed > 0) _missedGames[peer] = completed;
        }

        public void Left(int peer) => _missedGames.Remove(peer);

        public void SetName(int number, string name)
        {
            if (_reportNames != null) _reportNames[number] = name;
        }

        public (int Goals, int Shots, int Assists) Totals(int number) =>
            (_referee as Core.IMatchPlayerTotals)?.Totals(number) ?? default;

        public void Begin(INetMatch match, Start start, Lobby lobby)
        {
            if (_options.Referee == null || !(match is ClassicNetMatch classic) || lobby.Config.Mode == MatchMode.PenaltyTraining)
                return;
            if (_recordedSeries != lobby.Series)
            {
                _missedGames.Clear();
                _recordedSeries = lobby.Series;
                _seriesId = start.Squad == null ? Guid.NewGuid() : lobby.Career!.Book.Id;
            }
            var names = new string[Lobby.Humans + 1];
            for (int n = 1; n <= Lobby.Humans; n++)
            {
                int id = lobby.HolderOf(n);
                names[n] = lobby.HasPlayer(id) ? lobby.NameOf(id) : "";
            }
            try
            {
                _referee = _options.Referee(start, names, _seriesId);
                _match = classic;
                _reportNames = names;
                classic.Match.Facts = new List<Core.MatchFact>();
            }
            catch (Exception e) { _log($"referee unavailable: {e.Message}"); }
        }

        public void Record()
        {
            if (_referee == null || _match == null) return;
            try { _referee.Record(_match.Match.Ram, _match.Match.Humans, _match.Match.Facts!); }
            catch (Exception e)
            {
                _log($"referee stopped: {e.Message}");
                End();
            }
        }

        // Reconnected players and late spectators only need games from before
        // their current connection. Send them before the final LobbyState.
        public void DeliverMissed(Series series)
        {
            if (_recordedSeries != series || _options.EarlierReports == null || _missedGames.Count == 0) return;
            try
            {
                // Read and compress each game once, even when several peers joined late.
                int lastMissing = 0;
                foreach (int count in _missedGames.Values) lastMissing = Math.Max(lastMissing, count);
                foreach (var report in _options.EarlierReports(_seriesId, Math.Min(lastMissing, series.Games)))
                {
                    foreach (var chunk in ReportChunk.Split(report.Bytes))
                        foreach (var pair in _missedGames)
                            if (pair.Value >= report.Game) _send(pair.Key, chunk);
                }
            }
            catch (Exception e) { _log($"earlier match reports unavailable: {e.Message}"); }
            _missedGames.Clear();
        }

        public void End(bool finished = false)
        {
            if (_referee == null) return;
            _reportNames = null;
            var observer = _referee;
            _referee = null;
            if (_match != null) _match.Match.Facts = null;
            _match = null;
            try
            {
                observer.End(finished);
                if (!finished || !(observer is Core.IMatchResultSource source)) return;
                foreach (var chunk in ReportChunk.Split(source.ExportResult())) _broadcast(chunk);
            }
            catch (Exception e) { _log($"referee export failed: {e.Message}"); }
        }
    }
}
