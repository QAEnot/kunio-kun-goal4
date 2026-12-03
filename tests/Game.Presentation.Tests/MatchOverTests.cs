using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Presentation.Tests;

/// <summary>
/// E8.g: a match with rules that is over (the original's main menu, <see cref="MatchRules.IsOver"/>) takes no further step through the
/// presentation either (the client's PpuFrameSource steps it there). Before, a step ran the original's menus: a new match whose half-time
/// break opened the locker room again and again, or the menu 02/05, whose text 05:8DA9 the pack lacked one byte of.
/// </summary>
public sealed class MatchOverTests
{
    [SkippableFact]
    public void AnOverMatchStaysOverThroughThePresentation()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(1, 0, MatchMode.Minibattle, false, MatchConfig.MinOvertimeSeconds, false, 0, false, MatchConfig.MinHalfSeconds,
            team0: 13, team1: 12);
        var match = new ClassicMatch(rom, MatchStarter.Start(config, rom, 7).Ram) { Rules = new MatchRules(config) };
        var random = new Random(3);
        byte pad = 0;
        for (int s = 0; s < 60000 && !match.Over; s++)
        {
            if (s % 8 == 0) pad = (byte)random.Next(256);
            match.Step(new byte[] { pad, 0, 0, 0 });
        }

        Assert.True(match.Over);
        byte[] ram = match.Ram.ToArray(), before = (byte[])ram.Clone();
        var p = new ClassicPresentation(LocalAssets.Rom!.Chr) { Field = new FieldLayer(), Sprites = new SpriteLayer(), ConsoleFieldLines = false };
        p.StepState.ViewRule = ClassicViewRule.Wide;
        p.StepState.Rules = new MatchRules(config);
        p.InterruptsFromState(ram);
        for (int s = 0; s < 120; s++) p.Step(ram, rom, new byte[] { (byte)(s % 2 == 0 ? 0x80 : 0x10), 0, 0, 0 }, null);
        Assert.Equal(before, ram);
    }
}
