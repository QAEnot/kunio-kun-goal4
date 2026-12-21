using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;
using Kunio.Nes.Oracle;
using Xunit;

namespace Kunio.Game.Net.Tests.Simulation;

public sealed class ClassicNetMatchTests
{
    [SkippableTheory]
    [InlineData(20, 3, 1)]
    [InlineData(30, 2, 2)]
    [InlineData(60, 1, 3)]
    public void SimulationRateSurvivesStartAndRestore(int fps, int frames, int lead)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(6, 6, simulationFps: fps);
        var server = ClassicNetMatch.Create(rom, config, 0x2468);
        var packet = new Start(config, new Series(1), 0x2468, server.Hash(), 1000);
        var start = Assert.IsType<Start>(MessageCodec.Read(MessageCodec.ToBytes(packet)));
        var client = ClassicNetMatch.Create(rom, start.Config, start.Seed);
        var timing = new Kunio.Game.Net.Client.Timing.ClientTiming();
        timing.OnPong(0, 40, 80, -1, -1);
        _ = new Kunio.Game.Net.Client.MatchClient(client, start, 1, timing, 80, _ => { });
        Assert.Equal(lead, timing.TargetLead);
        var pads = new byte[12];
        for (int i = 0; i < 200; i++)
        {
            server.Step(pads);
            if (i == 149) client.LoadState(server.SaveState());
            else client.Step(pads);
            Assert.Equal(frames, server.Frames);
            Assert.Equal(server.Hash(), client.Hash());
        }
    }

    [SkippableFact]
    public void ReconnectedCarrierShootsWithAStaleTeamTarget()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(1, 0, team0: 0, team1: 3);
        var host = ClassicNetMatch.Create(rom, config, 0x2468);
        var pads = new byte[12];
        for (int step = 0; step < 190; step++)
        {
            pads[0] = (byte)(step >= 120 && step < 125 ? 128 : 0);
            host.Step(pads);
        }
        pads[0] = 0x40;
        host.Step(pads);
        var state = host.SaveState();
        Assert.Equal((0, 64), ((int)state[0x4D6], state[0x492] & 64));
        state[0x67A] = 2;
        host.LoadState(state);
        var guest = ClassicNetMatch.Create(rom, config, 0x2468);
        guest.LoadState(host.SaveState());
        pads[0] = 0;
        for (int i = 0; i < 12; i++)
        {
            host.Step(pads);
            guest.Step(pads);
            if (i == 0) Assert.Equal(9, host.Match.Ram[0x459] & 127);
            Assert.Equal(host.Hash(), guest.Hash());
        }
    }

    [SkippableTheory]
    [InlineData(SkillJump.None, false)]
    [InlineData(SkillJump.Normal, false)]
    [InlineData(SkillJump.High, true)]
    [InlineData(SkillJump.None, false, true)]
    public void CustomSkillStateReachesAReconnectingPeerMidMove(SkillJump jump, bool midair, bool strike = false)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(1, 0, team0: 0, team1: 3);
        ClassicNetMatch Create()
        {
            var teams = MatchStarter.Records(config, rom);
            teams[0].SetCustomSkills([
                new CustomSkill("Dash", 1, 192, 1, true, true, [new(4, 1, 6, jump: jump,
                    attack: strike ? SkillAttack.Power : SkillAttack.None), new(3, 8, 4), new(2, 1, 3)]),
                new CustomSkill("Air", 1, 64, 0, true, false, [new(5, 8, 3)], inAir: true)
            ]);
            return ClassicNetMatch.Create(rom, config, 0x2468, teams);
        }
        var host = Create();
        var pads = new byte[12];
        for (int step = 0; step < 190; step++)
        {
            pads[0] = (byte)(step >= 120 && step < 125 ? 128 : 0);
            host.Step(pads);
        }
        int size = host.SaveState().Length;
        if (strike)
        {
            var ready = host.SaveState();
            foreach (int a in new[] { 0x301, 0x314, 0x327, 0x33A, 0x34D, 0x360 }) ready[a + 1] = ready[a];
            ready[0x45A] = 0x81;
            ready[0x487] = 0;
            ready[0x47A] = 0xFF;
            ready[0xD9] = ready[0xDA] = 1;
            ready[0x4E4] = 200;
            ready[0x4E5] = 50;
            host.LoadState(ready);
        }
        pads[0] = (byte)(host.Match.Ram[0x4A3] >= 128 ? 0xC2 : 0xC1);
        host.Step(pads);
        Assert.Equal(size + CustomSkillState.Size, host.SaveState().Length);
        if (strike)
        {
            Assert.Equal(48, host.Match.Ram[0x4E5]);
            Assert.Equal(64, host.SaveState()[size + 12] & 64);
        }
        if (midair)
        {
            pads[0] = 0;
            host.Step(pads);
            pads[0] = 64;
            host.Step(pads);
            Assert.Equal(2, host.SaveState()[size]);
        }
        var packet = MessageCodec.ToBytes(new State(midair ? 193 : 191, host.SaveState()));
        var guest = Create();
        guest.LoadState(Assert.IsType<State>(MessageCodec.Read(packet)).Snapshot);
        Assert.Equal(host.Hash(), guest.Hash());
        pads[0] &= 3;
        for (int i = 0; i < 30; i++)
        {
            host.Step(pads);
            guest.Step(pads);
            Assert.Equal(host.Hash(), guest.Hash());
        }
        Assert.Equal(size, guest.SaveState().Length);
    }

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
