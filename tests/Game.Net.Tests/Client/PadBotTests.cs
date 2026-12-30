using System;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Simulation;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;
using static Kunio.Game.Net.Tests.Server.ServerCoreTests;

namespace Kunio.Game.Net.Tests.Client;

/// <summary>E31.d: <see cref="PadBot"/> drives the real match (<see cref="ClassicNetMatch"/> of the local ROM, 3 against 3 humans, an
/// extended line-up: humans 1, 3, 5 on side 0 = objects 0, $0A, 2; humans 2, 4, 6 on side 1 = objects 1, $0B, 3), every human a bot.</summary>
public sealed class PadBotTests
{
    private const int Bots = 6, LowGoalX = 0x70, HighGoalX = 0x390;

    private readonly ITestOutputHelper _output;

    public PadBotTests(ITestOutputHelper output) => _output = output;

    private sealed class Run
    {
        public readonly MatchConfig Config;
        public readonly ClassicNetMatch Net;
        public readonly PadBot[] Bots = new PadBot[PadBotTests.Bots + 1];
        public readonly byte[] Inputs = new byte[12];
        public int Step;

        public Run(int seed = 0, MatchConfig? config = null, bool classic = false)
        {
            var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
            Config = config ?? new MatchConfig(humans0: 3, humans1: 3);
            if (classic)
            {
                var start = MatchStarter.Start(Config, rom, 0x1234);
                Net = new ClassicNetMatch(start.Match(rom, MatchRules.ForCpuReplay(Config)), Config, start.PadHumans);
            }
            else Net = ClassicNetMatch.Create(rom, Config, 0x1234);
            for (int h = 1; h <= PadBotTests.Bots; h++) Bots[h] = new PadBot(seed * 100 + h);
        }

        public ReadOnlySpan<byte> Ram => Net.Match.Ram;

        /// <summary>One step with every bot's pad (a held break ends at once, as the captains would).</summary>
        public void Advance()
        {
            if (Net.HeldBreak) Net.Apply(MatchCommands.EndBreak(Config));
            for (int h = 1; h <= PadBotTests.Bots; h++) Inputs[h - 1] = Bots[h].Pad(Net, h);
            Net.Step(Inputs);
            Step++;
        }

        public int X(int o) => Ram[0x314 + o] | Ram[0x327 + o] << 8;
        public int Y(int o) => Ram[0x34D + o] | Ram[0x360 + o] << 8;
        public bool Play => Ram[0x59] == 2 && (Ram[0x5C] & 0x81) == 0;
        public bool Owns(int obj) => (Ram[0x492] & 0x40) != 0 && Ram[0x4D6] == obj;
        public int ToBall(int o) => Math.Max(Math.Abs(X(o) - X(0x0C)), Math.Abs(Y(o) - Y(0x0C)));
    }

    [SkippableFact]
    public void FromTheKickoffTheBotsPlayerRunsToTheBall()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var run = new Run();
        while (!run.Play && run.Step < 300) run.Advance();                 // the kicker's bot passes (A) to start play
        Assert.True(run.Play, "the kickoff did not start play");
        Assert.InRange(run.Step, 10, 120);

        const int Obj = 3;                                                  // human 6: side 1's forward, not the kicker
        int before = run.ToBall(Obj);
        byte pad = run.Bots[6].Pad(run.Net, 6);
        Assert.Equal(run.X(0x0C) < run.X(Obj) ? PadBot.Left : PadBot.Right, pad & (PadBot.Left | PadBot.Right));
        for (int i = 0; i < 20; i++) run.Advance();
        _output.WriteLine($"play from step {run.Step - 20}; object 3 to the ball {before:X} -> {run.ToBall(Obj):X} in 20 steps");
        Assert.True(run.ToBall(Obj) < before - 0x10, $"distance to the ball {before:X} -> {run.ToBall(Obj):X}");
    }

    [SkippableTheory]
    [InlineData(1, 0)]                                                      // side 0 attacks high X
    [InlineData(2, 1)]                                                      // side 1 attacks low X
    public void ACarrierHeadsForTheOpponentsGoal(int human, int obj)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var run = new Run();
        int goal = (obj & 1) == 0 ? HighGoalX : LowGoalX;
        int carries = 0;
        while (run.Step < 4000 && carries < 3)
        {
            run.Advance();
            if (!run.Play || !run.Owns(obj) || Math.Abs(goal - run.X(obj)) <= PadBot.ShotRange) continue;
            byte pad = run.Bots[human].Pad(run.Net, human);
            Assert.Equal(goal > run.X(obj) ? PadBot.Right : PadBot.Left, pad & (PadBot.Left | PadBot.Right));
            int from = Math.Abs(goal - run.X(obj)), steps = 0;
            while (steps < 8 && run.Owns(obj)) { run.Advance(); steps++; }
            if (steps < 8) continue;                                        // lost the ball (a tackle) before it could show
            Assert.True(Math.Abs(goal - run.X(obj)) < from, $"step {run.Step}: to the goal {from:X} -> {Math.Abs(goal - run.X(obj)):X}");
            carries++;
        }

        _output.WriteLine($"{carries} carries of 8 steps checked by step {run.Step}");
        Assert.True(carries > 0, "the bot's player never carried the ball for 8 steps");
    }

    [SkippableTheory]
    // Keep the original E31.d input stream under its pre-E32 skill rules. Hack
    // changes possession and shot timing, so also exercise a scoring Hack match.
    [InlineData(SkillRule.Original, 0)]
    [InlineData(SkillRule.Hack, 1)]
    public void BotsBringTheBallToAGoalAndScore(SkillRule skills, int seed)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var run = new Run(seed, new MatchConfig(3, 3, skillRule: skills));
        int nearGoal = 0, goals = 0, kickoffs = 0, sub = 0;
        byte score0 = 0, score1 = 0;
        for (int i = 0; i < 2500; i++)                                     // about 2 minutes of match time (3 frames a step)
        {
            run.Advance();
            for (int h = 0; h < Bots; h++) Assert.Equal(0, run.Inputs[h] & 0x30);   // never Start or Select
            if (sub == 1 && run.Ram[0x59] == 2) kickoffs++;
            sub = run.Ram[0x59];
            int bx = run.X(0x0C), by = run.Y(0x0C);
            if (run.Play && (bx <= LowGoalX + 0x30 || bx >= HighGoalX - 0x30) && by >= 0x95 - 0x10 && by <= 0xF3 + 0x10) nearGoal++;
            if (run.Ram[0x52E] != score0 || run.Ram[0x52F] != score1)
            {
                goals++;
                score0 = run.Ram[0x52E];
                score1 = run.Ram[0x52F];
            }
        }

        _output.WriteLine($"{nearGoal} steps with the ball in a goal area, {goals} goals, {kickoffs} kickoffs");
        Assert.True(nearGoal > 0, "the ball never reached a goal area");
        Assert.True(goals > 0, "no goal in 2500 steps");
        Assert.True(kickoffs >= goals, $"{kickoffs} kickoffs for {goals} goals");    // play restarts: the kickers' bots press A
    }

    [SkippableFact]
    public void TheSameSeedPlaysTheSameMatchAndExtraCallsChangeNothing()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var a = new Run(seed: 7);
        var b = new Run(seed: 7);
        for (int i = 0; i < 1500; i++)
        {
            for (int h = 1; h <= Bots; h++) b.Bots[h].Pad(b.Net, h);       // a Godot frame without a step: the same pads after it
            a.Advance();
            b.Advance();
            Assert.Equal(a.Inputs, b.Inputs);
        }

        Assert.Equal(a.Net.Hash(), b.Net.Hash());
        var c = new Run(seed: 8);
        for (int i = 0; i < 1500; i++) c.Advance();
        Assert.NotEqual(a.Net.Hash(), c.Net.Hash());                       // another seed plays another match
    }

    [SkippableFact]
    public void AClassicLineUpDrivesThePadsObject()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var run = new Run(config: new MatchConfig(humans0: 1, humans1: 1), classic: true);
        Assert.Null(run.Net.Match.Humans);
        for (int i = 0; i < 20; i++) run.Advance();
        Assert.Equal(run.Ram[0x568], PadBot.ControlledObject(run.Net, 1));    // pad 0 = human 1
        Assert.Equal(run.Ram[0x569], PadBot.ControlledObject(run.Net, 2));
        Assert.Equal(-1, PadBot.ControlledObject(run.Net, 3));
        while (!run.Play && run.Step < 300) run.Advance();
        Assert.True(run.Play, "the kickoff did not start play");
    }

    [Fact]
    public void AMatchThatIsNotTheClassicOneGetsNoInput()
    {
        Assert.Equal(0, new PadBot(1).Pad(new FakeMatch(), 1));
        Assert.Equal(0, new PadBot(1).Pad((NetClient)null!));
    }
}
