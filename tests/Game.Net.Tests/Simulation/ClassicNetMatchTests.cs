using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Simulation;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Net.Tests.Simulation;

public sealed class ClassicNetMatchTests
{
    /// <summary>E5.r: the network match runs under the room's view rule (Wide by default), so the clients' pictures are wide and the
    /// shared state says so; a Classic room stays the ROM's.</summary>
    [SkippableTheory]
    [InlineData(ClassicViewRule.Wide)]
    [InlineData(ClassicViewRule.Fill)]
    [InlineData(ClassicViewRule.Classic)]
    public void TheMatchTakesTheRoomsViewRule(ClassicViewRule rule)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(humans0: 1, humans1: 1, team0: 3, team1: 5, viewRule: rule);
        ClassicNetMatch net = ClassicNetMatch.Create(rom, config, 0x1234);
        Assert.Equal(rule, net.Match.ViewRule);
        Assert.Equal(ClassicViewRule.Wide, new MatchConfig(humans0: 1, humans1: 1).ViewRule);   // the default room
    }

    /// <summary>E32.f: a guest plays the room's skill rule: the config of the Start message it receives makes the match's rules.</summary>
    [SkippableTheory]
    [InlineData(SkillRule.Original)]
    [InlineData(SkillRule.Hack)]
    public void TheGuestsMatchTakesTheRoomsSkillRule(SkillRule rule)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var room = new MatchConfig(humans0: 1, humans1: 1, team0: 3, team1: 5, skillRule: rule);
        var start = (Kunio.Game.Net.Messages.Start)Kunio.Game.Net.Messages.MessageCodec.Read(
            Kunio.Game.Net.Messages.MessageCodec.ToBytes(new Kunio.Game.Net.Messages.Start(room, new Series(1), 0x1234, 0, 0)));
        ClassicNetMatch net = ClassicNetMatch.Create(rom, start.Config, 0x1234);
        Assert.Equal((rule, ShotRule.Hack), (net.Match.Rules!.SkillRule, net.Match.Rules.ShotRule));
    }

    [SkippableFact]
    public void TheMusicCommandSetsTheTune()
    {
        // E25.s: Music writes $055A (the kickoff's tune request), nothing else of the snapshot.
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        ClassicNetMatch net = ClassicNetMatch.Create(rom, new MatchConfig(humans0: 1, humans1: 1), 0x1234);
        byte[] before = net.Match.SaveState();
        net.Apply(Kunio.Game.Net.Simulation.MatchCommands.Music(0x52));
        byte[] after = net.Match.SaveState();
        Assert.Equal(0x52, after[0x55A]);
        after[0x55A] = before[0x55A];
        Assert.Equal(before, after);
    }
}
