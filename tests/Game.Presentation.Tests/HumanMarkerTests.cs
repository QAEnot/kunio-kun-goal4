using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests;

/// <summary>E6.h: the human numbers the presentation shows, and the presentation's 12-pad steps (research/notes/TWELVE_PLAYERS.md §3.7).</summary>
public sealed class HumanMarkerTests(ITestOutputHelper output)
{
    private static readonly byte[] Characters = { 0, 1, 2, 3, 4, 5 };

    [Fact]
    public void PrimePresentsOnlyTheActualPlayersEvenDuringTheStep()
    {
        var rules = MatchRules.ForPlay(new MatchConfig(1, 0, botSpeed: BotSpeed.Prime));
        var humans = new HumanControl();
        humans.SetObject(1, 10);
        humans.SetCaptain(0, 1);
        var ram = new byte[ClassicMatch.StateSize];
        var labels = new int[12];
        using (BotControls.ForStep(rules, ram, humans))
        {
            Assert.All(Enumerable.Range(0, 12), obj => Assert.NotEqual(0, humans.HumanOf(obj)));
            HumanMarkers.Fill(ram, humans, [], labels, rules);
            Assert.Equal(3, labels[10]);
            Assert.Single(labels.Where(n => n != 0));
        }
        Assert.Equal(0, humans.HumanOf(0));
        Assert.Equal(1, humans.HumanOf(10));
        Assert.False(humans.IsBotPad(2));
    }

    // 2 v 2, the humans on positions 2 and 4: side 0 humans 1 and 3 (objects 4, 8), side 1 humans 2 and 4 (objects 5, 9).
    private static MatchConfig TwoAgainstTwoOnTwoAndFour() =>
        new(2, 2, lineup0: new TeamLineup(Formation.F212, Characters, new byte[] { 0, 0, 1, 0, 3, 0 }, 1),
            lineup1: new TeamLineup(Formation.F212, Characters, new byte[] { 0, 0, 2, 0, 4, 0 }, 2));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LogicalTeamAndPositionSurviveHostSwapsAndSparseAssignments(int host)
    {
        int[][] expected = [[1, 5, 7, 9, 11, 3], [2, 6, 8, 10, 12, 4]];
        var config = new MatchConfig(6, 6, hostTeam: host);
        var humans = new HumanControl();
        for (int team = 0; team < 2; team++)
            for (int p = 0; p < 6; p++)
            {
                Assert.Equal(expected[team][p], TeamLineup.PositionNumber(team, p));
                humans.SetObject(config.Lineup(team).Controllers[p], (byte)(2 * p + (team ^ host)));
            }
        var labels = new int[12];
        var ram = new byte[ClassicMatch.StateSize];
        foreach (var rules in new[] { new MatchRules(config), MatchRules.ForNetplay(config) })
        {
            HumanMarkers.Fill(ram, humans, [], labels, rules);
            for (int obj = 0; obj < 12; obj++) Assert.Equal(expected[(obj & 1) ^ host][obj >> 1], labels[obj]);
        }
        var sparse = new HumanControl();
        sparse.SetObject(1, (byte)(4 + host));
        HumanMarkers.Fill(ram, sparse, [], labels, MatchRules.ForNetplay(config));
        Assert.Equal(7, Assert.Single(labels.Where(n => n > 0)));
        sparse.SetObject(1, (byte)(8 + host));
        HumanMarkers.Fill(ram, sparse, [], labels, MatchRules.ForNetplay(config));
        Assert.Equal(11, Assert.Single(labels.Where(n => n > 0)));
        HumanMarkers.Fill(ram, sparse, [], labels, MatchRules.ForNetplay(config, japanCareer: true));
        Assert.Equal(1, Assert.Single(labels.Where(n => n > 0)));
    }

    [Fact]
    public void ShootoutShowsTheStandInKeeperWithoutChangingTheNameLookup()
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x57] = 0x20;
        ram[0x568] = 4;
        ram[0x569] = 11;
        var humans = new HumanControl();
        humans.SetObject(1, 4);
        humans.SetObject(2, 1);
        var labels = new int[12];
        HumanMarkers.Fill(ram, humans, [], labels, new MatchRules(new MatchConfig()));
        Assert.Equal(new[] { 0, 0, 0, 0, 7, 0, 0, 0, 0, 0, 0, 4 }, labels);
        HumanMarkers.Fill(ram, humans, [], labels);
        Assert.Equal(1, labels[4]);
        Assert.Equal(2, labels[1]);
        Assert.Equal(0, labels[11]);
    }

    [Fact]
    public void MapAndPauseShowTheKeeperNumberWhileBothCareersKeepTheirPadNumbers()
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram.AsSpan(0x568, 4).Fill(0xFF);
        ram[0x56A] = 10;
        ram[0x314 + 10] = 120;
        ram[0x34D + 10] = 100;
        byte[] Draw(MatchRules? rules, byte padNumber, byte pause)
        {
            var hud = new Hud(c => [(byte)c[0], 0xFF, 0, 0, 0, 0, 0, 0], new HudLabels());
            hud.PadHumans[2] = padNumber;
            var pixels = new byte[Hud.Width * Hud.Height];
            hud.Render(ram, new ClassicStepState { Rules = rules, Pause = pause }, pixels, Hud.Width, 0);
            return pixels;
        }
        var config = new MatchConfig(2, 1);
        foreach (byte pause in new byte[] { 0, 3 })
        {
            byte[] baseline = Draw(null, 1, pause);
            Assert.Equal(baseline, Draw(MatchRules.ForNetplay(config, japanCareer: true), 1, pause));
            byte[] three = Draw(null, 3, pause);
            Assert.False(three.SequenceEqual(baseline));
            Assert.Equal(three, Draw(new MatchRules(config), 1, pause));
            Assert.Equal(three, Draw(MatchRules.ForNetplay(config), 1, pause));
            Assert.Equal(Draw(null, 4, pause), Draw(new MatchRules(new MatchConfig(hostTeam: 1)), 2, pause));
        }
    }

    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    [Fact]
    public void TheFourPadsHumansAreTheSlotsObjects()
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x568] = 0; ram[0x569] = 1; ram[0x56A] = 0x0A; ram[0x56B] = 0xFF;
        var byObject = new int[12];
        HumanMarkers.Fill(ram, null, new byte[] { 1, 2, 3, 4 }, byObject);
        Assert.Equal(new[] { 1, 2, 0, 0, 0, 0, 0, 0, 0, 0, 3, 0 }, byObject);
        Assert.Equal(2, HumanMarkers.PadHuman(ram, null, new byte[] { 1, 2, 3, 4 }, 1));
    }

    [Fact]
    public void EveryHumanOfAnExtendedLineupHasItsNumber()
    {
        var humans = new HumanControl();
        humans.SetObject(1, 4);
        humans.SetObject(3, 8);
        humans.SetObject(2, 5);
        humans.SetObject(12, 9);
        humans.SetCaptain(0, 1);
        humans.SetCaptain(1, 2);
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x568] = 4; ram[0x569] = 5; ram[0x56A] = 8; ram[0x56B] = 9;           // only the residents in the RAM
        var byObject = new int[12];
        HumanMarkers.Fill(ram, humans, new byte[4], byObject);
        Assert.Equal(new[] { 0, 0, 0, 0, 1, 2, 0, 0, 3, 12, 0, 0 }, byObject);
        Assert.Equal(new[] { 1, 2, 3, 12 }, Enumerable.Range(0, 4).Select(p => HumanMarkers.PadHuman(ram, humans, new byte[4], p)));
    }

    /// <summary>The client's path: the presentation steps a 2 v 2 with humans on positions 2/4 with 12 bytes as <see cref="ClassicMatch"/>
    /// does (the same RAM after 1500 random steps), and the markers name all four humans.</summary>
    [SkippableFact]
    public void ThePresentationStepsTwelvePadsAsTheMatch()
    {
        ClassicPrgRom rom = Rom();
        MatchConfig config = TwoAgainstTwoOnTwoAndFour();
        MatchStart start = MatchStarter.Start(config, rom, 0x2468);
        Assert.True(start.Extended);
        ClassicMatch match = start.Match(rom, new MatchRules(config));
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr);
        p.StepState.Rules = new MatchRules(config);
        p.StepState.Humans = start.Humans();
        byte[] ram = start.Ram.ToArray();
        Assert.Throws<ArgumentException>(() => p.Step(ram, rom, new byte[4], null));

        var random = new Random(0xE6);
        var pads = new byte[HumanControl.Humans];
        for (int s = 0; s < 1500; s++)
        {
            for (int h = 0; h < 4; h++) pads[h] = (byte)(random.Next(4) == 0 ? random.Next(256) & 0xCF : 0);
            match.Step(pads);
            p.Step(ram, rom, pads, null);
            Assert.Equal(Game(match.Ram), Game(ram));
        }

        Assert.Equal(Game(match.Ram), Game(ram));
        output.WriteLine(Game(ram));
        var byObject = new int[12];
        HumanMarkers.Fill(ram, p.StepState.Humans, new byte[4], byObject);
        output.WriteLine(string.Join(" ", byObject));
        Assert.Equal(new[] { 0, 0, 0, 0, 1, 2, 0, 0, 3, 4, 0, 0 }, byObject);
    }

    // The game's state (the presentation also writes sprite and NMI bytes): screen, object positions, ball owner, score, clock,
    // AI bits, pad slots.
    private static string Game(ReadOnlySpan<byte> ram) =>
        Convert.ToHexString(ram.Slice(0x57, 6)) + " " + Convert.ToHexString(ram.Slice(0x314, 0x13 * 5)) + " " + ram[0x4D6].ToString("X2") + " " +
        Convert.ToHexString(ram.Slice(0x52E, 2)) + " " + Convert.ToHexString(ram.Slice(0x5BE, 4)) + " " + Convert.ToHexString(ram.Slice(0x650, 12)) + " " +
        Convert.ToHexString(ram.Slice(0x568, 4));
}
