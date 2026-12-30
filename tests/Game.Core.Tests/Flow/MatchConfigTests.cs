using Kunio.Game.Core.Flow;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class MatchConfigTests
{
    private static MatchConfig Full() => new(
        humans0: 6, humans1: 2, mode: MatchMode.PenaltyTraining, overtime: true, overtimeSeconds: 600, penalties: true, hostTeam: 1,
        selectSwitch: true, halfSeconds: 600, botSpeed: BotSpeed.Hard, humidity: 100, rain: 4, wind: 3, surface: FieldSurface.Sand,
        lightning: 3, tornado: 2, team0: 13, team1: 13, allowSameTeam: true, autoban: true, autobanCount: 10, captainMayMoveHumans: true,
        viewRule: ClassicViewRule.Classic,
        lineup0: new TeamLineup(Formation.F221, new byte[] { 5, 4, 3, 2, 1, 0 }, new byte[] { 11, 9, 7, 5, 3, 1 }, 7),
        lineup1: new TeamLineup(Formation.F122, new byte[] { 0, 1, 2, 3, 5, 4 }, new byte[] { 0, 4, 0, 0, 2, 0 }, 4));

    [Fact]
    public void CopiesPreserveAllFieldsAndValidateTheChangedLineup()
    {
        var full = Full();
        Assert.Equal(full.ToBytes(), full.With().ToBytes());
        var smaller = full.With(humans1: 1);
        Assert.Same(full.Lineup(0), smaller.Lineup(0));
        Assert.Equal(TeamLineup.Default(1, 1).Controllers.ToArray(), smaller.Lineup(1).Controllers.ToArray());
        Assert.Throws<ArgumentException>(() => full.With(humans1: 1, lineup1: full.Lineup(1)));
        Assert.Throws<ArgumentException>(() => full.With(allowSameTeam: false));
        Assert.Throws<ArgumentOutOfRangeException>(() => full.With(autobanCount: -1));
        Assert.False(full.With(autobanCount: 0).Autoban);
        Assert.Equal(2, full.Humans(1));
    }

    [Fact]
    public void CopiesKeepSlotLevelsAndDropLocalOnlyDefaultsWhenHumansJoin()
    {
        var levels = new BotLevels().WithTeam(1, [1, 0, 3, 5, 2, 4]);
        var duel = new MatchConfig(0, 0, botSpeed: BotSpeed.Medium, botSpeed1: BotSpeed.Hard, botLevels: levels);
        Assert.Equal(BotSpeed.Hard, duel.With(hostTeam: 1).BotSpeed1);
        Assert.Equal(BotSpeed.R5, duel.With(botSpeed: BotSpeed.R5).BotSpeed1);
        var mixed = duel.With(humans1: 1);
        Assert.Equal(BotSpeed.Medium, mixed.BotSpeed1);
        Assert.Equal(BotSpeed.Prime, mixed.BotAt(1, 5));
        Assert.Equal(mixed.ToBytes(), mixed.With(hostTeam: 1).With(hostTeam: 0).ToBytes());
        Assert.True(mixed.With(mode: MatchMode.PenaltyTraining).BotLevels.Empty);
    }

    [Fact]
    public void DefaultsAreTheDevelopersDefaults()
    {
        var c = new MatchConfig();
        Assert.Equal((1, 1), (c.Humans(0), c.Humans(1)));
        Assert.Equal(MatchMode.Minibattle, c.Mode);
        Assert.True(c.Overtime && c.Penalties);
        Assert.False(c.SelectSwitch || c.AllowSameTeam || c.Autoban || c.CaptainMayMoveHumans);
        Assert.Equal((30, 120), (c.OvertimeSeconds, c.HalfSeconds));
        Assert.Equal(BotSpeed.Normal, c.BotSpeed);
        Assert.Equal(FieldSurface.Ground, c.Surface);
        Assert.Equal((0, 0, 0, 0, 0), (c.Humidity, c.Rain, c.Wind, c.Lightning, c.Tornado));
    }

    [Fact]
    public void BinaryFormRoundTrips()
    {
        foreach (MatchConfig c in new[] { new MatchConfig(), Full(), new MatchConfig(humans0: 0, humans1: 0) })
        {
            byte[] bytes = c.ToBytes();
            Assert.Equal(MatchConfig.Size, bytes.Length);
            Assert.Equal(bytes, MatchConfig.Read(bytes).ToBytes());
        }

        MatchConfig r = MatchConfig.Read(Full().ToBytes());
        Assert.Equal((6, 2, 13, 13), (r.Humans(0), r.Humans(1), r.Team(0), r.Team(1)));
        Assert.Equal((MatchMode.PenaltyTraining, BotSpeed.Hard, FieldSurface.Sand, ClassicViewRule.Classic), (r.Mode, r.BotSpeed, r.Surface, r.ViewRule));
        Assert.Equal((600, 600, 100, 4, 3, 3, 2, 10, 1), (r.OvertimeSeconds, r.HalfSeconds, r.Humidity, r.Rain, r.Wind, r.Lightning, r.Tornado, r.AutobanCount, r.HostTeam));
        Assert.True(r.Overtime && r.Penalties && r.SelectSwitch && r.Autoban && r.CaptainMayMoveHumans && r.AllowSameTeam);
        Assert.Equal(new byte[] { 11, 9, 7, 5, 3, 1 }, r.Lineup(0).Controllers.ToArray());
        Assert.Equal((Formation.F122, (byte)4), (r.Lineup(1).Formation, r.Lineup(1).Captain));
    }

    [Fact]
    public void EveryViewRuleRoundTrips()
    {
        foreach (ClassicViewRule rule in new[] { ClassicViewRule.Classic, ClassicViewRule.Wide, ClassicViewRule.Fill })
        {
            byte[] bytes = new MatchConfig(viewRule: rule).ToBytes();
            Assert.Equal((byte)rule, bytes[MatchConfig.Size - 3]);
            Assert.Equal(0, bytes[4] & 64);
            Assert.Equal(rule, MatchConfig.Read(bytes).ViewRule);
        }
    }

    [Fact]
    public void OldVersionsAndUnknownRuleAreRejected()
    {
        byte[] bytes = new MatchConfig(viewRule: ClassicViewRule.Fill).ToBytes();
        byte[] v1 = (byte[])bytes.Clone(); v1[0] = 1;
        Assert.Throws<FormatException>(() => MatchConfig.Read(v1));
        byte[] v7 = (byte[])bytes.Clone(); v7[0] = 7;
        Assert.Throws<FormatException>(() => MatchConfig.Read(v7));
        byte[] v6 = (byte[])bytes.Clone(); v6[0] = 6;
        Assert.Throws<FormatException>(() => MatchConfig.Read(v6));
        byte[] v2 = (byte[])bytes.Clone(); v2[0] = 2;
        Assert.Throws<FormatException>(() => MatchConfig.Read(v2));
        byte[] v3 = (byte[])bytes.Clone(); v3[0] = 3;
        Assert.Throws<FormatException>(() => MatchConfig.Read(v3));
        byte[] v4 = (byte[])bytes.Clone(); v4[0] = 4;
        Assert.Throws<FormatException>(() => MatchConfig.Read(v4));
        byte[] rule = (byte[])bytes.Clone(); rule[MatchConfig.Size - 3] = 3;
        Assert.Throws<FormatException>(() => MatchConfig.Read(rule));
        byte[] shots = (byte[])bytes.Clone(); shots[MatchConfig.Size - 2] = 2;
        Assert.Throws<FormatException>(() => MatchConfig.Read(shots));
        byte[] skills = (byte[])bytes.Clone(); skills[MatchConfig.Size - 1] = 2;
        Assert.Throws<FormatException>(() => MatchConfig.Read(skills));
    }

    /// <summary>E23: the super shot rule is the byte before the skill rule, Hack by default, and reaches the match's rules.</summary>
    [Fact]
    public void ShotRuleRoundTripsAndReachesTheRules()
    {
        Assert.Equal(ShotRule.Hack, new MatchConfig().ShotRule);
        foreach (ShotRule rule in new[] { ShotRule.Original, ShotRule.Hack })
        {
            byte[] bytes = new MatchConfig(shotRule: rule).ToBytes();
            Assert.Equal((byte)rule, bytes[MatchConfig.Size - 2]);
            Assert.Equal(rule, MatchConfig.Read(bytes).ShotRule);
            Assert.Equal(rule, new MatchRules(MatchConfig.Read(bytes)).ShotRule);
        }
    }

    /// <summary>E32.f: the skill rule is the last byte (version 4), Hack by default, independent of the shot rule, and reaches the match's rules.</summary>
    [Fact]
    public void SkillRuleRoundTripsAndReachesTheRules()
    {
        Assert.Equal(SkillRule.Hack, new MatchConfig().SkillRule);
        foreach (SkillRule rule in new[] { SkillRule.Original, SkillRule.Hack })
        {
            byte[] bytes = new MatchConfig(shotRule: ShotRule.Hack, skillRule: rule).ToBytes();
            Assert.Equal((byte)rule, bytes[MatchConfig.Size - 1]);
            MatchConfig read = MatchConfig.Read(bytes);
            Assert.Equal((rule, ShotRule.Hack), (read.SkillRule, read.ShotRule));
            Assert.Equal(rule, new MatchRules(read).SkillRule);
        }
    }

    [Fact]
    public void R5UsesTheFifthLevelWithoutRenumberingOldSettings()
    {
        BotSpeed[] levels = [BotSpeed.Normal, BotSpeed.Medium, BotSpeed.Hard, BotSpeed.Prime, BotSpeed.R5];
        for (int i = 0; i < levels.Length; i++)
        {
            byte[] bytes = new MatchConfig(botSpeed: levels[i]).ToBytes();
            Assert.Equal(i, bytes[9]);
            Assert.Equal(levels[i], new MatchRules(MatchConfig.Read(bytes)).BotSpeed);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => new MatchRules(120, true, 30, false, botSpeed: (BotSpeed)5));
    }

    /// <summary>The layout is part of the network protocol: a change must bump the version.</summary>
    [Fact]
    public void DefaultBytesAreStable() => Assert.Equal(
        "0801010003" + "1E00" + "7800" + "0000" + "0000010000" + "000100" + "00000102030405010000000000" + "01" + "00000102030405020000000000" + "02" + "0504" + "05" + "14" + "01" + "01" + "01",
        Convert.ToHexString(new MatchConfig().ToBytes()));

    [Fact]
    public void HumansOfATeamHaveOddOrEvenNumbers()
    {
        Assert.Equal(new byte[] { 1, 5, 7, 9, 11, 3 }, new MatchConfig(humans0: 6).Lineup(0).Controllers.ToArray());
        Assert.Equal(new byte[] { 2, 6, 8, 10, 12, 4 }, new MatchConfig(humans1: 6).Lineup(1).Controllers.ToArray());
        Assert.Equal(0, new MatchConfig(humans1: 0).Lineup(1).Captain);
    }

    public static TheoryData<string, Func<MatchConfig>> Invalid => new()
    {
        { "humans0", () => new MatchConfig(humans0: 7) },
        { "humans1", () => new MatchConfig(humans1: -1) },
        { "mode", () => new MatchConfig(mode: (MatchMode)3) },
        { "overtime short", () => new MatchConfig(overtimeSeconds: 29) },
        { "overtime long", () => new MatchConfig(overtimeSeconds: 601) },
        { "host", () => new MatchConfig(hostTeam: 2) },
        { "half short", () => new MatchConfig(halfSeconds: 59) },
        { "half long", () => new MatchConfig(halfSeconds: 601) },
        { "bots", () => new MatchConfig(botSpeed: (BotSpeed)5) },
        { "humidity step", () => new MatchConfig(humidity: 30) },
        { "humidity", () => new MatchConfig(humidity: 120) },
        { "rain", () => new MatchConfig(rain: 5) },
        { "wind", () => new MatchConfig(wind: 5) },
        { "surface", () => new MatchConfig(surface: (FieldSurface)3) },
        { "lightning", () => new MatchConfig(lightning: 4) },
        { "tornado", () => new MatchConfig(tornado: 4) },
        { "same team", () => new MatchConfig(team0: 3, team1: 3) },
        { "team", () => new MatchConfig(team0: 14) },
        { "autoban too many", () => new MatchConfig(autoban: true, autobanCount: 14) },
        { "autoban none", () => new MatchConfig(autoban: true) },
        { "autoban off with a count", () => new MatchConfig(autobanCount: 1) },
        { "view", () => new MatchConfig(viewRule: (ClassicViewRule)3) },
        { "formation", () => new MatchConfig(lineup0: Lineup((Formation)3, 1, 1)) },
        { "same character twice", () => new MatchConfig(lineup0: new TeamLineup(0, new byte[] { 0, 0, 2, 3, 4, 5 }, new byte[] { 1, 0, 0, 0, 0, 0 }, 1)) },
        { "character range", () => new MatchConfig(lineup0: new TeamLineup(0, new byte[] { 6, 1, 2, 3, 4, 5 }, new byte[] { 1, 0, 0, 0, 0, 0 }, 1)) },
        { "other team's human", () => new MatchConfig(lineup0: Lineup(0, 2, 1)) },
        { "human above the count", () => new MatchConfig(lineup0: Lineup(0, 3, 3)) },
        { "missing human", () => new MatchConfig(lineup0: Lineup(0, 0, 0)) },
        { "human twice", () => new MatchConfig(lineup0: new TeamLineup(0, new byte[] { 0, 1, 2, 3, 4, 5 }, new byte[] { 1, 1, 0, 0, 0, 0 }, 1)) },
        { "captain not in the team", () => new MatchConfig(lineup0: Lineup(0, 1, 3)) },
        { "captain of a CPU team", () => new MatchConfig(humans0: 0, lineup0: Lineup(0, 0, 1)) },
    };

    private static TeamLineup Lineup(Formation f, byte firstController, byte captain) =>
        new(f, new byte[] { 0, 1, 2, 3, 4, 5 }, new byte[] { firstController, 0, 0, 0, 0, 0 }, captain);

    [Theory]
    [MemberData(nameof(Invalid))]
    public void InvalidValuesAreRejected(string name, Func<MatchConfig> create)
    {
        Assert.NotNull(name);
        Assert.ThrowsAny<ArgumentException>(() => create());
    }

    /// <summary>Network input: every single-byte change gives a FormatException or a config with exactly those bytes.</summary>
    [Fact]
    public void ReadAcceptsOnlyCanonicalBytes()
    {
        foreach (MatchConfig c in new[] { new MatchConfig(), Full() })
        {
            byte[] bytes = c.ToBytes();
            int rejected = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                for (int v = 0; v < 256; v++)
                {
                    byte[] changed = (byte[])bytes.Clone();
                    changed[i] = (byte)v;
                    try { Assert.Equal(changed, MatchConfig.Read(changed).ToBytes()); }
                    catch (FormatException) { rejected++; }
                }
            }

            Assert.True(rejected > 5000, $"rejected {rejected}");
        }

        Assert.Throws<FormatException>(() => MatchConfig.Read(new byte[MatchConfig.Size - 1]));
        Assert.Throws<FormatException>(() => MatchConfig.Read(new byte[MatchConfig.Size + 1]));
    }
}
