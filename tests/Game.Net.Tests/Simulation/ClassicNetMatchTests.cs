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
