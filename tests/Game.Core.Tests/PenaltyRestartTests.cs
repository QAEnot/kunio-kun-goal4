using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests;

public class PenaltyRestartTests
{
    private static int X(ReadOnlySpan<byte> ram, int obj) => ram[0x314 + obj] | ram[0x327 + obj] << 8;

    [SkippableTheory]
    [InlineData(0, 0xEC, 0xC0, true, true)]
    [InlineData(1, 0x315, 0xC0, true, true)]
    [InlineData(0, 0x90, 0x70, true, true)]
    [InlineData(1, 0x370, 0x110, true, true)]
    [InlineData(0, 0xED, 0xC0, true, false)]
    [InlineData(1, 0x314, 0xC0, true, false)]
    [InlineData(1, 0x370, 0xC0, false, false)]
    public void ContactThroughRestart(int defender, int x, int y, bool online, bool penalty)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(1, 1, penalties: false);
        var rules = online ? MatchRules.ForNetplay(config) : new MatchRules(config);
        var start = MatchStarter.Start(config, rom, 0x1234);
        var ram = start.Ram.ToArray();
        ram[0x59] = 2;
        ram[0x52A] = ram[0x52B] = 0;
        ram[0x52E] = 2;
        ram[0x52F] = 1;
        ram[0x559] = 1;
        ram[0x4D6] = 4;
        int kicker = defender ^ 1;
        for (int i = 0; i <= 1; i++)
        {
            ram[0x314 + i] = (byte)x;
            ram[0x327 + i] = (byte)(x >> 8);
            ram[0x34D + i] = (byte)y;
            ram[0x360 + i] = (byte)(y >> 8);
            ram[0xD9 + i] = 1;
            ram[0x459 + i] = (byte)(i == defender ? 0x22 : 1);
            ram[0x4E4 + i] = (byte)(i == defender ? 100 : 1);
        }
        // The predicting client has no statistics observer.
        using (ClassicStepState.Enter(new ClassicStepState { Rules = rules }))
        {
            ClassicPlayerContact.Collide(ram, defender, rom);
            Assert.Equal(0x60, ram[0x5C]);
            ClassicFieldEvents.Run(ram, rom);
            Assert.Equal(online && !penalty ? 0x85 : 0x84, ram[0x5F8]);
            ClassicMatchFlow.NextSubScreen(ram);
        }
        Assert.Equal(0, ram[0x59]);
        var match = new ClassicMatch(rom, ram) { Rules = rules, Teams = start.Teams };
        var pads = new byte[4];
        match.Step(pads);
        var r = match.Ram;
        Assert.Equal(1, r[0x59]);
        Assert.Equal(penalty ? 4 : 5, r[0x5F8] & 0x7F);
        Assert.Equal(0, r[0x57] & 0x20);
        Assert.Equal(ram.AsSpan(0x5BE, 4).ToArray(), r.Slice(0x5BE, 4).ToArray());
        Assert.Equal((2, 1, 1), ((int)r[0x52E], (int)r[0x52F], (int)r[0x559]));
        if (!penalty)
        {
            Assert.Equal(3, r[0x55B]);
            return;
        }
        Assert.Equal(defender == 0 ? 0xF0 : 0x310, X(r, 12));
        Assert.Equal(0xC1, r[0x359]);
        Assert.Equal(defender == 0 ? 0x118 : 0x2E8, X(r, kicker));
        Assert.Equal(defender == 0 ? 0x98 : 0x368, X(r, 10 + defender));
        for (int i = 0; i < 10; i++)
            if (i != kicker) Assert.InRange(X(r, i), 0x100, 0x300);
        for (int frame = 0; frame < 180 && match.Ram[0x59] == 1; frame++)
        {
            pads[kicker] = (byte)((kicker == 0 ? 1 : 2) | (frame % 2 == 0 ? 0x40 : 0));
            match.Step(pads);
        }
        Assert.Equal(2, match.Ram[0x59]);
        Assert.Equal(0, match.Ram[0x55B]);
        Assert.Equal(kicker, match.Ram[0x4D6]);
        Assert.NotEqual(0, match.Ram[0x492] & 0xC0);
    }

    [SkippableTheory]
    [InlineData(0, 0)]
    [InlineData(1, 4)]
    [InlineData(1, 10)]
    [InlineData(6, 0)]
    public void RestartSurvivesRollbackAndUsesTheAssignedPlayer(int count, int kicker)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var controllers = new byte[TeamLineup.Positions];
        controllers[kicker / 2] = 1;
        var single = new TeamLineup(Formation.F212, [0, 1, 2, 3, 4, 5], controllers, 1);
        var config = new MatchConfig(count, 6, lineup0: count == 1 ? single : null);
        var start = MatchStarter.Start(config, rom, 0x1234);
        var match = start.Match(rom, MatchRules.ForNetplay(config));
        var saved = match.SaveState();
        saved[0x52A] = 0;
        saved[0x52B] = 1;
        saved[0x55B] = ClassicKickoffSetup.PenaltyRestart;
        match.LoadState(saved);
        var pads = new byte[12];
        match.Step(pads);
        Assert.Equal(0x2E8, X(match.Ram, kicker));
        var restored = start.Match(rom, MatchRules.ForNetplay(config));
        restored.LoadState(match.SaveState());
        restored.Facts = [];
        for (int frame = 0; frame < 180 && match.Ram[0x59] == 1; frame++)
        {
            pads[0] = (byte)(1 | (frame % 2 == 0 ? 0x40 : 0));
            match.Step(pads);
            restored.Step(pads);
            Assert.Equal(match.Hash(), restored.Hash());
        }
        Assert.Equal(2, match.Ram[0x59]);
        Assert.Equal(kicker, match.Ram[0x4D6]);
        Assert.NotEqual(0, match.Ram[0x492] & 0xC0);
    }
}
