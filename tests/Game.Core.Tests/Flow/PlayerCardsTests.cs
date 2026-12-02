using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E14.h.2: the tactics cards read the roster as T358's screen shows it (run, tasks/E14-new-ui/h-lineup-screen/NOTES.md).</summary>
public sealed class PlayerCardsTests
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
    }

    [SkippableFact]
    public void JapanOneAsOnT358sScreen()
    {
        ClassicPrgRom rom = Rom();
        string Card(int c) { PlayerCard p = PlayerCards.Read(rom, Teams.Japan1, c); return $"{p.Hp} {p.Strength:00} {p.SpeedLetter} {p.BehaviourIcon}"; }
        Assert.Equal(new[] { "50 16 B ★", "50 12 A ?", "55 08 B ×", "60 12 D ♥", "45 12 B ×", "60 12 C ♥" }, Enumerable.Range(0, 6).Select(Card));
    }

    [SkippableFact]
    public void EveryTeamHasPlausibleCards()
    {
        ClassicPrgRom rom = Rom();
        for (int team = 0; team < MatchConfig.TeamCount; team++)
            for (int c = 0; c < TeamLineup.Positions; c++)
            {
                PlayerCard p = PlayerCards.Read(rom, team, c);
                Assert.InRange(p.Hp, 20, 99);
                Assert.Contains(p.Strength, new[] { 8, 12, 16, 20 });
            }
        Assert.NotEqual(PlayerCards.Read(rom, Teams.Japan1, 0).Hp + "" + PlayerCards.Read(rom, Teams.Japan1, 1).Hp,
            PlayerCards.Read(rom, Teams.Japan2, 0).Hp + "" + PlayerCards.Read(rom, Teams.Japan2, 1).Hp);   // Japan 2: roster 7-12
    }
}
