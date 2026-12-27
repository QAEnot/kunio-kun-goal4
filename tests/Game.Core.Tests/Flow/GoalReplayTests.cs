using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Core.Tests.Flow;

public class GoalReplayTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RuleRoundTrips(bool enabled)
    {
        var config = MatchConfig.Read(new MatchConfig(goalReplays: enabled).ToBytes());
        Assert.Equal(enabled, new MatchRules(config).GoalReplays);
        Assert.Equal(enabled, MatchRules.ForNetplay(config).GoalReplays);
    }

    [Fact]
    public void EveryTimingUsesTheTailOfTheSameRingAndSurvivesRestore()
    {
        Assert.Equal((5, 4), (new MatchConfig().ReplaySeconds, new MatchConfig().ReplaySlowdown));
        byte[] ram = new byte[ClassicMatch.StateSize];
        for (int seconds = 2; seconds <= 5; seconds++)
        for (int slowdown = 1; slowdown <= 4; slowdown++)
        {
            var config = MatchConfig.Read(new MatchConfig(replaySeconds: seconds, replaySlowdown: slowdown).ToBytes());
            var replay = new ClassicStepState { Rules = MatchRules.ForNetplay(config) }.Replay;
            const int captured = 867;
            for (int i = 0; i < captured; i++) replay.Recorded();
            replay.Goal(ram, null);
            replay.EndStep(true);
            Assert.Equal(seconds * 60, replay.Length);
            for (int i = 0; i < seconds * 60 * slowdown; i++)
            {
                if (i == 77)
                {
                    byte[] snapshot = new byte[GoalReplay.Size];
                    replay.Save(snapshot);
                    replay = new ClassicStepState { Rules = new MatchRules(config) }.Replay;
                    replay.Load(snapshot, false);
                }
                Assert.True(replay.Continue(ram, null));
                Assert.Equal((captured - seconds * 60 + i / slowdown) % GoalReplay.Capacity, replay.Index);
                replay.Advance();
            }
            Assert.False(replay.Continue(ram, null));
        }
    }

    [Fact]
    public void LastShotKeepsOneSecondOfCarryAndTheWholeFlightUntilTheFirstFadeFrame()
    {
        var config = MatchConfig.Read(new MatchConfig(replaySeconds: GoalReplay.LastShot).ToBytes());
        var state = new ClassicStepState { Rules = MatchRules.ForNetplay(config) };
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x59] = 2;
        var replay = state.Replay;
        void Record(int frames)
        {
            replay.BeforeBallMovement(ram);
            Assert.True(replay.PrepareCapture(ram));
            for (int i = 0; i < frames; i++) replay.Recorded();
            replay.EndStep(false);
            replay.BeginStep(ram, state);
        }
        replay.BeginStep(ram, state);
        Record(150);
        ram[0x4D6] = 9;
        ram[0x492] = 0x40;
        ram[0x465] = 0x83;
        for (int i = 0; i < 120; i++) Record(1);
        Assert.Equal(61, replay.Length);
        ram[0x492] = 0x80;
        ram[0x465] = 5;
        Record(1);
        ram[0x465] = 0x85;
        Record(18000);
        ram[0x59] = 3;
        ram[0x569] = 9;
        replay.Goal(ram, null);
        Record(1);
        ram[0x4D6] = 2;
        ram[0x465] = 4; // Activity after the goal cannot start a new window.
        Record(64);
        ClassicFade.StartOut(ram);
        Assert.False(replay.PrepareCapture(ram));
        replay.EndStep(true);
        Assert.Equal(60 + 1 + 18000 + 1 + 64, replay.Length);
        Assert.Equal(2, replay.Owner);
        Assert.Equal(0, replay.Index);
        for (int i = 0; i < 70001; i++) replay.Advance();
        byte[] snapshot = new byte[GoalReplay.Size];
        replay.Save(snapshot);
        var restored = new ClassicStepState { Rules = new MatchRules(config) }.Replay;
        restored.Load(snapshot, false);
        Assert.Equal(17500, restored.Index);
        Assert.Equal(replay.Length, restored.Length);
        Assert.True(restored.Continue(ram, null));
    }

    [Fact]
    public void PausedStepsCannotTrimTheFlightOrAddPictures()
    {
        var state = new ClassicStepState { Rules = new MatchRules(new MatchConfig(replaySeconds: GoalReplay.LastShot)) };
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x59] = 2;
        var replay = state.Replay;
        for (int i = 0; i < 80; i++) replay.Recorded();
        state.Pause = 1;
        ram[0x465] = 5;
        replay.BeginStep(ram, state);
        replay.BeforeBallMovement(ram);
        Assert.False(replay.PrepareCapture(ram));
        replay.EndStep(false);
        Assert.Equal(80, replay.Length);

        state.Pause = 0;
        replay.BeginStep(ram, state);
        replay.BeforeBallMovement(ram);
        Assert.True(replay.PrepareCapture(ram));
        Assert.Equal(60, replay.Index);
    }

    [Fact]
    public void PrimeScorerDoesNotGiveItsBorrowedPadSkipRights()
    {
        var config = new MatchConfig(0, 0, botSpeed: BotSpeed.Prime, replaySeconds: GoalReplay.LastShot);
        var state = new ClassicStepState { Rules = MatchRules.ForNetplay(config), Humans = new HumanControl() };
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x59] = 2;
        ram[0x4D6] = 4;
        using var prime = PrimeControls.ForStep(state.Rules, ram, state.Humans);
        int pad = state.Humans.HumanOf(4);
        Assert.True(state.Humans.IsPrimePad(pad));
        state.Replay.BeginStep(ram, state);
        state.Replay.Goal(ram, state.Humans);
        Assert.Equal(0, state.Replay.Owner);
    }

    [Theory]
    [InlineData(12, 5)]
    [InlineData(90, 5)]
    [InlineData(90, 4)]
    public void LastKickIncludesAvailableLeadInEvenOnAFirstTouchOrRebound(int preceding, byte kick)
    {
        var state = new ClassicStepState { Rules = new MatchRules(new MatchConfig(replaySeconds: GoalReplay.LastShot)) };
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x59] = 2;
        ram[0x4D6] = 7;
        var replay = state.Replay;
        void Step(byte movement, byte flags = 0x80)
        {
            replay.BeginStep(ram, state);
            ram[0x465] = movement;
            ram[0x492] = flags;
            replay.BeforeBallMovement(ram);
            Assert.True(replay.PrepareCapture(ram));
            replay.Recorded();
            replay.EndStep(false);
        }

        Step(4);
        for (int i = 1; i < preceding; i++) Step(0x84);
        Step(kick);
        for (int i = 0; i < 80; i++) Step((byte)(kick | 0x80));
        Step(0x90, 0x40); // A deflection is not a new kick.
        replay.Goal(ram, null);
        replay.EndStep(true);
        Assert.Equal(0, replay.Index);
        Assert.Equal(Math.Min(60, preceding) + 1 + 80 + 1, replay.Length);
    }

    [SkippableTheory]
    [InlineData(20, 7)]
    [InlineData(30, 7)]
    [InlineData(60, 2)]
    public void LastShotRunsFromOneSecondBeforeTheKickToFieldFade(int fps, ushort seed)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(0, 0, halfSeconds: 600, simulationFps: fps, replaySeconds: GoalReplay.LastShot, replaySlowdown: 2);
        var match = MatchStarter.Start(config, rom, seed).Match(rom, MatchRules.ForNetplay(config));
        var pads = new byte[12];
        int kick = -1, scorer = -1, goal = -1, fade = -1;
        match.Facts = new();
        for (int step = 0; step < 10000 && !match.Replay.Playing; step++)
        {
            bool celebration = match.Ram[0x59] == 3;
            match.Step(pads);
            foreach (var fact in match.Facts)
            {
                if (goal < 0 && fact.Action is MatchAction.Shot or MatchAction.PassShot or MatchAction.Pass)
                    (kick, scorer) = (step, fact.Player);
                if (fact.Action == MatchAction.Goal)
                {
                    Assert.Equal(scorer, fact.Player);
                    goal = step;
                }
            }
            if (goal >= 0 && celebration && fade < 0 && (match.Ram[0x5B2] & 0x40) != 0) fade = step;
            if (step == goal + 1 && goal >= 0) match.LoadState(match.SaveState());
        }
        Assert.True(kick > fps && goal >= kick && fade > goal && match.Replay.Playing);
        int frames = MatchRate.FramesPerStep(fps);
        int expected = 60 + (fade - kick) * frames;
        Assert.Equal(expected, match.Replay.Length);
        var clone = new ClassicMatch(rom, match.SaveState()) { Rules = match.Rules, Teams = match.Teams };
        Assert.Equal(match.Replay.Length, clone.Replay.Length);
        Assert.Equal(match.Hash(), clone.Hash());
        for (int i = 0; i < expected * 2 / frames; i++)
        {
            Assert.Equal(i * frames / 2, match.Replay.Index);
            match.Step(pads);
            Assert.Empty(match.Facts);
        }
        match.Step(pads);
        Assert.False(match.Replay.Playing);
        Assert.Equal(1, match.Ram[0x59]);
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(6, 4)]
    [InlineData(5, 0)]
    [InlineData(5, 5)]
    public void InvalidTimingIsRejectedLocallyAndOnTheWire(int seconds, int slowdown)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MatchConfig(replaySeconds: seconds, replaySlowdown: slowdown));
        byte[] bytes = new MatchConfig().ToBytes();
        bytes[^7] = (byte)seconds;
        bytes[^6] = (byte)slowdown;
        Assert.Throws<FormatException>(() => MatchConfig.Read(bytes));
    }

    [Theory]
    [InlineData(false, 0x80)]
    [InlineData(false, 0x10)]
    [InlineData(true, 0x80)]
    [InlineData(true, 0x10)]
    public void OnlyScoringPadCanSkipAfterARelease(bool extended, byte button)
    {
        var replay = new GoalReplay();
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x4D6] = 9;
        ram[0x569] = 9;
        var humans = extended ? new HumanControl() : null;
        humans?.SetObject(12, 9);
        byte[] pads = new byte[extended ? 12 : 4];
        int scorer = extended ? 11 : 1;
        void Poll()
        {
            if (humans != null) HumanWindow.Poll(humans, pads);
            else ClassicPadPoll.Poll(ram, pads);
        }
        pads[scorer] = button;
        Poll();
        for (int i = 0; i < 50; i++) replay.Recorded();
        replay.Goal(ram, humans);
        replay.EndStep(true);
        Assert.Equal(50, replay.Length);
        Assert.Equal(scorer + 1, replay.Owner);
        ram[0x4D6] = 0; // scoreboard animation reuses the object number
        pads[0] = 0x90;
        Poll();
        Assert.True(replay.Continue(ram, humans));
        pads[scorer] = 0x60; // B + Select
        Poll();
        Assert.True(replay.Continue(ram, humans));
        pads[scorer] = button;
        Poll();
        Assert.False(replay.Continue(ram, humans));
    }

    [SkippableFact]
    public void DisabledRuleGoesFromBoardToKickoffWithoutRecording()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(0, 0, halfSeconds: 600, goalReplays: false);
        var match = MatchStarter.Start(config, rom, 7).Match(rom, new MatchRules(config));
        var pads = new byte[12];
        int board = 0;
        for (int step = 0; step < 10000; step++)
        {
            match.Step(pads);
            Assert.False(match.Replay.Active);
            if (match.Ram[0x59] == 5) board++;
            else if (board != 0)
            {
                Assert.Equal(0, match.Ram[0x59]);
                match.Step(pads);
                Assert.Equal(1, match.Ram[0x59]);
                return;
            }
        }
        Assert.Fail("Did not leave the goal scoreboard.");
    }

    [SkippableTheory]
    [InlineData(20, 7, 300)]
    [InlineData(30, 7, 300)]
    [InlineData(60, 7, 186)]
    [InlineData(60, 2, 300)]
    [InlineData(20, 7, 120, 2, 1)]
    [InlineData(30, 7, 180, 3, 3)]
    [InlineData(60, 7, 186, 4, 2)]
    public void RealGoalReplaysOnceWithLiveMusicAndRestorableClock(int fps, ushort seed, int expectedFrames, int seconds = 5, int slowdown = 4)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(0, 0, halfSeconds: 600, simulationFps: fps, replaySeconds: seconds, replaySlowdown: slowdown);
        var match = MatchStarter.Start(config, rom, seed).Match(rom, MatchRules.ForNetplay(config));
        var pads = new byte[12];
        int goals = 0, board = 0, goalMusic = 0;
        match.Facts = new();
        match.Apu.Requested = (sound, music) => { if (music && sound == 12) goalMusic++; };
        for (int step = 0; step < 10000 && !match.Replay.Playing; step++)
        {
            match.Step(pads);
            goals += match.Facts.Count(f => f.Action == MatchAction.Goal);
            if (match.Ram[0x59] == 5) board++;
        }
        Assert.Equal(1, goals);
        Assert.True(board > 0 && goalMusic > 0 && match.Replay.Playing);
        Assert.Equal(0, match.Replay.Owner);
        Assert.Equal(expectedFrames, match.Replay.Length);
        var score = match.Ram[0x52E..0x530].ToArray();
        var time = match.Ram[0x5BF..0x5C2].ToArray();
        var random = match.Ram[0x45..0x47].ToArray();
        int start = match.Replay.Index;
        Array.Fill(pads, (byte)0x90);
        for (int i = 0; i < expectedFrames * slowdown / (60 / fps); i++)
        {
            Assert.True(match.Replay.Playing);
            Assert.Equal((start + i * (60 / fps) / slowdown) % 300, match.Replay.Index);
            byte[]? checkpoint = i == fps ? match.SaveState() : null;
            match.Step(pads);
            if (checkpoint != null)
            {
                ulong hash = match.Hash();
                match.LoadState(checkpoint);
                match.Step(pads);
                Assert.Equal(hash, match.Hash());
            }
            Assert.Empty(match.Facts);
            Assert.True(score.AsSpan().SequenceEqual(match.Ram[0x52E..0x530]));
            Assert.True(time.AsSpan().SequenceEqual(match.Ram[0x5BF..0x5C2]));
            Assert.True(random.AsSpan().SequenceEqual(match.Ram[0x45..0x47]));
            Assert.Equal(12, match.Ram[0x700]);
        }
        if (slowdown == 4) Assert.True(goalMusic > 1);
        match.Step(pads);
        Assert.False(match.Replay.Playing);
        Assert.Equal(1, match.Ram[0x59]);
        Assert.Equal(match.Ram[0x55A], match.Ram[0x700]);
        Assert.Equal(0, match.Replay.Length);
    }

    [SkippableTheory]
    [InlineData(0, 0x80, 5)]
    [InlineData(3, 0x10, 5)]
    [InlineData(3, 0x80, GoalReplay.LastShot)]
    public void LocalCpuSpectatorCanSkipEachGoalPhaseWithAFreshPress(int pad, byte button, int seconds)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(0, 0, halfSeconds: 600, replaySeconds: seconds);
        var match = MatchStarter.Start(config, rom, 7).Match(rom, new MatchRules(config));
        var pads = new byte[12];
        for (int i = 0; i < 10000 && !(match.Ram[0x59] == 3 && (match.Ram[0x5C] & 2) != 0); i++)
            match.Step(pads);
        Assert.Equal(3, match.Ram[0x59]);
        var score = match.Ram[0x52E..0x530].ToArray();
        int atGoal = match.Replay.Length;
        pads[pad] = button;
        match.Step(pads);
        Assert.Equal(0xFF, match.Ram[0x5E2]);
        for (int i = 0; i < 80 && !(match.Ram[0x59] == 5 && match.Ram[0x5E2] >= 3); i++)
            match.Step(pads);
        Assert.Equal(5, match.Ram[0x59]);
        Assert.InRange(match.Ram[0x5E2], 3, 4);
        pads[pad] = 0;
        match.Step(pads);
        pads[pad] = button;
        for (int i = 0; i < 80 && !match.Replay.Playing; i++) match.Step(pads);
        Assert.True(match.Replay.Playing);
        Assert.Equal(atGoal, match.Replay.Length);
        match.Step(pads);
        Assert.True(match.Replay.Playing);
        pads[pad] = 0;
        match.Step(pads);
        pads[pad] = button;
        match.Step(pads);
        Assert.False(match.Replay.Playing);
        Assert.Equal(1, match.Ram[0x59]);
        Assert.Equal(score, match.Ram[0x52E..0x530].ToArray());
    }
}
