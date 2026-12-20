using System.Text.Json;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests.Flow;

public class ClassicCareerTests
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
    }

    private static ClassicCareer Reload(ClassicPrgRom rom, ClassicCareer c) =>
        ClassicCareer.Load(rom, JsonSerializer.Deserialize<CareerSave>(JsonSerializer.Serialize(c.Save()))!);

    private static void Play(ClassicCareer c, int i, bool win)
    {
        byte[] ram = c.StartHalf(i);
        ram[0x59] = 0x0A;
        ram[win ? 0x52E : 0x52F] = 0x12;
        ram[win ? 0x52A : 0x52B] = 1;
        ClassicMatchFlow.NextSubScreen(ram);
        Assert.True(c.LeaveField(ram));
        Assert.False(c.LeaveField(ram));
        Assert.Equal(12, win ? c.Last!.Goals : c.Last!.Against);
    }

    [SkippableTheory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    public void SeasonOptionsAndForecastReachKickoff(int difficulty, int humans)
    {
        var rom = Rom();
        for (int i = 0; i < 12; i++)
        {
            var c = Reload(rom, new ClassicCareer(rom, difficulty, humans));
            Assert.Equal(humans, c.Humans);
            Assert.Equal(difficulty, c.Difficulty);
            var seed = c.Save().Seed;
            var forecast = c.Forecast(i);
            Assert.Equal(forecast, c.Forecast(i));
            Assert.Equal(seed, c.Save().Seed);
            Assert.InRange(forecast.Rain, 0, 4);
            Assert.InRange(forecast.Wind, 0, 4);
            Assert.InRange((int)forecast.Surface, 0, 2);
            c.EnterLocker(i);
            c.Talk(5, 0);
            c = Reload(rom, c);
            var postTalk = c.Save().Seed;
            c.EnterLocker(i);
            Assert.Equal(postTalk, c.Save().Seed);
            Assert.Equal(forecast, c.Forecast(i));
            var ram = c.StartHalf(i);
            Assert.Equal(0x80 | difficulty, ram[0x57]);
            Assert.Equal(forecast.Wetness, ram[0x5FB] >> 4);
            Assert.Equal((int)forecast.Surface, ram[0x5FB] & 3);
            Assert.Equal(forecast.Wind * 16 + forecast.Rain, ram[0x494]);
            Assert.Equal(forecast.Tornado, (ram[0x495] >> 4) & 3);
            Assert.Equal(forecast.Lightning, (ram[0x495] >> 2) & 3);
            ClassicKickoffSetup.Run(ram, rom);
            Assert.Equal(0, ram[0x568]);
            Assert.Equal(humans == 2 ? 10 : 255, ram[0x569]);
            Assert.Equal(humans == 2 ? 0 : 128, ram[0x65A] & 128);
        }
    }

    [SkippableFact]
    public void EasyCupAndVisibleBracketUseTheSameDrawAsTheNextMatch()
    {
        var rom = Rom();
        var c = new ClassicCareer(rom, 0, 2);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicCareer(rom, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClassicCareer(rom, 1, 3));
        for (int i = 0; !c.Qualified; i++) Play(c, i / 3, true);
        if (!c.Cup) c.JoinCup();
        while (c.End == CareerEnd.None)
        {
            c = Reload(rom, c);
            var pairs = new[] { (4, 5), (1, 2), (3, 6), (7, 8), (0, 9) };
            int team = c.Team(c.NextOpponent);
            Assert.Contains(pairs, pair =>
                (c.BracketTeam(pair.Item1) == 0 && c.BracketTeam(pair.Item2) == team) ||
                (c.BracketTeam(pair.Item2) == 0 && c.BracketTeam(pair.Item1) == team));
            if (c.CupRound < 3) Assert.Equal(-1, c.BracketTeam(9));
            var ram = c.StartHalf(c.NextOpponent);
            Assert.Equal(0x81, ram[0x57]);
            Assert.Equal(2, ram[0x5D]);
            ram[0x59] = 0x0A;
            ram[0x52A] = ram[0x52E] = 1;
            ClassicMatchFlow.NextSubScreen(ram);
            Assert.True(c.LeaveField(ram));
        }
        Assert.Equal(CareerEnd.Champion, c.End);
        Assert.Equal(0, Reload(rom, c).Difficulty);
    }

    [SkippableFact]
    public void QualificationAndSave()
    {
        var rom = Rom();
        var c = new ClassicCareer(rom);
        int[] teams = Enumerable.Range(0, 12).OrderBy(c.Award).ToArray();
        Assert.Equal(12, teams.Select(c.Team).Distinct().Count());
        c.Swap(0, 11);
        for (int i = 0; i < 20; i++)
        {
            int o = teams[i / 3];
            Play(c, o, true);
            c = Reload(rom, c);
            Assert.Equal(11, c.Player(0));
            Assert.Equal(i == 19, c.Qualified);
            Assert.Equal(i % 3 != 2, c.Available(o));
        }
        Assert.Equal(70, c.Points);
        c.JoinCup();
        Assert.Equal(0, c.CupRound);
        Play(c, c.NextOpponent, false);
        Assert.Equal(CareerEnd.Eliminated, Reload(rom, c).End);
    }

    [SkippableTheory]
    [InlineData(16, 86, 0, true)]
    [InlineData(17, 91, 1, false)]
    [InlineData(24, 120, 1, true)]
    [InlineData(36, 156, 1, true)]
    public void CupAndFinals(int wins, int points, int first, bool champion)
    {
        var rom = Rom();
        var c = new ClassicCareer(rom);
        int[] teams = Enumerable.Range(0, 12).OrderByDescending(c.Award).ToArray();
        for (int i = 0; i < wins; i++)
        {
            Play(c, teams[i / 3], true);
            Assert.Equal(i >= 15, c.Qualified);
        }
        Assert.Equal(points, c.Points);
        Assert.Equal(wins == 36, c.Cup);
        if (!c.Cup) c.JoinCup();
        for (int round = first; round <= 3; round++)
        {
            var next = Reload(rom, c);
            Assert.Equal(round, next.CupRound);
            Assert.Equal(c.NextOpponent, next.NextOpponent);
            if (round == 3) Assert.Equal(2, next.Team(next.NextOpponent)); // Italy in Teams
            c = next;
            Play(c, c.NextOpponent, round < 3 || champion);
        }
        Assert.Equal(champion ? CareerEnd.Champion : CareerEnd.RunnerUp, Reload(rom, c).End);
    }

    [SkippableFact]
    public void ExhaustionAndBadSaves()
    {
        var rom = Rom();
        var c = new ClassicCareer(rom);
        for (int i = 0; i < 36; i++) Play(c, i / 3, false);
        Assert.Equal(CareerEnd.MissedQualification, Reload(rom, c).End);
        Assert.Equal(36, c.Losses);
        Assert.Throws<InvalidOperationException>(() => c.StartHalf(0));
        CareerSave save = c.Save();
        save.Order[1] = save.Order[0];
        Assert.Throws<ArgumentException>(() => ClassicCareer.Load(rom, save));
        save = c.Save();
        save.Games[0] = new CareerGame(99, 2, 1, 0, false);
        Assert.Throws<ArgumentException>(() => ClassicCareer.Load(rom, save));
    }

    [SkippableFact]
    public void ConversationUsesTheOriginalTableAndCarriesTheSeedAcrossSave()
    {
        var rom = Rom();
        var c = new ClassicCareer(rom);
        int player = 11;
        var seen = new HashSet<int>();
        for (int i = 0; i < 128; i++)
        {
            var next = NesRandom.Advance(c.Save().Seed);
            int before = c.Mood(player);
            var delta = (sbyte)rom.ReadByte(ClassicRomAddress.Source(5, (ushort)(0xB07C + (next & 7))));
            var (question, reply) = c.Talk(player, (byte)i);
            Assert.InRange(question, (byte)13, (byte)15);
            Assert.InRange(reply, (byte)16, (byte)35);
            Assert.Equal(Math.Clamp(before + delta, 0, 15), c.Mood(player));
            seen.Add(Math.Sign(c.Mood(player) - before));
            if (c.Mood(player) >= 12) Assert.Equal(0x10 + player, reply);
            else Assert.Equal(i & 1, reply & 1);
            c = Reload(rom, c);
            Assert.Equal(next, c.Save().Seed);
            Assert.Equal(8, c.Mood(0));
        }
        Assert.Contains(-1, seen);
        Assert.Contains(1, seen);
        Assert.Throws<ArgumentOutOfRangeException>(() => c.Talk(12, 0));
    }

    [SkippableFact]
    public void TacticsSurviveReloadAndOldSavesHaveTheClassicDefaults()
    {
        var rom = Rom();
        var c = new ClassicCareer(rom);
        var s = c.Save();
        var old = ClassicCareer.Load(rom, JsonSerializer.Deserialize<CareerSave>(
            JsonSerializer.Serialize(new { Version = 1, s.Games, s.Cup, s.Order, s.Mood, s.Seed }))!);
        Assert.Equal(Formation.F212, old.Shape);
        Assert.Equal(0x55, old.Plan);
        Assert.Throws<ArgumentOutOfRangeException>(() => c.SetTactics((Formation)3, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => c.SetTactics(Formation.F122, 0xC0));
        c.SetTactics(Formation.F122, 0);
        c = Reload(rom, c);
        Assert.Equal(0, c.Plan);
        var ram = c.StartHalf(0);
        Assert.Equal(1, ram[0x530]);
        Assert.Equal(0, ram[0x5D3]);
        Assert.Throws<InvalidOperationException>(() => c.Talk(0, 0));
        Assert.Throws<InvalidOperationException>(() => c.SetTactics(Formation.F212, 0x55));
        ram[0x58] = 2;
        ram[0x59] = 4;
        ram[0x45] = 6;
        ram[0x46] = 0;
        Assert.True(c.LeaveField(ram));
        c.Swap(0, 9);
        c.Talk(9, 0);
        Assert.Equal(7, c.Mood(9)); // seed 6 selects index 3, B07C[3] = -1
        c.SetTactics(Formation.F221, 0xAA);
        var wet = c.Forecast(0).Wetness;
        ram = c.StartHalf(0);
        Assert.Equal(wet, ram[0x5FB] >> 4);
        Assert.Equal(2, ram[0x530]);
        Assert.Equal(0xAA, ram[0x5D3]);
        Assert.Equal(9, ram[0x532]);
        Assert.Equal(ram[0x5D5 + 9], ram[0x650] & 15);
        ram[0x59] = 0x0A;
        ram[0x52E] = ram[0x52A] = 1;
        ClassicMatchFlow.NextSubScreen(ram);
        Assert.True(c.LeaveField(ram));
        c = Reload(rom, c);
        Assert.Equal(Formation.F221, c.Shape);
        Assert.Equal(0xAA, c.Plan);
    }

    [SkippableFact]
    public void EachGiftAndCallUsesItsOwnTwoBitField()
    {
        var rom = Rom();
        int Field(int player, int action)
        {
            var b = rom.ReadByte(ClassicRomAddress.Source(5, (ushort)(0xB084 + 3 * player + action / 4)));
            return (b >> (6 - 2 * (action % 4))) & 3;
        }
        for (int action = 0; action < 12; action++)
        {
            var c = new ClassicCareer(rom);
            if (action >= 8) c.Call((CareerContact)(action - 8));
            for (int p = 0; p < 12; p++)
            {
                int field = Field(p, action);
                if (action < 8)
                {
                    var item = (CareerItem)(action + 4);
                    var before = c.Save();
                    Assert.Equal(field, c.Preference(p, item));
                    Assert.Equal(before.Seed, c.Save().Seed);
                    Assert.Equal(8, c.Mood(p));
                    c.Give(p, item);
                }
                if (field == 3) Assert.InRange(c.Mood(p), 4, 12);
                else Assert.Equal(field == 0 ? 8 : field == 1 ? 10 : 6, c.Mood(p));
            }
            Assert.Equal(c.Save().Mood, Reload(rom, c).Save().Mood);
        }
    }

    [SkippableFact]
    public void AwardsUnlockAndOnlyParticipantsLoseEquipmentAtTheBreak()
    {
        var rom = Rom();
        var c = new ClassicCareer(rom);
        Assert.Throws<InvalidOperationException>(() => c.Give(1, CareerItem.Shoes));
        var forged = c.Save();
        forged.Mood[0] |= 0x80;
        Assert.Throws<ArgumentException>(() => ClassicCareer.Load(rom, forged));
        for (int i = 0; i < 16; i++)
        {
            Assert.Equal(4 - i / 4, c.FirstItem);
            Play(c, i / 3, true);
        }
        Assert.Equal(0, c.FirstItem);
        c.Give(0, CareerItem.Boots);
        c.Give(0, CareerItem.Shoes);
        c.Give(0, CareerItem.Drink);
        Assert.Equal(15, c.BonusHp(0));
        c.Give(0, CareerItem.Support);
        Assert.False(c.Equipped(0, CareerItem.Drink));
        Assert.Equal(20, c.BonusHp(0));
        for (int i = 0; i < 8; i++) c.Give(10, CareerItem.Towel);
        Assert.Equal(15, c.Mood(10));
        Assert.Equal(10, c.BonusHp(10));
        c.Talk(0, 0);
        c = Reload(rom, c);
        Assert.True(c.Equipped(0, CareerItem.Support));
        var ram = c.StartHalf(7);
        Assert.Equal(PlayerCards.Read(rom, 0, 0).Hp + 20, ram[0x4E4]);
        Assert.Equal(0x80, ram[0x4D7] & 0x80);
        Assert.Equal(1, ram[0x4F1] & 1);
        Assert.Throws<InvalidOperationException>(() => c.Call(CareerContact.League));
        ram[0x59] = 8;
        ClassicMatchFlow.NextSubScreen(ram);
        Assert.True(c.LeaveField(ram));
        Assert.False(c.Equipped(0, CareerItem.Shoes));
        Assert.Equal(0, c.BonusHp(0));
        Assert.True(c.Equipped(10, CareerItem.Towel));
        c.Swap(0, 10);
        ram = c.StartHalf(7);
        Assert.Equal(PlayerCards.Read(rom, 1, 4).Hp + 10, ram[0x4E4]);
    }

    [SkippableTheory]
    [InlineData(1)]
    [InlineData(2)]
    public void ScorelessRegulationRunsTheLeagueShootout(int humans)
    {
        var rom = Rom();
        var c = new ClassicCareer(rom, 1, humans);
        var random = new Random(1989);
        bool pk = false;
        byte[] inputs = new byte[4];
        for (int half = 0; half < 2; half++)
        {
            var ram = c.StartHalf(0);
            MatchStarter.SetClock(ram, 1);
            var match = new ClassicMatch(rom, ram);
            for (int step = 0; step < 60000 && match.Ram[0x58] == 0; step++)
            {
                pk |= (match.Ram[0x57] & 0x20) != 0;
                for (int i = 0; i < humans; i++)
                    inputs[i] = step % 5 == 0 ? (byte)((random.Next(256) & 0x0F) | 0x80) : (byte)0;
                match.Step(inputs);
            }
            Assert.True(c.LeaveField(match.Ram), $"Stalled at {match.Ram[0x59]:X2}, PK {match.Ram[0x5CC]:X2}");
        }
        Assert.True(pk);
        Assert.NotEqual(c.Last!.Goals, c.Last.Against);
        Assert.Equal(1, Reload(rom, c).Count);
    }

    [SkippableFact]
    public void ActualMatchWithHalfTimeSubstitution()
    {
        var rom = Rom();
        var c = new ClassicCareer(rom);
        var pads = new Random(12345);
        byte[] inputs = new byte[4];
        for (int half = 0; half < 2; half++)
        {
            var match = new ClassicMatch(rom, c.StartHalf(0));
            if (half == 1) Assert.Equal(7, match.Ram[0x532]);
            for (int i = 0; i < 40000 && match.Ram[0x58] == 0; i++)
            {
                if (i % 6 == 0) inputs[0] = (byte)(pads.Next(256) & 0xCF);
                match.Step(inputs);
            }
            Assert.True(c.LeaveField(match.Ram), $"half {half}, menu {match.Ram[0x58]}/{match.Ram[0x59]} score {match.Ram[0x52E]}-{match.Ram[0x52F]} clock {match.Ram[0x5C1]}:{match.Ram[0x5C0]}{match.Ram[0x5BF]} mode {match.Ram[0x57]:X}");
            if (half == 0)
            {
                Assert.True(c.HalfTime);
                Assert.Throws<InvalidOperationException>(() => c.Save());
                c.Swap(0, 7);
            }
        }
        Assert.Equal(1, Reload(rom, c).Meetings(0));
    }
}
