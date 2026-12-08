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

    // 2 v 2, the humans on positions 2 and 4: side 0 humans 1 and 3 (objects 4, 8), side 1 humans 2 and 4 (objects 5, 9).
    private static MatchConfig TwoAgainstTwoOnTwoAndFour() =>
        new(2, 2, lineup0: new TeamLineup(Formation.F212, Characters, new byte[] { 0, 0, 1, 0, 3, 0 }, 1),
            lineup1: new TeamLineup(Formation.F212, Characters, new byte[] { 0, 0, 2, 0, 4, 0 }, 2));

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
