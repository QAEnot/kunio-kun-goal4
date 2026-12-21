using System;
using System.Linq;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E6.g: controller changes during a match with humans (research/notes/TWELVE_PLAYERS.md §3.5).</summary>
public sealed class HumanCommandsTests(ITestOutputHelper output)
{
    private const byte Start = 0x10, A = 0x80;
    private static readonly byte[] Characters = { 0, 1, 2, 3, 4, 5 };

    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    // 6 v 6, humans 1, 3, …, 11 on side 0's positions 0-5 (captain 1), 2, 4, …, 12 on side 1's (captain 2).
    private static MatchConfig SixAgainstSix(MatchMode mode = MatchMode.Minibattle) =>
        new(6, 6, mode: mode, overtime: false, penalties: false, halfSeconds: MatchConfig.MinHalfSeconds,
            lineup0: new TeamLineup(Formation.F212, Characters, new byte[] { 1, 3, 5, 7, 9, 11 }, 1),
            lineup1: new TeamLineup(Formation.F212, Characters, new byte[] { 2, 4, 6, 8, 10, 12 }, 2));

    private static ClassicMatch Start6(ClassicPrgRom rom, MatchConfig config) =>
        MatchStarter.Start(config, rom, 0x1357).Match(rom, new MatchRules(config));

    private static byte[] Pads(Random random)
    {
        var pads = new byte[HumanControl.Humans];
        for (int h = 0; h < pads.Length; h++) pads[h] = (byte)(random.Next(256) & 0xCF);
        return pads;
    }

    // Steps with A now and then until open play (sub-screen 2), then a few more.
    private static void ToPlay(ClassicMatch match)
    {
        var pads = new byte[HumanControl.Humans];
        for (int s = 0; match.Ram[0x59] != 2 || s < 40; s++)
        {
            Assert.True(s < 3000);
            Array.Fill(pads, s % 20 == 0 ? A : (byte)0);
            match.Step(pads);
        }
    }

    private static void Step(ClassicMatch match, int human, byte pad)
    {
        var pads = new byte[HumanControl.Humans];
        pads[human - 1] = pad;
        match.Step(pads);
    }

    private static string Ai(ClassicMatch match) =>
        string.Concat(match.Ram.Slice(0x650, 12).ToArray().Select(b => (b >> 7).ToString()));

    /// <summary>Side 0's positions 0-2 (humans 1, 3, 5, the captain among them) go to the AI in open play: their objects are the AI's,
    /// the captain is the lowest remaining human (7, object 6, resident in slot 0), and the match runs to its end.</summary>
    [SkippableFact]
    public void AnAiHandOverInPlayKeepsTheMatchRunning()
    {
        ClassicPrgRom rom = Rom();
        ClassicMatch match = Start6(rom, SixAgainstSix());
        ToPlay(match);
        for (int p = 0; p < 3; p++) match.SetController(0, p, 0);
        Assert.Equal("101010000000", Ai(match));
        Assert.Equal(7, match.Humans!.Captain(0));
        Assert.Equal(6, match.Ram[0x568]);
        Assert.Equal(new[] { HumanControl.None, HumanControl.None, HumanControl.None },
            new[] { 1, 3, 5 }.Select(h => match.Humans.Object(h)));

        var random = new Random(0xE6);
        int s = 0;
        for (; s < 60000 && !match.Over; s++)
        {
            match.Step(Pads(random));
            if (match.Ram[0x58] == 0 && match.Ram[0x59] == 2 && (match.Ram[0x57] & 0x20) == 0)
                for (int x = 0; x < 6; x += 2) Assert.True(match.Ram[0x650 + x] >= 0x80, $"step {s}: object {x} not the AI's");
        }

        output.WriteLine($"over after {s} steps, {match.Ram[0x52E]}:{match.Ram[0x52F]}");
        Assert.True(match.Over);
    }

    /// <summary>A human takes a position or two positions swap only in a pause: human 1 moves from position 0 to position 3 (object 6,
    /// whose human 7 leaves), side 1's positions 0 and 1 swap their humans 2 and 4.</summary>
    [SkippableFact]
    public void HumansMoveOnlyInAPause()
    {
        ClassicPrgRom rom = Rom();
        ClassicMatch match = Start6(rom, SixAgainstSix());
        ToPlay(match);
        Assert.Throws<InvalidOperationException>(() => match.SetController(0, 3, 1));
        Assert.Throws<InvalidOperationException>(() => match.SwapControllers(1, 0, 1));

        Step(match, 1, Start);                                                      // the captain's pad (slot 0) pauses
        Assert.Equal(0, PauseFlow.Owner(match.Pause));
        match.SetController(0, 3, 1);
        match.SwapControllers(1, 0, 1);
        HumanControl humans = match.Humans!;
        Assert.Equal((6, HumanControl.None, 0), (humans.Object(1), humans.Object(7), humans.HumanOf(0)));
        Assert.Equal((3, 1), (humans.Object(2), humans.Object(4)));
        Assert.Equal("100000000000", Ai(match));
        Assert.Equal((1, 2), (humans.Captain(0), humans.Captain(1)));
        Assert.Equal(new byte[] { 6, 3, 2, 1 }, match.Ram.Slice(0x568, 4).ToArray());   // residents: captains, then the lowest others (3, 4)

        Step(match, 1, 0);
        Step(match, 1, Start);                                                      // the captain resumes from their new position
        for (int s = 0; s < PauseFlow.CountdownSteps + 2; s++) Step(match, 1, 0);
        Assert.Equal(0, match.Pause);
        int x = match.Ram[0x314 + 6] | match.Ram[0x327 + 6] << 8;
        for (int s = 0; s < 60; s++) Step(match, 1, 0x01);                          // Right: human 1 now runs object 6
        int moved = (match.Ram[0x314 + 6] | match.Ram[0x327 + 6] << 8) - x;
        output.WriteLine($"object 6 moved {moved} px");
        Assert.True(moved > 20);
    }

    /// <summary>The commands are the snapshot's: a copy loaded after them has the same hash and steps the same; the hash differs from
    /// the same match without them.</summary>
    [SkippableFact]
    public void CommandsAreInTheSnapshotAndTheHash()
    {
        ClassicPrgRom rom = Rom();
        MatchConfig config = SixAgainstSix();
        ClassicMatch match = Start6(rom, config), plain = Start6(rom, config);
        ToPlay(match);
        ToPlay(plain);
        Assert.Equal(plain.Hash(), match.Hash());
        match.SetController(1, 2, 0);
        match.SetController(0, 5, 0);
        Assert.NotEqual(plain.Hash(), match.Hash());

        ClassicMatch copy = Start6(rom, config);
        copy.LoadState(match.SaveState());
        Assert.Equal(match.Hash(), copy.Hash());
        var random = new Random(7);
        for (int s = 0; s < 1500; s++)
        {
            byte[] pads = Pads(random);
            match.Step(pads);
            copy.Step(pads);
            plain.Step(pads);
        }

        Assert.Equal(match.Hash(), copy.Hash());
        Assert.NotEqual(plain.Hash(), match.Hash());
    }

    /// <summary>During a set piece a command keeps the forced AI: the outfield taker stays the AI's when another position changes; the
    /// keeper handed to the AI is saved as the AI's (`$068C`) and stays the AI's after the set piece; the taker is its human's again.</summary>
    [SkippableFact]
    public void ASetPieceKeepsItsForcedAi()
    {
        ClassicPrgRom rom = Rom();
        ClassicMatch match = Start6(rom, SixAgainstSix());
        var random = new Random(0x5E7);
        // Use the same four-step holds as CornerGuardTests: a new direction every step
        // no longer carries the ball over a touchline with the current skill rules.
        var held = new byte[12];
        int taker = -1;
        for (int s = 0; s < 30000 && taker < 0; s++)
        {
            if (s % 4 == 0) held = Pads(random);
            match.Step(held);
            if (match.Ram[0x59] == 6 && match.Ram[0x4D6] < 0x0A) taker = match.Ram[0x4D6];
        }

        Assert.True(taker >= 0, "no outfield set piece");
        Assert.True(match.Ram[0x650 + taker] >= 0x80);
        int side = taker & 1, other = side + 2 * ((taker >> 1) + 1) % 10;
        output.WriteLine($"taker {taker}, other {other}");
        match.SetController(side, other >> 1, 0);                                     // another position of the taker's side
        match.SetController(0, 5, 0);                                              // side 0's keeper (human 11)
        Assert.True(match.Ram[0x650 + taker] >= 0x80, "the taker lost its forced AI");
        Assert.Equal(0x80, match.Ram[0x68C]);
        Assert.Equal(0, match.Ram[0x68D]);

        for (int s = 0; s < 600 && match.Ram[0x59] == 6; s++) match.Step(Pads(random));
        Assert.NotEqual(6, match.Ram[0x59]);
        Assert.True(match.Ram[0x650 + taker] < 0x80, "the taker is not its human's again");
        Assert.True(match.Ram[0x650 + other] >= 0x80);
        Assert.True(match.Ram[0x65A] >= 0x80, "keeper $0A is not the AI's");
        Assert.True(match.Ram[0x65B] < 0x80, "keeper $0B is not its human's");
    }

    /// <summary>In a shootout the kicker handed to the AI leaves its slot.</summary>
    [SkippableFact]
    public void AKickerHandedToTheAiLeavesTheSlot()
    {
        ClassicPrgRom rom = Rom();
        ClassicMatch match = Start6(rom, SixAgainstSix(MatchMode.PenaltyTournament));
        var pads = new byte[HumanControl.Humans];
        for (int s = 0; s < 2000 && !(match.Ram[0x58] == 0 && match.Ram[0x59] == 1); s++) match.Step(pads);
        Assert.Equal(0, match.Ram[0x5CC]);
        Assert.Equal(new byte[] { 0x00, 0x0B, 0xFF, 0xFF }, match.Ram.Slice(0x568, 4).ToArray());
        match.SetController(0, 0, 0);
        Assert.Equal(new byte[] { 0xFF, 0x0B, 0xFF, 0xFF }, match.Ram.Slice(0x568, 4).ToArray());
        Assert.Equal("111111111110", Ai(match));
    }

    [SkippableFact]
    public void ArgumentsAndClassicMatchesAreRejected()
    {
        ClassicPrgRom rom = Rom();
        ClassicMatch match = Start6(rom, SixAgainstSix());
        Assert.Throws<ArgumentOutOfRangeException>(() => match.SetController(2, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => match.SetController(0, 6, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => match.SetController(0, 0, 13));
        var config = new MatchConfig(2, 2);
        ClassicMatch classic = MatchStarter.Start(config, rom, 1).Match(rom, new MatchRules(config));
        Assert.Throws<InvalidOperationException>(() => classic.SetController(0, 0, 0));
    }
}
