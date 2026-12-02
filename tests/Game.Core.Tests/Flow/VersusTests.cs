using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E14.m: the original's versus screen (02/03) for a config's teams, run by the main loop.</summary>
public sealed class VersusTests(ITestOutputHelper output)
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    // Steps until the screen is over (or the limit); pad 0 presses Start at step <start> (-1: never).
    private static (int Steps, ClassicMatch Match) Run(ClassicPrgRom rom, MatchConfig config, int start)
    {
        var match = new ClassicMatch(rom, MatchStarter.Versus(config, rom, 0x1234));
        byte[] pads = new byte[4];
        int steps = 0;
        while (!MatchStarter.VersusOver(match.Ram) && steps < 2000)
        {
            pads[0] = (byte)(steps == start ? 0x10 : 0);
            match.Step(pads);
            steps++;
        }
        return (steps, match);
    }

    [SkippableFact]
    public void EndsByItselfOrEarlierWithStart()
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(1, 1, team0: 0, team1: 13);
        (int alone, ClassicMatch m) = Run(rom, config, -1);
        (int pressed, _) = Run(rom, config, 60);
        output.WriteLine($"alone {alone} steps, Start at 60: {pressed} steps; then $58/$59 = {m.Ram[0x58]:X2}/{m.Ram[0x59]:X2}");
        Assert.InRange(alone, 200, 1500);                                       // $05D2 = $38 counted every 16 frames, then the fade-out
        Assert.Equal(2, m.Ram[0x58]);
        Assert.Equal(4, m.Ram[0x59] & 0x7F);                                    // the original goes on to the half-time menu
        Assert.InRange(pressed, 61, alone - 1);
    }

    [SkippableFact]
    public void ShowsTheChosenTeams()
    {
        ClassicPrgRom rom = Rom();
        var a = new ClassicMatch(rom, MatchStarter.Versus(new MatchConfig(1, 1, team0: 0, team1: 13), rom, 0x1234));
        var b = new ClassicMatch(rom, MatchStarter.Versus(new MatchConfig(1, 1, team0: 5, team1: 10), rom, 0x1234));
        byte[] pads = new byte[4];
        for (int i = 0; i < 20; i++) { a.Step(pads); b.Step(pads); }
        Assert.Equal(Teams.EngineTeam(13), a.Ram[0x52D] & 0x0F);
        Assert.Equal(Teams.EngineTeam(5), b.Ram[0x52C] & 0x0F);
        Assert.Equal(3, a.Ram[0x59] & 0x7F);
        // The figures' palettes come from the teams (05:8EC3): different teams, different bytes.
        Assert.NotEqual((a.Ram[0x5AE], a.Ram[0x5AF]), (b.Ram[0x5AE], b.Ram[0x5AF]));
    }
}
