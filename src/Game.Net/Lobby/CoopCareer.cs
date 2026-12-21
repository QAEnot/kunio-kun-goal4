using System;
using System.IO;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Lobbies
{
    /// <summary>One campaign on the host. A checkpoint contains completed matches only.
    /// Each four-byte record is opponent index, goals, goals against and the draw frame.</summary>
    internal sealed class CoopCareer
    {
        private readonly ClassicPrgRom _rom;
        private readonly string? _path;
        private ClassicCareer _season;
        private int _opponent;
        private bool _saveFailed;
        private bool _badFile;

        public CoopCareer(ClassicPrgRom rom, string? path)
        {
            _rom = rom;
            _path = path;
            _season = new ClassicCareer(rom);
            if (path == null || !File.Exists(path)) return;
            try
            {
                using var file = File.OpenRead(path);
                if (file.Length > 161 || file.ReadByte() != 1) throw new FormatException();
                using var reader = new BinaryReader(file);
                Replay(reader.ReadBytes((int)file.Length - 1));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException ||
                e is ArgumentException || e is InvalidOperationException)
            {
                // Keep a damaged checkpoint intact. The room can still play in memory.
                _badFile = _saveFailed = true;
            }
        }

        public bool Active { get; private set; }
        public bool Cup => _season.Cup;
        public bool Finished => _season.End != CareerEnd.None;
        public int Rival => _season.Team(_opponent);

        public void Enter()
        {
            if (Finished)
            {
                _season = new ClassicCareer(_rom);
                _opponent = 0;
            }
            Active = true;
        }

        public void Leave() => Active = false;

        public void Cycle(int direction)
        {
            if (_season.Cup || Finished) return;
            for (int i = 0; i < ClassicCareer.TeamsCount; i++)
            {
                _opponent = (_opponent + direction + ClassicCareer.TeamsCount) % ClassicCareer.TeamsCount;
                if (_season.Available(_opponent)) return;
            }
        }

        private static void Score(ClassicCareer season, int opponent, int goals, int against, byte frame)
        {
            season.RecordResult(opponent, goals, against, frame);
            if (!season.Cup && season.Qualified) season.JoinCup();
        }

        public void Finish(int goals, int against, byte frame)
        {
            Score(_season, _opponent, goals, against, frame);
            Advance();
            if (_path == null || _badFile) return;
            try
            {
                string temporary = _path + ".tmp";
                using (var stream = File.Create(temporary))
                {
                    stream.WriteByte(1);
                    stream.Write(History());
                }
                if (File.Exists(_path)) File.Replace(temporary, _path, null);
                else File.Move(temporary, _path);
                _saveFailed = false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _saveFailed = true;
            }
        }

        private void Advance()
        {
            if (Finished) return;
            if (_season.Cup) _opponent = _season.NextOpponent;
            else Cycle(1);
        }

        private byte[] History()
        {
            var bytes = new byte[4 * _season.Count];
            for (int i = 0; i < _season.Count; i++)
            {
                CareerGame game = _season.Game(i);
                bytes[4 * i] = (byte)game.Opponent;
                bytes[4 * i + 1] = (byte)game.Goals;
                bytes[4 * i + 2] = (byte)game.Against;
                bytes[4 * i + 3] = game.Frame;
            }
            return bytes;
        }

        private void Replay(byte[] history)
        {
            if (history.Length % 4 != 0 || history.Length > 160) throw new FormatException();
            var season = new ClassicCareer(_rom);
            for (int i = 0; i < history.Length; i += 4)
                Score(season, history[i], history[i + 1], history[i + 2], history[i + 3]);
            _season = season;
            if (season.Last is CareerGame last)
            {
                _opponent = last.Opponent;
                Advance();
            }
        }

        internal void Restore(CareerState state)
        {
            Replay(state.History);
            for (int i = 0; i < ClassicCareer.TeamsCount; i++)
                if (_season.Available(i) && _season.Team(i) == state.Rival) _opponent = i;
            Active = true;
        }

        public CareerState? Snapshot() => !Active ? null : new CareerState(_season.Wins, _season.Points,
            _season.CupRound, _season.End, Rival, _season.Meetings(_opponent), _season.Award(_opponent),
            _saveFailed, _path != null, History());
    }
}
