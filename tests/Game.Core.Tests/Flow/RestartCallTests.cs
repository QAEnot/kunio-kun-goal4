using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests.Flow;

public class RestartCallTests
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
    }

    private static MatchConfig Six()
    {
        byte[] chars = [0, 1, 2, 3, 4, 5];
        return new MatchConfig(6, 6,
            lineup0: new TeamLineup(Formation.F212, chars, [1, 3, 5, 7, 9, 11], 1),
            lineup1: new TeamLineup(Formation.F212, chars, [2, 4, 6, 8, 10, 12], 2));
    }

    [SkippableTheory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void FirstTeammateWinsOnceEvenOutsideTheFourSlots(int side, bool online)
    {
        var rom = Rom();
        var config = Six();
        var start = MatchStarter.Start(config, rom, 0x2468);
        var match = start.Match(rom, online ? MatchRules.ForNetplay(config) : new MatchRules(config));
        match.ViewRule = ClassicViewRule.Wide;
        byte[] initial = match.SaveState(), pads = new byte[12];
        initial[0x52A] = (byte)side;
        initial[0x52B] = (byte)(side ^ 1);
        match.LoadState(initial);
        int beeps = 0;
        match.Apu.Requested = (id, _) => { if (id == 0x32) beeps++; };
        for (int i = 0; i < 40; i++) match.Step(pads);
        pads[side ^ 1] = pads[side] = 0x20; // opponent and taker
        match.Step(pads);
        Assert.Equal(0, beeps);
        pads[side + 4] = 0x20;
        match.Step(pads);
        Assert.Equal(1, beeps);
        Assert.Equal(side + 5, match.Passes.RestartCall);
        var snapshot = match.SaveState();
        pads[side + 2] = 0x20;
        pads[side] = 0x80;
        ulong Release()
        {
            for (int i = 0; i < 40 && match.Ram[0x59] == 1; i++) match.Step(pads);
            Assert.Equal(2, match.Ram[0x59]);
            Assert.Equal(7, match.Ram[0x465] & 127);
            Assert.Equal(side + 4, match.Passes.Target);
            Assert.Equal(0, match.Passes.RestartCall);
            return match.Hash();
        }
        ulong hash = Release();
        match.LoadState(snapshot);
        Assert.Equal(hash, Release());
        Assert.Equal(1, beeps);
    }

    [SkippableTheory]
    [InlineData(0x44, 2)]
    [InlineData(0x48, 3)]
    [InlineData(0x48, 10)]
    public void FourPadsRecheckAtReleaseAndRearmOnTheNextRestart(byte script, byte taker)
    {
        var rom = Rom();
        var state = new ClassicStepState { Rules = new MatchRules(new MatchConfig(2, 2)) };
        using var scope = ClassicStepState.Enter(state);
        byte[] ram = new byte[ClassicMatch.StateSize];
        ram[0x59] = 6;
        ram[0x5C] = script;
        ram[0x4D6] = taker;
        byte side = (byte)(taker & 1);
        int a = 4 + side, b = 6 + side;
        for (int obj = 0; obj < 12; obj++)
        {
            ram[0x314 + obj] = 80;
            ram[0x34D + obj] = 120;
        }
        ram[0x568] = (byte)a;
        ram[0x56A] = (byte)b;
        ram[0x08] = ram[0x0A] = 0x20;
        ram[0xD9 + a] = ram[0xD9 + b] = 1;
        RestartCalls.Poll(ram, rom);
        Assert.Equal(a + 1, state.Passes.RestartCall);
        ram[0x08] = 0;
        RestartCalls.Poll(ram, rom);
        Assert.Equal(a + 1, state.Passes.RestartCall);
        ram[0x67E + side] = (byte)(0x10 | (side ^ 1));
        ram[0x327 + a] = 2; // left view after the visibility flags were calculated
        ram[0x465] = 4;
        ClassicBallPass.RunHandler(ram, 12, rom);
        Assert.Equal(b, state.Passes.Target);
        Assert.Equal(0, state.Passes.RestartCall);
        RestartCalls.Poll(ram, rom);
        Assert.Equal(b + 1, state.Passes.RestartCall);
        ram[0x34D + b] = 200;
        Assert.Equal(0xFF, RestartCalls.Target(ram, state, taker, side ^ 1));
    }

    [SkippableFact]
    public void FillChecksTheCommonFieldAtReleaseEvenIfTheCallerWasInitiallyOutside()
    {
        var rom = Rom();
        var state = new ClassicStepState { Rules = MatchRules.ForNetplay(Six()), ViewRule = ClassicViewRule.Fill };
        using var scope = ClassicStepState.Enter(state);
        byte[] ram = new byte[ClassicMatch.StateSize];
        ram[0x59] = 6;
        ram[0x5C] = 0x44;
        ram[0x4D6] = 3;
        ram[0x568] = 1;
        ram[0x08] = 0x20;
        ram[0xDA] = 1;
        ram[0x34E] = 96;
        ram[0x315] = 160;
        ram[0x328] = 1; // 416, visible on a large canvas only
        state.Pause = 1;
        RestartCalls.Poll(ram, rom);
        Assert.Equal(0, state.Passes.RestartCall);
        state.Pause = 0;
        RestartCalls.Poll(ram, rom);
        Assert.Equal(2, state.Passes.RestartCall);
        Assert.Equal(0xFF, RestartCalls.Target(ram, state, 3, 0xFF));
        ram[0x315]--;
        Assert.Equal(1, RestartCalls.Target(ram, state, 3, 0xFF));
        ram[0x75] = 0x7F;
        Assert.Equal(0xFF, RestartCalls.Target(ram, state, 3, 0xFF));
    }

    [SkippableFact]
    public void FreeKickQueuesTheCalledPassOnPickup()
    {
        var rom = Rom();
        var config = Six();
        var match = MatchStarter.Start(config, rom, 110).Match(rom, MatchRules.ForNetplay(config));
        var state = match.SaveState();
        state[0x55B] = 3;
        state[0x52A] = 0;
        state[0x52B] = 1;
        match.LoadState(state);
        byte[] pads = new byte[12];
        for (int i = 0; i < 100; i++)
        {
            if (i >= 21) pads[0] = 1;
            pads[2] = (byte)(i == 20 ? 0x20 : 0);
            match.Step(pads);
            if (i == 20) Assert.Equal(3, match.Passes.RestartCall);
            if (match.Passes.Target == 2) break;
        }
        Assert.Equal(2, match.Passes.Target);
        Assert.Equal(0, match.Passes.RestartCall);
    }

    [SkippableFact]
    public void LiveRestartsKeepTheCallThroughTheLaunchAnimation()
    {
        var rom = Rom();
        var config = Six();
        var seen = new HashSet<string>();
        for (ushort seed = 110; seed < 122 && seen.Count < 3; seed++)
        {
            var match = MatchStarter.Start(config, rom, seed).Match(rom, new MatchRules(config));
            var random = new Random(seed);
            byte[] pads = new byte[12];
            for (int s = 0; s < 12000 && !match.Over && seen.Count < 3; s++)
            {
                if (s % 4 == 0)
                    for (int i = 0; i < 12; i++) pads[i] = (byte)(random.Next(256) & 0xCF);
                byte[]? before = match.Ram[0x59] == 6 ? match.SaveState() : null;
                match.Step(pads);
                if (before == null || match.Ram[0x59] != 2) continue;
                int taker = before[0x4D6];
                string kind = (before[0x5C] & 4) != 0 ? "throw" : taker >= 10 ? "goal kick" : "corner";
                if (!seen.Add(kind)) continue;
                // Put a receiver in the center of the actual camera on the last waiting step.
                int obj = (taker + 2) % 12;
                int x = (before[0xF0] | before[0xF1] << 8) + 128;
                int y = (before[0xF2] | before[0xF3] << 8) + 92;
                before[0x314 + obj] = (byte)x;
                before[0x327 + obj] = (byte)(x >> 8);
                before[0x34D + obj] = (byte)y;
                before[0x360 + obj] = (byte)(y >> 8);
                before[0x386 + obj] = before[0x399 + obj] = 0;
                before[0xD9 + obj] = 1;
                var replay = new ClassicMatch(rom, before) { Rules = match.Rules, Teams = match.Teams };
                byte[] call = new byte[12];
                call[obj] = 0x20;
                replay.Step(call);
                Array.Clear(call);
                for (int i = 0; i < 8 && replay.Passes.RestartCall != 0; i++)
                {
                    replay.LoadState(replay.SaveState());
                    replay.Step(call);
                }
                Assert.True(replay.Passes.Target == obj, $"{kind} seed {seed} step {s} expected {obj}, got {replay.Passes.Target}");
                Assert.Equal(0, replay.Passes.RestartCall);
            }
        }
        Assert.Equal(3, seen.Count);
    }
}
