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
    public void RealGoalReplaysOnceWithLiveMusicAndRestorableClock(int fps, ushort seed, int expectedFrames)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(0, 0, halfSeconds: 600, simulationFps: fps);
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
        for (int i = 0; i < expectedFrames * 4 / (60 / fps); i++)
        {
            Assert.True(match.Replay.Playing);
            Assert.Equal((start + i * (60 / fps) / 4) % 300, match.Replay.Index);
            byte[]? checkpoint = i == 7 * fps ? match.SaveState() : null;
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
        Assert.True(goalMusic > 1);
        match.Step(pads);
        Assert.False(match.Replay.Playing);
        Assert.Equal(1, match.Ram[0x59]);
        Assert.Equal(match.Ram[0x55A], match.Ram[0x700]);
        Assert.Equal(0, match.Replay.Length);
    }

    [SkippableTheory]
    [InlineData(0, 0x80)]
    [InlineData(3, 0x10)]
    public void LocalCpuSpectatorCanSkipEachGoalPhaseWithAFreshPress(int pad, byte button)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
        var config = new MatchConfig(0, 0, halfSeconds: 600);
        var match = MatchStarter.Start(config, rom, 7).Match(rom, new MatchRules(config));
        var pads = new byte[12];
        for (int i = 0; i < 10000 && !(match.Ram[0x59] == 3 && (match.Ram[0x5C] & 2) != 0); i++)
            match.Step(pads);
        Assert.Equal(3, match.Ram[0x59]);
        var score = match.Ram[0x52E..0x530].ToArray();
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
