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
        internal CareerBook Book { get; private set; }
        private ClassicCareer _season => Book.Season;
        private int _opponent { get => Book.Opponent; set => Book.Opponent = value; }
        internal JapanSquad Squad => JapanSquad.From(_season.Save(), _season.CupRound);
        private byte[]? _checkpoint;
        private readonly System.Collections.Generic.Queue<CareerEvent> _events = new System.Collections.Generic.Queue<CareerEvent>();
        internal void Log(CareerEvent entry)
        {
            if (_events.Count == 8) _events.Dequeue();
            _events.Enqueue(entry);
        }
        private bool _saveFailed;
        private bool _badFile;

        public CoopCareer(ClassicPrgRom rom, string? path)
        {
            _rom = rom;
            _path = path;
            Book = new CareerBook(rom);
            if (path == null || !File.Exists(path)) return;
            try
            {
                using var file = File.OpenRead(path);
                if (file.Length > CareerBook.Limit) throw new FormatException();
                using var reader = new BinaryReader(file);
                var data = reader.ReadBytes((int)file.Length);
                if (data.Length > 0 && data[0] == 1) Replay(data.AsSpan(1).ToArray());
                else Book = CareerBook.Decode(_rom, data);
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
                Book = new CareerBook(_rom);
                _events.Clear();
                _checkpoint = null;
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

        public void Replace(ReadOnlySpan<byte> bytes)
        {
            var book = bytes.IsEmpty ? new CareerBook(_rom) : CareerBook.Decode(_rom, bytes);
            if (book.Season.End != CareerEnd.None) throw new ArgumentException("Completed season.");
            Book = book;
            _events.Clear();
            _checkpoint = null;
            Save();
        }

        public void Finish(int goals, int against, byte frame, Appearance[]? participants = null)
        {
            Book.Record(_opponent, goals, against, frame);
            Book.Players.Add(participants ?? EmptyPlayers());
            Advance();
            Save();
        }

        private static Appearance[] EmptyPlayers() => Array.ConvertAll(new int[6], _ => new Appearance(""));

        public void Save()
        {
            if (Book.Revision < uint.MaxValue) Book.Revision++;
            _checkpoint = Book.Encode();
            if (_path == null || _badFile) return;
            try
            {
                string temporary = _path + ".tmp";
                using (var stream = File.Create(temporary))
                {
                    stream.Write(_checkpoint);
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
            var book = new CareerBook(_rom);
            for (int i = 0; i < history.Length; i += 4)
            {
                book.Record(history[i], history[i + 1], history[i + 2], history[i + 3]);
                book.Players.Add(EmptyPlayers());
                book.Revision++;
            }
            Book = book;
            if (_season.Last is CareerGame last)
            {
                _opponent = last.Opponent;
                Advance();
            }
        }

        internal void Restore(CareerState state)
        {
            Book = CareerBook.Decode(_rom, state.Checkpoint.Span);
            _checkpoint = null;
            _events.Clear();
            foreach (var entry in state.Events) Log(entry);
            for (int i = 0; i < ClassicCareer.TeamsCount; i++)
                if (_season.Available(i) && _season.Team(i) == state.Rival) _opponent = i;
            Active = true;
        }

        public CareerState? Snapshot() => !Active ? null : new CareerState(_season.Wins, _season.Points,
            _season.CupRound, _season.End, Rival, _season.Meetings(_opponent), _season.Award(_opponent),
            _saveFailed, _path != null, History())
            { Checkpoint = _checkpoint ??= Book.Encode(), Events = _events.ToArray() };
    }
}
