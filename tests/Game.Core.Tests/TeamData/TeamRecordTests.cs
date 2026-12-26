using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Core.Tests.TeamData;

/// <summary>E7.i: the per-side team records (research/notes/TEAM_DATA.md §3) against the original's team-indexed tables.</summary>
public sealed class TeamRecordTests
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    private static byte B(ClassicPrgRom rom, int bank, int address) => rom.ReadByte(ClassicRomAddress.Source(bank, (ushort)address));

    [SkippableFact]
    public void ClassicRecordsHoldTheRomRows()
    {
        ClassicPrgRom rom = Rom();
        for (int id = 0; id < 16; id++)
        {
            TeamRecord r = TeamRecord.FromClassic(rom, id);
            Assert.Equal(B(rom, 1, 0xBD18 + 2 * id) | B(rom, 1, 0xBD19 + 2 * id) << 8, r.RosterPointer);
            Assert.True(r.RosterRows >= 6, $"team {id}: {r.RosterRows} rows");
            int k = id == 0 ? 0x10 + 7 : id;
            Assert.Equal(B(rom, 4, 0xBD12 + 2 * k), r.SuperId(7));
            Assert.Equal(B(rom, 4, 0xBD13 + 2 * k), r.SuperPower(7));
            Assert.Equal(B(rom, 0, 0xBEF6 + id), r.KickoffFlag);
            Assert.Equal((id & 0x0C) >> 2, r.AiGroup);
            Assert.Equal(B(rom, 5, 0xBDD6 + 2 * id), r.Palette0);                  // E7.n
            Assert.Equal(B(rom, 5, 0xBDD7 + 2 * id), r.Palette1);
            Assert.Equal(id != 0x0F, r.ScriptPose);
            Assert.Equal((id & 0x0C) >> 2, r.FieldGroup);
            Assert.Equal(B(rom, 5, 0xBA8E + (id >> 2)), r.Stadium);
            Assert.Equal(B(rom, 5, 0xBA92 + id), r.WeatherRow);
            Assert.Equal(B(rom, 5, 0xA6D1 + r.Stadium), r.Music);
        }
        Assert.Equal(12, TeamRecord.FromClassic(rom, 0).RosterRows);              // Japan 1 and 2
    }

    private static void Play(ClassicMatch a, ClassicMatch b, int steps)
    {
        var pads = new byte[a.Humans != null ? 12 : 4];
        int shots = 0;
        for (int s = 0; s < steps && !a.Over; s++)
        {
            a.Step(pads);
            b.Step(pads);
            Assert.True(a.Ram.SequenceEqual(b.Ram), $"step {s}: RAM differs");
            if (a.Ram[0x50F] < 0x80 && a.Ram[0x50F] >= 3) shots++;        // a super chosen this step (ids 0-2: the generic ones)
        }
        Assert.True(a.Over, "the match did not end");
        Assert.True(a.Ram[0x52E] + a.Ram[0x52F] > 0, "no goal (score screens not reached)");
        Assert.True(shots > 0, "no team super was shot");
    }

    /// <summary>Computer against computer, both halves: with the classic records the RAM equals the original's tables' at every step.</summary>
    [SkippableTheory]
    [InlineData(0, 3, ShotRule.Hack, 0)]
    [InlineData(1, 6, ShotRule.Original, 0)]
    [InlineData(7, 12, ShotRule.Hack, 3)]
    [InlineData(9, 2, ShotRule.Original, 3)]
    [InlineData(13, 10, ShotRule.Hack, 3)]
    public void ClassicRecordsPlayTheOriginal(int team0, int team1, ShotRule rule, int lightning)
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(humans0: 0, humans1: 0, halfSeconds: 600, team0: team0, team1: team1, shotRule: rule,
            lightning: lightning, rain: lightning);
        MatchStart withRecords = MatchStarter.Start(config, rom, 0x1357, MatchStarter.Records(config, rom));
        MatchStart original = MatchStarter.Start(config, rom, 0x1357, null);
        Assert.True(withRecords.Ram.SequenceEqual(original.Ram), "setup RAM differs");
        ClassicMatch a = withRecords.Match(rom, new MatchRules(config, false));
        ClassicMatch b = original.Match(rom, new MatchRules(config, false));
        b.Teams = null;
        Assert.NotNull(a.Teams);
        Play(a, b, 400000);
    }

    /// <summary>The same team on both sides runs through both halves and is deterministic.</summary>
    [SkippableFact]
    public void MirrorMatchIsDeterministic()
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(humans0: 0, humans1: 0, halfSeconds: 600, team0: 5, team1: 5, allowSameTeam: true);
        ClassicMatch a = MatchStarter.Start(config, rom, 0x2222).Match(rom, new MatchRules(config, false));
        ClassicMatch b = MatchStarter.Start(config, rom, 0x2222).Match(rom, new MatchRules(config, false));
        Play(a, b, 400000);
    }

    /// <summary>A record changes the team's play: a different super for every character reaches the shot.</summary>
    [SkippableFact]
    public void RecordValuesReachTheMatch()
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(humans0: 0, humans1: 0, halfSeconds: 60, team0: 2, team1: 3);
        TeamRecord[] teams = MatchStarter.Records(config, rom);
        for (int row = 0; row < teams[0].RosterRows; row++) teams[0].SetRoster(row, 0, 0x77);   // HP
        MatchStart start = MatchStarter.Start(config, rom, 0x1357, teams);
        for (int x = 0; x < 12; x += 2) Assert.Equal(0x77, start.Ram[0x4E4 + x]);
    }

    /// <summary>E7.n: the record's palette sets and field group reach <c>$05AF-$05B1</c> and <c>$05AD</c>.</summary>
    [SkippableFact]
    public void RecordDisplayValuesReachTheMatch()
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(humans0: 0, humans1: 0, halfSeconds: 60, team0: 2, team1: 3, lightning: 3, rain: 3);
        TeamRecord[] teams = MatchStarter.Records(config, rom);
        teams[0].Palette0 = 0x31; teams[1].Palette0 = 0x32; teams[1].Palette1 = 0x33;
        teams[0].FieldGroup = 3; teams[1].FieldGroup = 2;
        ClassicMatch a = MatchStarter.Start(config, rom, 0x1357, teams).Match(rom, new MatchRules(config, false));
        var pads = new byte[a.Humans != null ? 12 : 4];
        bool palettes = false, field = false;
        for (int s = 0; s < 200000 && !a.Over && !(palettes && field); s++)
        {
            a.Step(pads);
            palettes |= a.Ram[0x5AF] == 0x31 && a.Ram[0x5B0] == 0x32 && a.Ram[0x5B1] == 0x33;
            field |= a.Ram[0x5AD] == 0x29 + (3 << 2 | 2);
        }
        Assert.True(palettes, "the record's palettes never reached $05AF-$05B1");
        Assert.True(field, "the record's field group never reached $05AD");
    }

    /// <summary>The characters' supers come from the record: another super for every character of the left side changes the match.</summary>
    [SkippableTheory]
    [InlineData(0x21, 0x21, 0x1357, 0)]
    // T358-SUPERS.md: $0F -> $12 -> $2C. Launch timing varies with the play.
    // The first left-side launches in simulation 18 are at steps 129 and 880.
    [InlineData(0x0F, 0x12, 0x0001, 3)]
    [InlineData(0x0F, 0x12, 0x1357, 4)]
    public void RecordSupersReachTheShot(byte other, byte firstVisible, ushort seed, int chainTicks)
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(humans0: 0, humans1: 0, halfSeconds: 600, team0: 2, team1: 3);
        TeamRecord[] teams = MatchStarter.Records(config, rom);
        byte original = teams[0].SuperId(0);
        Assert.NotEqual(original, other);
        for (int row = 0; row < TeamRecord.Rows; row++) teams[0].SetSuper(row, other, teams[0].SuperPower(row));
        ClassicMatch a = MatchStarter.Start(config, rom, seed, teams).Match(rom, new MatchRules(config, false));
        ClassicMatch b = MatchStarter.Start(config, rom, seed).Match(rom, new MatchRules(config, false));
        var pads = new byte[12];
        a.Facts = new();
        b.Facts = new();
        for (int s = 0; s < 400000 && !a.Over && !b.Over; s++)
        {
            a.Step(pads);
            b.Step(pads);
            // RunHandler records the launch after ChooseSuper, before the chain can advance in the same step.
            if (a.Ram.SequenceEqual(b.Ram)) continue;
            var changed = Assert.Single(a.Facts, f => f.Action == MatchAction.Shot);
            var control = Assert.Single(b.Facts, f => f.Action == MatchAction.Shot);
            Assert.Equal(0, changed.Player & 1);
            Assert.Equal(control.Player, changed.Player);
            Assert.Equal(other, changed.Detail);
            Assert.Equal(original, control.Detail);
            Assert.Equal(firstVisible, a.Ram[0x50F] & 0x7F);
            Assert.Equal(original, b.Ram[0x50F] & 0x7F);
            for (int tick = 1; tick <= chainTicks; tick++)
            {
                a.Step(pads);
                Assert.Equal(tick == chainTicks ? 0x2C : 0x12, a.Ram[0x50F] & 0x7F);
            }
            return;
        }
        Assert.Fail($"The record's super ${other:X2} was never shot.");
    }
}
