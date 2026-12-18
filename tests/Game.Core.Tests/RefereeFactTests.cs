using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests;

public class RefereeFactTests
{
    [Theory]
    [InlineData(0, 0xEC, 0xC0, true)]
    [InlineData(0, 0xED, 0xC0, false)]
    [InlineData(1, 0x314, 0xC0, false)]
    [InlineData(1, 0x315, 0xC0, true)]
    [InlineData(1, 0x378, 0x60, false)]
    [InlineData(1, 0x378, 0x121, false)]
    public void FoulUsesVictimPositionNotRestartVariant(int offender, int x, int y, bool penalty)
    {
        var ram = new byte[ClassicMatch.StateSize];
        int victim = offender ^ 1;
        ram[0x314 + victim] = (byte)x;
        ram[0x327 + victim] = (byte)(x >> 8);
        ram[0x34D + victim] = (byte)y;
        ram[0x360 + victim] = (byte)(y >> 8);
        var before = ram.ToArray();
        var state = new ClassicStepState { Facts = [] };
        using var scope = ClassicStepState.Enter(state);
        MatchFact.Foul(ram, offender, victim, 3);
        var fact = Assert.Single(state.Facts);
        Assert.Equal(penalty ? MatchAction.PenaltyFoul : MatchAction.FreeKickFoul, fact.Action);
        Assert.Equal((offender, victim), (fact.Player, fact.Other));
        Assert.Equal(before, ram);
    }

    [Theory]
    [InlineData(0xC0, 16, 8, true)]
    [InlineData(0xC0, 16, -8, false)]
    [InlineData(0x94, 16, 8, false)]
    [InlineData(0xC0, 64, 8, false)]
    public void DefenceForecastChecksDirectionPostsAndBarWithoutChangingWind(int y, int z, int vx, bool expected)
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x333] = 3;
        ram[0x465] = 0x85;
        ram[0x320] = 0x70;
        ram[0x359] = (byte)y;
        ram[0x392] = (byte)z;
        ram[0x402] = (byte)vx;
        ram[0x5FC] = ram[0x600] = 1;
        ram[0x50D] = 0x80;
        var before = ram.ToArray();
        var state = new ClassicStepState { Facts = [] };
        using var scope = ClassicStepState.Enter(state);
        MatchFact.Contact(ram, 11, 0x10);
        Assert.Equal(expected, Assert.Single(state.Facts).ThreatensGoal);
        Assert.Equal(before, ram);
    }

    [SkippableTheory]
    [InlineData(0x48, 0, 0, 0x70, MatchAction.Corner, 0)]
    [InlineData(0x48, 1, 3, 0xE0, MatchAction.Corner, 1)]
    [InlineData(0x48, 1, 0, 0x70, MatchAction.GoalKick, 0)]
    [InlineData(0x44, 1, 0, 0x70, MatchAction.ThrowIn, 0)]
    public void RestartRemembersWhoPutItOut(byte script, byte last, byte xHigh, byte y, MatchAction action, int bottom)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg);
        var state = new ClassicStepState { Facts = [] };
        using var scope = ClassicStepState.Enter(state);
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x5C] = script;
        ram[0x4D6] = last;
        ram[0x333] = xHigh;
        ram[0x359] = y;
        ClassicFieldEvents.Run(ram, rom);
        var fact = Assert.Single(state.Facts);
        Assert.Equal(action, fact.Action);
        Assert.Equal(bottom, fact.Detail);
        Assert.Equal(last, fact.Other);
        Assert.Equal(last ^ 1, fact.Player & 1);
        Assert.Equal(ram[0x4D6], fact.Player);
    }
}
