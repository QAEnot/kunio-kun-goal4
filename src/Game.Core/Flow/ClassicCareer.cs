using System;
using System.Collections.Generic;

namespace Kunio.Game.Core.Flow
{

    /// <summary>Between-match data only. Replaying the results rebuilds the draw and standings using the same tables as play.</summary>
    public sealed class CareerGame
    {
        public int Opponent { get; }
        public int Goals { get; }
        public int Against { get; }
        public byte Frame { get; }
        public bool Cup { get; }

        public CareerGame(int opponent, int goals, int against, byte frame, bool cup)
        {
            Opponent = opponent;
            Goals = goals;
            Against = against;
            Frame = frame;
            Cup = cup;
        }
    }

    public sealed class CareerSave
    {
        public int Version { get; }
        public CareerGame[] Games { get; }
        public bool Cup { get; }
        public byte[] Order { get; }
        // Versions 1-2 stored only mood. From version 3 this is the whole $05D5 condition byte.
        public byte[] Mood { get; }
        public ushort Seed { get; }
        public byte Formation { get; }
        public byte? Plan { get; }
        public int Difficulty { get; }
        public int Humans { get; }
        public int? PreparedOpponent { get; }
        public ushort WeatherSeed { get; }

        public CareerSave(int version, CareerGame[] games, bool cup, byte[] order, byte[] mood, ushort seed, byte formation = 0, byte? plan = null,
            int difficulty = 1, int humans = 1, int? preparedOpponent = null, ushort weatherSeed = 0)
        {
            Version = version;
            Games = games;
            Cup = cup;
            Order = order;
            Mood = mood;
            Seed = seed;
            Formation = formation;
            Plan = plan;
            Difficulty = difficulty;
            Humans = humans;
            PreparedOpponent = preparedOpponent;
            WeatherSeed = weatherSeed;
        }
    }

    public enum CareerItem { Shoes, Support, Drink, Boots, Towel, SecretTape, IdolBook, Teddy, Anime, Plum, Salmon, Love }
    public enum CareerContact { Misako, League, Takashi, Hotline }
    public enum CareerEnd { None, Champion, RunnerUp, Eliminated, MissedQualification }

    /// <summary>Local Japan league, entry $81. Modern screens replace menus 2, 4, E and F. No network MatchConfig.</summary>
    public sealed class ClassicCareer
    {
        public const int TeamsCount = 12, MaxMeetings = 3, RequiredWins = 16, RequiredPoints = 70;
        private readonly ClassicPrgRom _rom;
        private readonly byte[] _league = new byte[ClassicMatch.StateSize];
        private readonly List<CareerGame> _games = new List<CareerGame>();
        private readonly byte[] _order = new byte[12], _condition = new byte[12];
        private byte[]? _break;
        private int _playing = -1;
        private ushort _seed, _weatherSeed;
        private int? _preparedOpponent;

        public ClassicCareer(ClassicPrgRom rom, int difficulty = 1, int humans = 1)
        {
            if ((uint)difficulty > 2) throw new ArgumentOutOfRangeException(nameof(difficulty));
            if (humans < 1 || humans > 2) throw new ArgumentOutOfRangeException(nameof(humans));
            Difficulty = difficulty;
            Humans = humans;
            _rom = rom;
            ClassicPowerOn.Run(_league, rom);
            _league[0x57] = (byte)(0x80 | difficulty);
            ClassicStartDefaults.Initialize(_league);
            _seed = SeedOf(_league);
            ReadTeam(_league);
            Plan = _league[0x5D3];
        }

        public int Difficulty { get; }
        public int Humans { get; }
        public CareerGame Game(int index) => _games[index];

        // 05:B501: six initial entries, followed by one, two, then one winner.
        // Entries not filled yet would look like Japan if read as zero.
        public int BracketTeam(int slot)
        {
            if (!Cup || (uint)slot >= 10) throw new InvalidOperationException();
            int filled = CupRound == 0 ? 6 : CupRound == 1 ? 7 : CupRound == 2 ? 9 : 10;
            return slot >= filled ? -1 : Teams.FromEngine(_league[0x54B + slot] & 15, 0).Team;
        }

        public Formation Shape { get; private set; }
        public byte Plan { get; private set; }

        private void RequireLocker()
        {
            if (End != CareerEnd.None || (_playing >= 0 && !HalfTime))
                throw new InvalidOperationException("The locker room is closed.");
        }

        // 05:9CEA packs attack, shots, defence and keeper into two bits each.
        public void SetTactics(Formation formation, byte plan)
        {
            RequireLocker();
            if ((byte)formation > (byte)Formation.F221) throw new ArgumentOutOfRangeException(nameof(formation));
            for (int shift = 0; shift < 8; shift += 2)
                if (((plan >> shift) & 3) == 3) throw new ArgumentOutOfRangeException(nameof(plan));
            Shape = formation;
            Plan = plan;
        }

        // 05:A90F. Advance the same seed that the next half will use. The frame only chooses the wording.
        public (byte Question, byte Reply) Talk(int player, byte frame)
        {
            RequireLocker();
            if ((uint)player >= _condition.Length) throw new ArgumentOutOfRangeException(nameof(player));
            RestoreSeed(_league);
            _league[0x5D5 + player] = _condition[player];
            ClassicMenuScreen0D.RandomChange(_league, _rom, player);
            _condition[player] = _league[0x5D5 + player];
            _seed = SeedOf(_league);
            return (ClassicMenuScreen0D.Question(_rom, frame), ClassicMenuScreen0D.Reply(_rom, player, _condition[player], frame));
        }

        public int Wins => _league[0x558];
        public int Losses => _league[0x557];
        public int Points => _league[0x555];
        public bool Qualified => Wins >= RequiredWins && Points >= RequiredPoints; // 05:B2C3..B2D6
        public bool Cup => _league[0x54A] < 0x80;
        public int CupRound => Cup ? _league[0x54A] : -1;
        public int NextOpponent { get; private set; } = -1;
        public int Playing => _playing;
        public bool HalfTime => _break != null;
        public CareerEnd End { get; private set; }
        public CareerGame? Last => _games.Count == 0 ? null : _games[^1];
        public int Count => _games.Count;
        public int Player(int position) => _order[position];
        public int Mood(int player) => _condition[player] & 15;
        public int FirstItem => ClassicMenuScreen0D.FirstItem(Wins);
        public int BonusHp(int player) => ClassicTeamStats.EquipmentHp(_rom, _condition[player]);

        public bool Equipped(int player, CareerItem item)
        {
            int flags = _condition[player];
            switch (item)
            {
                case CareerItem.Shoes: return (flags & 0x80) != 0;
                case CareerItem.Boots: return (flags & 0x40) != 0;
                case CareerItem.Support: return (flags & 0x30) == 0x10;
                case CareerItem.Drink: return (flags & 0x30) == 0x20;
                case CareerItem.Towel: return (flags & 0x30) == 0x30;
                default: return false;
            }
        }

        // A preview reads only the reaction table. No RNG draw and no change to the player.
        public int Preference(int player, CareerItem item)
        {
            CheckGift(player, item);
            if (item < CareerItem.Towel) return 0;
            Span<byte> scratch = stackalloc byte[0x21];
            return ClassicMenuScreen0D.Reaction(scratch, _rom, (int)item - 4, player);
        }

        private static void CheckGift(int player, CareerItem item)
        {
            if ((uint)player >= 12) throw new ArgumentOutOfRangeException(nameof(player));
            if ((uint)item > (uint)CareerItem.Love) throw new ArgumentOutOfRangeException(nameof(item));
        }

        public void Give(int player, CareerItem item)
        {
            RequireLocker();
            CheckGift(player, item);
            if ((int)item < FirstItem) throw new InvalidOperationException("Item locked.");
            RestoreSeed(_league);
            _league[0x5D5 + player] = _condition[player];
            ClassicMenuScreen0D.Give(_league, _rom, player, (int)item);
            _condition[player] = _league[0x5D5 + player];
            _seed = SeedOf(_league);
        }

        public void Call(CareerContact contact)
        {
            RequireLocker();
            if ((uint)contact > (uint)CareerContact.Hotline) throw new ArgumentOutOfRangeException(nameof(contact));
            RestoreSeed(_league);
            _condition.CopyTo(_league, 0x5D5);
            ClassicMenuScreen0D.Call(_league, _rom, (int)contact);
            Array.Copy(_league, 0x5D5, _condition, 0, _condition.Length);
            _seed = SeedOf(_league);
        }
        public (int Japan, int Rival) HalfScore => _break == null ? default : (DecimalScore(_break[0x52E]), DecimalScore(_break[0x52F]));

        private void RestoreSeed(Span<byte> ram)
        {
            ram[0x45] = (byte)_seed;
            ram[0x46] = (byte)(_seed >> 8);
        }

        private static ushort SeedOf(ReadOnlySpan<byte> ram) => (ushort)(ram[0x45] | ram[0x46] << 8);
        private static int DecimalScore(byte v) => (v >> 4) * 10 + (v & 15);
        private static byte Bcd(int v) => (byte)(v / 10 * 16 + v % 10);
        private int Table(int i, int offset)
        {
            if ((uint)i >= TeamsCount) throw new ArgumentOutOfRangeException(nameof(i));
            return ClassicHalfTimeMenu.Bank05(_rom, 0x89F9 + 2 * i + offset);
        }
        private int Engine(int i) => Table(i, 0) & 15;
        public int Team(int i) => Teams.FromEngine(Engine(i), 0).Team;
        public int Meetings(int i) => _league[0x53E + Table(i, 1)] & 3;
        public int Award(int i)
        {
            // Preview the same B3DE calculation on a win with no accrued points.
            Span<byte> preview = stackalloc byte[ClassicMatch.StateSize];
            preview.Clear();
            preview[0x57] = (byte)(0x80 | Difficulty);
            preview[0x52D] = (byte)Engine(i);
            preview[0x52A] = preview[0x52E] = 1;
            ClassicMenuScreen0E.Tally(preview, _rom);
            return preview[0x555];
        }

        public bool Available(int i) => End == CareerEnd.None && (uint)i < TeamsCount &&
            (Cup ? NextOpponent == i : Meetings(i) < MaxMeetings);

        public void JoinCup()
        {
            if (Cup || !Qualified || _playing >= 0) throw new InvalidOperationException();
            _preparedOpponent = null;
            _league[0x54A] = 0; // 05:B3BD
            if (Difficulty == 0) _league[0x57] |= 1; // 05:B3C7: easy becomes normal in the cup.
            Draw();
        }

        private void Draw()
        {
            ClassicMenuScreen0F.AdvanceBracket(_league, _rom);
            for (int i = 0; i < TeamsCount; i++)
                if (Engine(i) == (_league[0x52D] & 15)) { NextOpponent = i; return; }
            throw new InvalidOperationException("Unknown cup opponent.");
        }

        private void ReadTeam(ReadOnlySpan<byte> ram)
        {
            for (int i = 0; i < 6; i++) _order[i] = ram[0x532 + 2 * i];
            int n = 6;
            for (byte i = 0; i < 12; i++)
            {
                _condition[i] = ram[0x5D5 + i];
                if (Array.IndexOf(_order, i, 0, 6) < 0) _order[n++] = i;
            }
        }

        public void Swap(int first, int second)
        {
            RequireLocker();
            (_order[first], _order[second]) = (_order[second], _order[first]);
        }

        // The original chooses the environment before menu 4. Keep that draw separate from later
        // conversations. Rebuild the environment from its initial seed after a pre-match save.
        public void EnterLocker(int opponent)
        {
            RequireLocker();
            if (!Available(opponent)) throw new InvalidOperationException("Match unavailable.");
            if (_break != null || _preparedOpponent == opponent) return;
            var ram = Prepare(opponent);
            _preparedOpponent = opponent;
            _weatherSeed = _seed;
            _seed = SeedOf(ram);
        }

        private byte[] Prepare(int opponent)
        {
            if (!Available(opponent) || (_playing >= 0 && (_break == null || opponent != _playing)))
                throw new InvalidOperationException("Match unavailable.");
            if (_break != null) return _break;
            var ram = new byte[ClassicMatch.StateSize];
            ClassicPowerOn.Run(ram, _rom);
            ram[0x57] = _league[0x57];
            ram[0x5D] = (byte)Humans;
            ClassicStartDefaults.Initialize(ram);
            ushort weather = _preparedOpponent == opponent ? _weatherSeed : _seed;
            ram[0x45] = (byte)weather;
            ram[0x46] = (byte)(weather >> 8);
            ram[0x54A] = _league[0x54A];
            ram[0x5CA] = (byte)opponent;
            ClassicMenuScreen2.TakeTeam(ram, _rom);
            ClassicStartReset.Initialize(ram, _rom);
            if (Cup) { ram[0x529] = 4; ram[0x55A] = 6; } // 05:B4AE
            return ram;
        }

        // Same initial environment and break wetness as kickoff. A preview never consumes the career seed.
        public (int Wetness, FieldSurface Surface, int Rain, int Wind, int Lightning, int Tornado) Forecast(int opponent)
        {
            var ram = Prepare(opponent);
            return (ClassicSecondHalfSetup.Wetness(ram, _rom) >> 4, (FieldSurface)(ram[0x5FB] & 3),
                ram[0x494] & 15, ram[0x494] >> 4, (ram[0x495] >> 2) & 3, (ram[0x495] >> 4) & 3);
        }

        public byte[] StartHalf(int opponent)
        {
            byte[] ram = Prepare(opponent);
            if (_break != null || _preparedOpponent == opponent) RestoreSeed(ram);
            _preparedOpponent = null;
            ram[0x530] = (byte)Shape;
            ram[0x5D3] = Plan;
            _condition.CopyTo(ram, 0x5D5);
            for (int i = 0; i < 6; i++) ram[0x532 + 2 * i] = _order[i];
            ClassicStartTransition.Run(ram, _rom);
            MatchStarter.MenuRemains(ram);
            _break = null;
            _playing = opponent;
            return ram;
        }

        // Stop at the transition before the original menu draws. A result is accepted exactly once.
        public bool LeaveField(ReadOnlySpan<byte> ram)
        {
            if (_playing < 0 || _break != null || ram[0x58] == 0) return false;
            if ((ram[0x52D] & 15) != Engine(_playing)) throw new InvalidOperationException("Unexpected opponent.");
            if (ram[0x58] == 2 && ram[0x59] == 4)
            {
                _break = ram.ToArray();
                _seed = SeedOf(ram);
                ReadTeam(ram);
                return true;
            }
            if (!(ram[0x58] == 2 && ram[0x59] == 0x0E || ram[0x58] == 3 && ram[0x59] == 0))
                throw new InvalidOperationException("Unexpected league transition.");
            var result = new CareerGame(_playing, DecimalScore(ram[0x52E]), DecimalScore(ram[0x52F]), ram[0x300], Cup);
            ReadTeam(ram);
            _seed = SeedOf(ram);
            _playing = -1;
            Record(result);
            return true;
        }

        // The network match owns the live roster. Keep the saved bench order intact.
        public void CaptureConditions(ReadOnlySpan<byte> ram)
        {
            if (_playing >= 0 || ram.Length < ClassicMatch.StateSize) throw new InvalidOperationException();
            ram.Slice(0x5D5, _condition.Length).CopyTo(_condition);
            _seed = SeedOf(ram);
        }

        // An external match host supplies the final score in Japan/rival order.
        public void RecordResult(int opponent, int goals, int against, byte frame)
        {
            if (_playing >= 0) throw new InvalidOperationException("A local match is in progress.");
            Record(new CareerGame(opponent, goals, against, frame, Cup));
        }

        private void Record(CareerGame g)
        {
            if (g == null || (uint)g.Goals > 99 || (uint)g.Against > 99 || g.Goals == g.Against)
                throw new ArgumentException("Invalid match result.");
            if (g.Cup && !Cup) JoinCup();
            if (Cup != g.Cup || !Available(g.Opponent)) throw new ArgumentException("Invalid match order.");
            _games.Add(g);
            _league[0x300] = g.Frame;
            _league[0x52D] = (byte)(Engine(g.Opponent) | 0x80);
            _league[0x52E] = Bcd(g.Goals);
            _league[0x52F] = Bcd(g.Against);
            _league[0x52A] = (byte)(g.Goals > g.Against ? 1 : 0);
            _league[0x52B] = (byte)(_league[0x52A] ^ 1);
            if (!Cup)
            {
                ClassicMenuScreen0E.Tally(_league, _rom);
                if (Wins == TeamsCount * MaxMeetings) JoinCup();
                else if (!Qualified && _games.Count == TeamsCount * MaxMeetings) End = CareerEnd.MissedQualification;
                return;
            }
            _league[0x58] = 0;
            _league[0x59] = 0x0A;
            ClassicMatchFlow.NextSubScreen(_league);
            if (_league[0x58] == 3)
                End = _league[0x61F] switch { 0 => CareerEnd.Champion, 1 => CareerEnd.RunnerUp, _ => CareerEnd.Eliminated };
            else Draw();
        }

        public CareerSave Save()
        {
            if (_playing >= 0) throw new InvalidOperationException("Save between games.");
            return new CareerSave(4, _games.ToArray(), Cup, (byte[])_order.Clone(), (byte[])_condition.Clone(),
                _seed, (byte)Shape, Plan, Difficulty, Humans, _preparedOpponent, _weatherSeed);
        }

        public static ClassicCareer Load(ClassicPrgRom rom, CareerSave save)
        {
            if (save == null || (save.Version < 1 || save.Version > 4) || save.Order?.Length != 12 || save.Mood?.Length != 12 ||
                save.Games == null || save.Games.Length > 40)
                throw new ArgumentException("Invalid career.");
            var c = save.Version < 4 ? new ClassicCareer(rom) : new ClassicCareer(rom, save.Difficulty, save.Humans);
            for (byte i = 0; i < 12; i++)
                if (Array.IndexOf(save.Order, i) < 0 || (save.Version < 3 && save.Mood[i] > 15)) throw new ArgumentException("Invalid team.");
            if (save.Version >= 2)
                c.SetTactics((Formation)save.Formation, save.Plan ?? throw new ArgumentException("Missing tactics."));
            foreach (CareerGame g in save.Games) c.Record(g);
            if (save.Cup && !c.Cup) c.JoinCup();
            if (save.Cup != c.Cup) throw new ArgumentException("Invalid stage.");
            save.Order.CopyTo(c._order, 0);
            save.Mood.CopyTo(c._condition, 0);
            for (int i = 0; i < 12; i++)
                for (int locked = 0; locked < c.FirstItem; locked++)
                    if (c.Equipped(i, (CareerItem)locked)) throw new ArgumentException("Locked equipment.");
            if (save.Version >= 4 && save.PreparedOpponent is int opponent)
            {
                if (!c.Available(opponent)) throw new ArgumentException("Invalid pending opponent.");
                c._preparedOpponent = opponent;
                c._weatherSeed = save.WeatherSeed;
            }
            c._seed = save.Seed;
            return c;
        }
    }
}
