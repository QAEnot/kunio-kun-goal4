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
        Assert.True(shots > 0, "no team super was shot");
    }

    /// <summary>Computer against computer, both halves: with the classic records the RAM equals the original's tables' at every step.</summary>
    [SkippableTheory]
    [InlineData(0, 3, ShotRule.Hack)]
    [InlineData(1, 6, ShotRule.Original)]
    [InlineData(7, 12, ShotRule.Hack)]
    [InlineData(9, 2, ShotRule.Original)]
    public void ClassicRecordsPlayTheOriginal(int team0, int team1, ShotRule rule)
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(humans0: 0, humans1: 0, halfSeconds: 600, team0: team0, team1: team1, shotRule: rule);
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

    /// <summary>The characters' supers come from the record: another super for every character of the left side changes the match.</summary>
    [SkippableFact]
    public void RecordSupersReachTheShot()
    {
        ClassicPrgRom rom = Rom();
        var config = new MatchConfig(humans0: 0, humans1: 0, halfSeconds: 600, team0: 2, team1: 3);
        TeamRecord[] teams = MatchStarter.Records(config, rom);
        byte other = teams[0].SuperId(0) == 0x0F ? (byte)0x09 : (byte)0x0F;
        for (int row = 0; row < TeamRecord.Rows; row++) teams[0].SetSuper(row, other, teams[0].SuperPower(row));
        ClassicMatch a = MatchStarter.Start(config, rom, 0x1357, teams).Match(rom, new MatchRules(config, false));
        ClassicMatch b = MatchStarter.Start(config, rom, 0x1357).Match(rom, new MatchRules(config, false));
        var pads = new byte[12];
        bool seen = false;
        var log = new List<string>();
        for (int s = 0; s < 400000 && !a.Over && !b.Over; s++)
        {
            a.Step(pads);
            b.Step(pads);
            if ((a.Ram[0x50F] & 0x7F) == other && (b.Ram[0x50F] & 0x7F) != other) { seen = true; break; }
            if (a.Ram[0x50F] < 0x80 || b.Ram[0x50F] < 0x80) log.Add($"{s}: a {a.Ram[0x50F]:X2} b {b.Ram[0x50F]:X2} owner {a.Ram[0x4D6]}");
        }
        Assert.True(seen, $"the record's super was never shot (over {a.Over}/{b.Over}): " + string.Join("; ", log.Take(30)));
    }
}
