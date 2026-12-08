using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E13.b. The reference is the original menus' path (<see cref="ClassicMatch.NewMatch"/>, E3).</summary>
public sealed class MatchStarterTests(ITestOutputHelper output)
{
    private static readonly int[] SelectTeams = { 0, 2, 3, 4, 5, 6 };                   // the six of 05:8CFE: engine 0, 11, 9, 14, 13, 7

    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    /// <summary>The same choices through the menus: with the RNG and the bytes drawn from it taken over, 3000 steps of
    /// random pads run on the same objects, clock, score, conditions and weather.</summary>
    [SkippableFact]
    public void EqualsTheOriginalMenusForTheSameChoices()
    {
        ClassicPrgRom rom = Rom();
        var random = new Random(0xE13B);
        const int steps = 3000;
        int played = 0;
        for (int n = 0; n < 60; n++)
        {
            int[] wetness = { 0, 20, 80, 100 };
            int rain = n % 5, wind = random.Next(5), surface = random.Next(3), wet = wetness[random.Next(4)], lightning = random.Next(4), tornado = random.Next(4);
            int t0 = SelectTeams[random.Next(6)], t1 = SelectTeams[random.Next(6)], perTeam = n % 2 + 1;
            var env = new ClassicMatchEnvironment(0, surface, wet / 20 << 4, rain, wind, 1, lightning, tornado);
            byte[] menu = ClassicMatch.NewMatch(rom, new ClassicMatchOptions(Teams.EngineTeam(t0), Teams.EngineTeam(t1), MatchStarter.Mode, 2 * perTeam, (ushort)(random.Next(0x10000) | 0x2525), env)).Ram.ToArray();
            var config = new MatchConfig(perTeam, perTeam, humidity: wet, rain: rain, wind: wind, surface: (FieldSurface)surface, lightning: lightning,
                tornado: tornado, team0: t0, team1: t1, allowSameTeam: true);
            byte[] ours = MatchStarter.Start(config, rom, 0x1234).Ram.ToArray();

            // Taken over: the RNG state and what the setup draws from it (rain timing $0603, puddles $05F1, conditions $05D5+),
            // the frame counter $0300 (time spent in the menus) and $D9 (the blinking menu cursor, object 0, visible or not).
            foreach (int a in new[] { 0x45, 0x46, 0x603, 0x5F1, 0x300, 0xD9 }) ours[a] = menu[a];
            Array.Copy(menu, 0x5D5, ours, 0x5D5, 12);
            var x = new ClassicMatch(rom, menu);
            var y = new ClassicMatch(rom, ours);
            var pads = new byte[4];
            
            for (int s = 0; s < steps; s++)
            {
                if (s % 7 == 0) for (int p = 0; p < 4; p++) pads[p] = (byte)(random.Next(256) & 0xCF);         // no Start/Select
                x.Step(pads);
                y.Step(pads);
                foreach (var (from, to) in Compared)
                    for (int a = from; a < to; a++)
                        if (x.Ram[a] != y.Ram[a]) Assert.Fail($"case {n} step {s}: ${a:X4} menu {x.Ram[a]:X2} ours {y.Ram[a]:X2}");
            }
            played += x.Ram[0x5C1] < 2 ? 1 : 0;
        }

        output.WriteLine($"60 starts, {steps} steps each, clock running in {played}");
        Assert.Equal(60, played);
    }

    // Not compared: $03AD-$03E7 (sprite placement). Mode and screen, objects (positions, speeds, states), options, line-up, clock, score, field and weather, control.
    internal static readonly (int From, int To)[] Compared =
    {
        (0x45, 0x47), (0x57, 0x5B), (0x61, 0x6E), (0x301, 0x3AD), (0x3E8, 0x4D6), (0x4D7, 0x53E), (0x559, 0x560), (0x568, 0x588),
        (0x5BE, 0x5C3), (0x5D3, 0x5E1), (0x5F1, 0x5F5), (0x5FB, 0x605), (0x650, 0x68E),
    };

    [SkippableFact]
    public void SettingsReachTheirBytes()
    {
        ClassicPrgRom rom = Rom();
        byte[] Ram(MatchConfig c) => MatchStarter.Start(c, rom, 0x2525).Ram.ToArray();
        for (int s = 0; s < 3; s++)
        {
            byte[] r = Ram(new MatchConfig(surface: (FieldSurface)s));
            // T358 at the first match step (runs w_base, w_surf1, w_surf2): $05F3, $05F4 ($05F2 is a picture bank, T358's own).
            Assert.Equal(new[] { 1, 2 * s }, new int[] { r[0x5F3], r[0x5F4] });
            Assert.Equal(s, r[0x5FB]);
        }

        for (int h = 0; h <= 100; h += 20)
        {
            Assert.Equal(h / 20 << 4, Ram(new MatchConfig(humidity: h, surface: FieldSurface.Grass))[0x5FB]);
            Assert.Equal(2, Ram(new MatchConfig(humidity: h, surface: FieldSurface.Sand))[0x5FB]);               // sand stays dry (BB84)
        }

        byte[] w = Ram(new MatchConfig(rain: 4, wind: 3, lightning: 3, tornado: 2));
        Assert.Equal(new byte[] { 0x34, 0x2D }, w[0x494..0x496]);
        // w_rain / w_base: rain timing $0603 is one of the two entries of its level (05:BB7A).
        Assert.Contains(w[0x603], new[] { rom.ReadByte(ClassicRomAddress.Source(5, 0xBB82)), rom.ReadByte(ClassicRomAddress.Source(5, 0xBB83)) });
        Assert.Equal(new byte[] { 0, 0, 3, 5 }, Ram(new MatchConfig(halfSeconds: 330))[0x5BE..0x5C2]);
        Assert.Equal(new byte[] { 0, 5, 4, 9 }, Ram(new MatchConfig(halfSeconds: 585))[0x5BE..0x5C2]);
        // T358 w_base: control bytes of 1 against 1 plus clock, teams 0/2 (its low nibble is 8 here too).
        byte[] b = Ram(new MatchConfig(team0: 0, team1: 2));
        Assert.Equal(new byte[] { 0, 11 }, b[0x52C..0x52E]);
        Assert.Equal("000001010202030304040505", Convert.ToHexString(b[0x532..0x53E]));
        Assert.Equal("18188888", Convert.ToHexString(b[0x650..0x654]));
    }

    [SkippableFact]
    public void HostTeamSwapsSidesButNotHumanNumbers()
    {
        ClassicPrgRom rom = Rom();
        MatchStart a = MatchStarter.Start(new MatchConfig(2, 2, team0: 3, team1: 9), rom, 1);
        MatchStart b = MatchStarter.Start(new MatchConfig(2, 2, team0: 3, team1: 9, hostTeam: 1), rom, 1);
        Assert.Equal(new byte[] { 9, 3 }, a.Ram.Slice(0x52C, 2).ToArray());
        Assert.Equal(new byte[] { 3, 9 }, b.Ram.Slice(0x52C, 2).ToArray());
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, a.PadHumans.ToArray());
        Assert.Equal(new byte[] { 2, 1, 4, 3 }, b.PadHumans.ToArray());
        MatchStart c = MatchStarter.Start(new MatchConfig(0, 1, hostTeam: 1), rom, 1);
        Assert.Equal(new byte[] { 2, 0, 0, 0 }, c.PadHumans.ToArray());
        Assert.Equal(0x80, c.Ram[0x52D] & 0x80);
    }

    /// <summary>Every accepted human count and every team id plays; the clock of a long half runs down.</summary>
    [SkippableFact]
    public void AllTeamsAndHumanCountsPlay()
    {
        ClassicPrgRom rom = Rom();
        for (int team = 0; team < MatchConfig.TeamCount; team++)
        {
            var config = new MatchConfig(1, team % 2, team0: team, team1: (team + 5) % MatchConfig.TeamCount, halfSeconds: 600);
            var match = new ClassicMatch(rom, MatchStarter.Start(config, rom, (ushort)(team + 1)).Ram);
            for (int s = 0; s < 1500; s++) match.Step(new byte[] { (byte)(s % 16 == 0 ? 0x80 : 0), (byte)(s % 16 == 0 ? 0x80 : 0), 0, 0 });
            Assert.Equal(0, match.Ram[0x58]);
            Assert.InRange(match.Ram[0x5C1], 7, 9);
        }
    }

    [SkippableFact]
    public void UnsupportedConfigsAreRejectedAndOthersExtended()
    {
        ClassicPrgRom rom = Rom();
        foreach (MatchConfig c in new[]
        {
            new MatchConfig(botSpeed: BotSpeed.Fast),
            new MatchConfig(1, 0, lineup1: new TeamLineup(Formation.F221, new byte[] { 0, 1, 2, 3, 4, 5 }, new byte[6], 0)),
        })
            Assert.Throws<NotSupportedException>(() => MatchStarter.Start(c, rom, 1));
        // E6.d: the line-ups the four pads cannot play start as extended matches (HumanSetupTests).
        foreach (MatchConfig c in new[]
        {
            new MatchConfig(0, 0), new MatchConfig(0, 1), new MatchConfig(1, 2), new MatchConfig(3, 2), new MatchConfig(1, 0, hostTeam: 1),
            new MatchConfig(lineup0: new TeamLineup(Formation.F212, new byte[] { 0, 1, 2, 3, 4, 5 }, new byte[] { 0, 1, 0, 0, 0, 0 }, 1)),
        })
            Assert.True(MatchStarter.Start(c, rom, 1).Extended);
        Assert.False(MatchStarter.Start(new MatchConfig(2, 1), rom, 1).Extended);
        Assert.Throws<ArgumentOutOfRangeException>(() => MatchStarter.Start(new MatchConfig(), rom, 0));
    }

    [SkippableFact]
    public void FormationAndCharactersReachTheSlots()
    {
        ClassicPrgRom rom = Rom();
        byte[][] roles = { new byte[] { 1, 0, 0, 2, 2, 3 }, new byte[] { 1, 0, 0, 1, 2, 3 }, new byte[] { 1, 0, 1, 2, 2, 3 } };   // FW, MF, DF, GK
        for (int f = 0; f < 3; f++)
        {
            var lineup = new TeamLineup((Formation)f, new byte[] { 5, 3, 1, 0, 2, 4 }, new byte[] { 2, 0, 0, 0, 0, 0 }, 2);
            byte[] r = MatchStarter.Start(new MatchConfig(team0: 8, team1: Teams.Japan2, lineup1: lineup), rom, 7).Ram.ToArray();
            Assert.Equal(f, r[0x531]);
            for (int slot = 0; slot < 6; slot++)
            {
                Assert.Equal(6 + lineup.Characters[slot], r[0x533 + 2 * slot]);
                Assert.Equal(roles[f][slot], r[0x651 + 2 * slot] >> 4 & 3);
            }

            var match = new ClassicMatch(rom, r);
            for (int s = 0; s < 1500; s++) match.Step(new byte[] { (byte)(s % 16 == 0 ? 0x80 : 0), (byte)(s % 16 == 0 ? 0x80 : 0), 0, 0 });
            Assert.Equal(0, match.Ram[0x58]);
        }
    }

    /// <summary>Both sides of every pair take the values of their own roster records (01:BD18), both Japans included.</summary>
    [SkippableFact]
    public void EveryPairOfTeamsHasItsOwnPlayers()
    {
        ClassicPrgRom rom = Rom();
        byte Bank01(int a) => rom.ReadByte(ClassicRomAddress.Source(1, (ushort)a));
        for (int a = 0; a < MatchConfig.TeamCount; a++)
            for (int b = 0; b < MatchConfig.TeamCount; b++)
            {
                byte[] r = MatchStarter.Start(new MatchConfig(team0: a, team1: b, allowSameTeam: true), rom, 7).Ram.ToArray();
                for (int x = 0; x < 12; x++)
                {
                    int team = x % 2 == 0 ? a : b, p = 0xBD18 + 2 * Teams.EngineTeam(team);
                    int record = (Bank01(p) | Bank01(p + 1) << 8) + 4 * (Teams.FirstCharacter(team) + x / 2);
                    Assert.Equal(new[] { Bank01(record), Bank01(record + 1), Bank01(record + 2), Bank01(record + 3) },
                        new[] { r[0x4E4 + x], r[0x4D7 + x], r[0x4FD + x], r[0x4F1 + x] });
                }
            }
    }

    [SkippableFact]
    public void TheTwoJapansPlayEachOther()
    {
        ClassicPrgRom rom = Rom();
        foreach (int host in new[] { 0, 1 })
        {
            var match = new ClassicMatch(rom, MatchStarter.Start(new MatchConfig(team0: Teams.Japan1, team1: Teams.Japan2, hostTeam: host), rom, 99).Ram);
            for (int s = 0; s < 3000; s++) match.Step(new byte[] { (byte)(s % 16 == 0 ? 0x80 : 0), (byte)(s % 24 == 0 ? 0x80 : 0), 0, 0 });
            byte[] r = match.Ram.ToArray();
            for (int x = 0; x < 12; x++) Assert.Equal(x / 2 + (x % 2 != host ? 6 : 0), r[0x532 + x]);
            // Twelve different faces ($055C-$0567).
            Assert.Equal(12, r[0x55C..0x568].Distinct().Count());
        }
    }

    [Fact]
    public void TeamNumbers()
    {
        Assert.Equal((1, 6, 7, 12), (Teams.Number(Teams.Japan1, 0), Teams.Number(Teams.Japan1, 5), Teams.Number(Teams.Japan2, 0), Teams.Number(Teams.Japan2, 5)));
        Assert.Equal(13, Enumerable.Range(0, MatchConfig.TeamCount).Select(t => Teams.EngineTeam(t)).Distinct().Count());
        Assert.Throws<ArgumentOutOfRangeException>(() => Teams.EngineTeam(14));
    }
}
