using System;
using System.Collections.Generic;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E25.j: at a corner kick the other team stays out of the corner's pocket until the ball is in play.</summary>
public sealed class CornerGuardTests(ITestOutputHelper output)
{
    [Fact]
    public void PocketFollowsThePenaltyAreasLines()
    {
        Assert.True(CornerGuard.InPocket(0, true, 0x9B, 0x30));                // the top left corner kick's spot (01:BF8E)
        Assert.True(CornerGuard.InPocket(1, false, 0x38A, 0x158));             // the bottom right one
        Assert.False(CornerGuard.InPocket(0, true, 0x9B, 0x60));               // in the area's Y range
        Assert.False(CornerGuard.InPocket(0, true, 0xFF, 0x30));               // past the front line ($F8 + 6 at Y $30)
        Assert.True(CornerGuard.InPocket(0, true, 0xFE, 0x30));
        Assert.False(CornerGuard.InPocket(1, true, 0x301, 0x30));             // short of the right front line ($308 − 6)
        Assert.True(CornerGuard.InPocket(1, true, 0x302, 0x30));
    }

    [SkippableFact]
    public void OpponentsStayOutOfThePocketAtCorners()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        byte[] characters = { 0, 1, 2, 3, 4, 5 };
        var config = new MatchConfig(6, 6,
            lineup0: new TeamLineup(Formation.F212, characters, new byte[] { 1, 3, 5, 7, 9, 11 }, 1),
            lineup1: new TeamLineup(Formation.F212, characters, new byte[] { 2, 4, 6, 8, 10, 12 }, 2));
        int corners = 0, steps = 0;
        var entries = new List<string>();
        for (ushort seed = 0x40; seed < 0x40 + 8; seed++)
        {
            ClassicMatch match = MatchStarter.Start(config, rom, seed).Match(rom, new MatchRules(config));
            var random = new Random(seed);
            var pads = new byte[12];
            int entered = -1;
            for (int s = 0; s < 20000 && !match.Over; s++)
            {
                if (s % 4 == 0) for (int h = 0; h < 12; h++) pads[h] = (byte)(random.Next(256) & 0xCF);
                bool before = match.Ram[0x59] == 6;
                match.Step(pads);
                bool now = match.Ram[0x59] == 6;
                if (now && !before)
                {
                    entered = s;
                    entries.Add($"{match.Ram[0x5C]:X2}/{match.Ram[0x4D6]:X}@{match.Ram[0x320] | match.Ram[0x333] << 8:X3},{match.Ram[0x359] | match.Ram[0x36C] << 8:X3}");
                    if (CornerGuard.IsCorner(match.Ram)) corners++;
                }
                if (now) Assert.True(s - entered < 600, $"seed {seed:X}: the set piece from step {entered} still runs");
                if (!CornerGuard.IsCorner(match.Ram)) continue;
                steps++;
                (int side, bool top) = CornerGuard.Corner(match.Ram);
                for (int o = 0; o < 12; o++)
                {
                    if ((o & 1) == (match.Ram[0x4D6] & 1)) continue;
                    int x = match.Ram[0x314 + o] | match.Ram[0x327 + o] << 8, y = match.Ram[0x34D + o] | match.Ram[0x360 + o] << 8;
                    Assert.False(CornerGuard.InPocket(side, top, x, y), $"seed {seed:X} step {s}: object {o:X} at {x:X},{y:X}");
                }
            }
        }

        output.WriteLine(string.Join(" ", entries));
        output.WriteLine($"{corners} corners, {steps} steps");
        Assert.True(corners > 0, "no corner");
    }
}
