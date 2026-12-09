using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E14.n: a break between halves held for the captains' half settings (<see cref="MatchRules.HoldsBreaks"/>).</summary>
public sealed class HeldBreakTests
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static readonly MatchConfig Config = new(team0: 0, team1: 3);

    private static ClassicMatch Start(ClassicPrgRom rom, bool hold) =>
        new(rom, MatchStarter.Start(Config, rom, 0x2468).Ram) { Rules = new MatchRules(Config, hold) };

    private static byte Press(int s) => (byte)(s % 40 == 0 ? 0x80 : 0);

    private static int ToBreak(ClassicMatch match)
    {
        int s = 0;
        for (; !match.HalfBreak; s++)
        {
            Assert.True(s < 20000, "no break");
            match.Step(new byte[] { Press(s), Press(s), 0, 0 });
        }
        return s;
    }

    [SkippableFact]
    public void TheBreakWaitsWhereTheOriginalsMenuWouldOpen()
    {
        ClassicPrgRom rom = Rom();
        ClassicMatch match = Start(rom, true);
        ToBreak(match);
        Assert.Equal((2, 4, 1), (match.Ram[0x58], match.Ram[0x59], match.Ram[0x559]));
        byte[] before = match.SaveState();
        Assert.Throws<InvalidOperationException>(() => match.Step(new byte[4]));
        Assert.Equal(before, match.SaveState());                                // the refused step changed nothing

        var copy = new ClassicMatch(rom, before) { Rules = match.Rules };       // the hold survives a snapshot
        Assert.True(copy.HalfBreak);
        match.EndBreak();
        Assert.False(match.HalfBreak);
        Assert.Equal((0, 0), (match.Ram[0x58], match.Ram[0x59]));
        Assert.Throws<InvalidOperationException>(() => match.EndBreak());
        Assert.Throws<InvalidOperationException>(() => new ClassicMatch(rom, before).EndBreak());   // no rules: nothing to end
    }

    /// <summary>Ended without changes, the held break leads into the same second half as the break that is not held.</summary>
    [SkippableFact]
    public void EndingIsTheSameSecondHalfAsNotHolding()
    {
        ClassicPrgRom rom = Rom();
        ClassicMatch held = Start(rom, true), free = Start(rom, false);
        Assert.Equal(ToBreak(free), ToBreak(held));
        held.EndBreak();
        var random = new Random(0xE14);
        var pads = new byte[4];
        for (int s = 0; s < 1500; s++)
        {
            if (s % 7 == 0) for (int p = 0; p < 4; p++) pads[p] = (byte)(random.Next(256) & 0xCF);
            held.Step(pads);
            free.Step(pads);
            Assert.True(held.Ram.SequenceEqual(free.Ram), $"step {s}: " + string.Join(" ",
                Enumerable.Range(0, 0x800).Where(a => held.Ram[a] != free.Ram[a]).Take(12).Select(a => $"{a:X3}:{held.Ram[a]:X2}/{free.Ram[a]:X2}")));
        }
    }

    /// <summary>The half settings are 02/07's bytes and stay for the second half: the formation and the characters' positions.</summary>
    [SkippableFact]
    public void TheHalfSettingsGoIntoTheSecondHalf()
    {
        ClassicPrgRom rom = Rom();
        ClassicMatch match = Start(rom, true);
        ToBreak(match);
        var lineup = new TeamLineup(Formation.F221, new byte[] { 1, 0, 2, 3, 4, 5 }, Config.Lineup(0).Controllers, Config.Lineup(0).Captain);
        byte first = Teams.FirstCharacter(Config.Team(0));
        match.EndBreak(ram => MatchRules.WriteLineup(ram, 0, lineup, first));
        Assert.Equal((byte)Formation.F221, match.Ram[0x530]);                   // read at once: the team logic may switch it in play (03:A2xx)
        for (int s = 0; s < 600; s++) match.Step(new byte[] { Press(s), 0, 0, 0 });
        Assert.Equal(1, match.Ram[0x559]);
        Assert.Equal(new[] { first + 1, first + 0, first + 2, first + 3, first + 4, first + 5 },
            Enumerable.Range(0, 6).Select(i => (int)match.Ram[0x532 + 2 * i]));
        Assert.Throws<ArgumentOutOfRangeException>(() => MatchRules.WriteLineup(new byte[ClassicMatch.StateSize], 2, lineup, 0));
    }

    /// <summary>E14.h.4: the locker room's forecast is the wetness the break's exit (05:BB84) leaves: rain makes puddles that grow from half
    /// to half; sand has none.</summary>
    [SkippableFact]
    public void TheForecastIsTheWetnessOfTheNextHalf()
    {
        ClassicPrgRom rom = Rom();
        var seen = new List<string>();
        foreach (var (rain, humidity, surface) in new[] { (0, 40, FieldSurface.Grass), (1, 0, FieldSurface.Grass), (2, 0, FieldSurface.Ground),
                     (4, 20, FieldSurface.Grass), (4, 80, FieldSurface.Ground), (4, 60, FieldSurface.Sand) })
        {
            var config = new MatchConfig(rain: rain, humidity: humidity, surface: surface, team0: 1, team1: 2);
            byte[] start = MatchStarter.Start(config, rom, 0x1357).Ram.ToArray();
            Assert.Equal(surface == FieldSurface.Sand ? 0 : humidity / 20 << 4, ClassicSecondHalfSetup.Wetness(start, rom));   // the first half's
            var match = new ClassicMatch(rom, start) { Rules = new MatchRules(config, true) };
            ToBreak(match);
            int forecast = ClassicSecondHalfSetup.Wetness(match.Ram, rom);
            match.EndBreak();
            Assert.Equal(forecast, match.Ram[0x5FB] & 0xF0);
            seen.Add($"{rain}/{humidity}/{surface}: {forecast:X2}");
        }
        string all = string.Join(", ", seen);
        Assert.Contains("4/80/Ground: 50", all);                                // a downpour on wet ground: the sea
        Assert.Contains("4/60/Sand: 00", all);
        Assert.Contains("0/40/Grass: 20", all);                                 // no rain: as it was
    }

    /// <summary>E22.k: a 1-minute half starts its clock at 1:00 and ends after 60 clock seconds, sooner than the 2-minute default.</summary>
    [SkippableFact]
    public void AOneMinuteHalfEndsAfterSixtySeconds()
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(team0: 0, team1: 3, halfSeconds: MatchConfig.MinHalfSeconds);
        Assert.Equal(60, config.HalfSeconds);
        var match = new ClassicMatch(rom, MatchStarter.Start(config, rom, 0x2468).Ram) { Rules = new MatchRules(config, true) };
        Assert.Equal((1, 0, 0), (match.Ram[0x5C1], match.Ram[0x5C0], match.Ram[0x5BF]));
        int ticks = 0, s = 0;
        int Clock() => match.Ram[0x5C1] * 60 + match.Ram[0x5C0] * 10 + match.Ram[0x5BF];
        for (int last = Clock(); !match.HalfBreak; s++)
        {
            Assert.True(s < 20000, "no break");
            match.Step(new byte[] { Press(s), Press(s), 0, 0 });
            int now = Clock();
            if (now != last) { Assert.Equal(last - 1, now); ticks++; last = now; }
        }
        Assert.Equal(60, ticks);
        Assert.True(s < ToBreak(Start(rom, true)), "the 1-minute half is not shorter than the default");
    }
}
