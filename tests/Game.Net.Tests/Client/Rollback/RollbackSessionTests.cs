using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client.Rollback;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Net.Tests.Client.Rollback;

/// <summary>E5.g: the client rollback of NETPLAY.md §7.2 without a transport: confirmations are handed to the session late and out of
/// order, and the result is compared with an offline run on the true inputs.</summary>
public sealed class RollbackSessionTests
{
    /// <summary>A match without the ROM whose state is a hash of every input and command (order matters).</summary>
    private sealed class FakeMatch : INetMatch
    {
        private ulong _state = 0xCBF29CE484222325UL;
        public int Steps;
        public int Frames => 3;
        public bool Over => false;
        public int Winner => -1;
        public bool HeldBreak => false;
        public bool Changeable => true;
        public string Check(Command command) => "";
        public void Apply(Command command)
        {
            Mix((byte)(0x80 | (byte)command.Id));
            foreach (byte b in command.Args) Mix(b);
        }

        public void Step(ReadOnlySpan<byte> inputs)
        {
            Assert.Equal(12, inputs.Length);
            foreach (byte b in inputs) Mix(b);
            Steps++;
        }

        private void Mix(byte b)
        {
            _state ^= b;
            _state *= 0x100000001B3UL;
        }

        public ulong Hash() => _state;
        public byte[] SaveState() => BitConverter.GetBytes(_state).Concat(BitConverter.GetBytes(Steps)).ToArray();
        public void LoadState(ReadOnlySpan<byte> state)
        {
            _state = BitConverter.ToUInt64(state[..8]);
            Steps = BitConverter.ToInt32(state[8..]);
        }
    }

    private static byte[] Inputs(params (int Human, byte Pad)[] pads)
    {
        var inputs = new byte[12];
        foreach ((int h, byte p) in pads) inputs[h - 1] = p;
        return inputs;
    }

    /// <summary>
    /// Plays <paramref name="steps"/> steps: the session is human 1; the truth (what the server confirms) has human 1's own pads except
    /// where <paramref name="replaced"/> (a late input the server predicted), human 2 random, sometimes a command. Confirmation of step j
    /// is handed over at tick j + lag (0..<paramref name="maxLag"/>), as single steps or as Confirmed messages of up to 8.
    /// Returns the session and the truth's hash after every step.
    /// </summary>
    private static (RollbackSession Session, List<ulong> Truth, List<ulong> Confirmed) Play(Func<INetMatch> create, int steps, int maxLag,
        int delay, int seed, bool commands, Func<int, bool>? replaced = null)
    {
        var random = new Random(seed);
        byte Own(int step) => (byte)(step * 37 + 11);
        var truth = new List<ConfirmedStep>();
        for (int j = 0; j < steps; j++)
        {
            byte own = replaced != null && replaced(j) && j > 0 ? truth[j - 1].Inputs[0] : Own(j);
            byte other = random.Next(4) == 0 ? (byte)random.Next(256) : j > 0 ? truth[j - 1].Inputs[1] : (byte)0;
            Command[] cmds = commands && random.Next(25) == 0 ? new[] { MatchCommands.SwapPositions(random.Next(2), 0, 1) } : Array.Empty<Command>();
            truth.Add(new ConfirmedStep(Inputs((1, own), (2, other)), cmds));
        }

        INetMatch offline = create();
        var truthHashes = new List<ulong>();
        foreach (ConfirmedStep c in truth)
        {
            foreach (Command command in c.Commands) offline.Apply(command);
            offline.Step(c.Inputs);
            truthHashes.Add(offline.Hash());
        }

        var session = new RollbackSession(create(), 1, delay);
        var confirmedHashes = new List<ulong>();
        session.StepConfirmed += (step, hash) =>
        {
            Assert.Equal(confirmedHashes.Count, step);
            confirmedHashes.Add(hash);
        };
        var due = new SortedDictionary<int, List<int>>();
        for (int j = 0; j < steps; j++)
        {
            int at = j + random.Next(maxLag + 1);
            if (!due.TryGetValue(at, out List<int>? list)) due[at] = list = new List<int>();
            list.Add(j);
        }

        for (int tick = 0; session.ConfirmedSteps < steps; tick++)
        {
            Assert.True(tick < steps * 3, "the session made no progress");
            if (due.TryGetValue(tick, out List<int>? arriving))
            {
                foreach (int j in arriving.OrderBy(_ => random.Next()))
                {
                    if (random.Next(2) == 0) session.OnConfirmed(j, truth[j]);
                    else
                    {
                        int first = Math.Max(0, j - 7);
                        session.OnConfirmed(new Confirmed(first, truth.GetRange(first, j - first + 1)));
                    }
                }
            }

            if (session.Present < steps)
            {
                session.AddLocalInput(Own(session.Present + delay));
                session.TryAdvance();
            }
        }

        Assert.Equal(steps, session.Present);
        return (session, truthHashes, confirmedHashes);
    }

    [Fact]
    public void NoMispredictionNoRollback()
    {
        var session = new RollbackSession(new FakeMatch(), 1);
        byte[] constant = Inputs((1, 5), (2, 0x11));
        session.OnConfirmed(0, new ConfirmedStep(constant));
        for (int tick = 0; tick < 200; tick++)
        {
            session.AddLocalInput(5);
            Assert.True(session.TryAdvance());
            if (tick >= 3) session.OnConfirmed(tick - 3, new ConfirmedStep(constant));          // three steps late, as predicted
        }

        Assert.Equal(0, session.Rollbacks);
        Assert.Equal(197, session.ConfirmedSteps);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(0, 3)]
    public void CorrectionsRollBackAndEndAtTheTruth(int delay, int seed)
    {
        (RollbackSession session, List<ulong> truth, List<ulong> confirmed) = Play(() => new FakeMatch(), 3000, 4, delay, seed, true,
            j => j % 50 == 7);
        Assert.Equal(truth, confirmed);                                                         // every confirmed state is the truth's
        Assert.Equal(truth[^1], session.Match.Hash());
        Assert.True(session.Rollbacks > 100, $"{session.Rollbacks} rollbacks");
        Assert.InRange(session.ResimulatedSteps, session.Rollbacks, session.Rollbacks * (4 + delay));
    }

    [Fact]
    public void LiveSampleIsConsumedOnlyByAnAvailableLocalSlot()
    {
        var session = new RollbackSession(new FakeMatch(), 1, delay: 1, window: 2);
        var sampled = new List<int>();
        byte Read(int step) { sampled.Add(step); return 0x80; }
        Assert.True(session.TryAdvance(Read));                 // slot 1
        session.SetDelay(0);
        Assert.True(session.TryAdvance(Read));                 // slot 1 already filled
        Assert.False(session.TryAdvance(Read));                // window full
        Assert.False(session.TryAdvance(Read));
        session.OnConfirmed(0, new ConfirmedStep(Inputs((2, 1))));
        Assert.True(session.ResimulatedSteps > 0);
        Assert.True(session.TryAdvance(Read));                 // slot 2
        session.OnConfirmed(3, new ConfirmedStep(Inputs((2, 1))));
        Assert.True(session.TryAdvance(Read));                 // slot 3 already confirmed
        Assert.True(new RollbackSession(new FakeMatch(), 0).TryAdvance(Read));
        Assert.Equal(new[] { 1, 2 }, sampled);
    }

    [Fact]
    public void HoldsWhenWindowFull()
    {
        var session = new RollbackSession(new FakeMatch(), 1, delay: 1);
        for (int i = 0; i < 5; i++)
        {
            session.AddLocalInput(1);
            Assert.True(session.TryAdvance());                                                 // W + d = 5
        }

        session.AddLocalInput(1);
        Assert.False(session.TryAdvance());
        Assert.Equal(5, session.Present);
        session.OnConfirmed(0, new ConfirmedStep(Inputs((1, 0))));                              // d = 1: step 0 had no own input yet
        Assert.Equal(1, session.ConfirmedSteps);
        Assert.True(session.TryAdvance());
        Assert.False(session.TryAdvance());

        session.OnConfirmed(new Confirmed(1, Enumerable.Range(1, 8).Select(_ => new ConfirmedStep(Inputs((1, 1)))).ToArray()));
        Assert.Equal(6, session.ConfirmedSteps);                                                // steps 6-8 are known, not yet run
        for (int i = 0; i < 3 + 5; i++) Assert.True(session.TryAdvance());
        Assert.False(session.TryAdvance());
        Assert.Equal(14, session.Present);
    }

    [Fact]
    public void CommandsAreAppliedAndNeverPredicted()
    {
        var session = new RollbackSession(new FakeMatch(), 1);
        var truth = new FakeMatch();
        for (int i = 0; i < 3; i++)
        {
            session.AddLocalInput(0);
            session.TryAdvance();
        }

        Command swap = MatchCommands.SwapPositions(1, 2, 3);
        session.OnConfirmed(new Confirmed(0, new[] { new ConfirmedStep(new byte[12]), new ConfirmedStep(new byte[12], new[] { swap }) }));
        Assert.Equal(1, session.Rollbacks);
        Assert.Equal(2, session.ResimulatedSteps);                                              // steps 1 and 2 again
        truth.Step(new byte[12]);
        truth.Apply(swap);
        truth.Step(new byte[12]);
        truth.Step(new byte[12]);
        Assert.Equal(truth.Hash(), session.Match.Hash());
        Assert.Equal(2, session.ConfirmedSteps);
    }

    [Fact]
    public void EarlierCorrectionReplaysLateCommandsInOrder()
    {
        var session = new RollbackSession(new FakeMatch(), 0);
        for (int step = 0; step < 3; step++) Assert.True(session.TryAdvance());
        var swap = MatchCommands.SwapPositions(1, 2, 3);
        byte[] first = Inputs((1, 0x40)), second = Inputs((2, 3)), third = Inputs((3, 5));
        session.OnConfirmed(1, new ConfirmedStep(second, [swap]));
        session.OnConfirmed(0, new ConfirmedStep(first));
        session.OnConfirmed(2, new ConfirmedStep(third));

        var truth = new FakeMatch();
        truth.Step(first);
        truth.Apply(swap);
        truth.Step(second);
        truth.Step(third);
        Assert.Equal(3, session.ConfirmedSteps);
        Assert.Equal(3, session.Rollbacks);
        Assert.Equal(truth.Hash(), session.Match.Hash());
    }

    [Fact]
    public void OwnInputRepeatsTheUnconfirmedOnes()
    {
        var session = new RollbackSession(new FakeMatch(), 3, delay: 1);
        Assert.Null(session.OwnInput());
        for (int i = 0; i < 4; i++)
        {
            session.AddLocalInput((byte)(10 + i));                                             // steps 1..4
            session.TryAdvance();
        }

        Input input = session.OwnInput()!;
        Assert.Equal((3, 0, -1), ((int)input.HumanNumber, input.FirstStep, input.LastConfirmedSeen));
        Assert.Equal(new byte[] { 0, 10, 11, 12, 13 }, input.Pads.ToArray());                   // step 0: no own input (0)
        session.OnConfirmed(new Confirmed(0, new[] { new ConfirmedStep(new byte[12]), new ConfirmedStep(Inputs((3, 10))) }));
        input = session.OwnInput()!;
        Assert.Equal((2, 1), (input.FirstStep, input.LastConfirmedSeen));
        Assert.Equal(new byte[] { 11, 12, 13 }, input.Pads.ToArray());
        Assert.Null(new RollbackSession(new FakeMatch(), 0).OwnInput());                       // a spectator
    }

    [Fact]
    public void ServerHashMismatchIsReported()
    {
        var session = new RollbackSession(new FakeMatch(), 1);
        var desyncs = new List<(int, ulong, ulong)>();
        session.Desync += (s, local, server) => desyncs.Add((s, local, server));
        var reference = new FakeMatch();
        var steps = new List<ConfirmedStep>();
        for (int j = 0; j < 40; j++)
        {
            steps.Add(new ConfirmedStep(Inputs((2, (byte)j))));
            reference.Step(steps[j].Inputs);
            session.AddLocalInput(0);
            session.TryAdvance();
            int first = Math.Max(0, j - 7);
            StepHash? hash = j == 19 ? new StepHash(19, reference.Hash()) : j == 39 ? new StepHash(39, 12345) : null;
            session.OnConfirmed(new Confirmed(first, steps.GetRange(first, j - first + 1), hash));
        }

        Assert.Equal(40, session.ConfirmedSteps);
        (int step, ulong local, ulong server) = Assert.Single(desyncs);
        Assert.Equal((39, reference.Hash(), 12345UL), (step, local, server));
    }

    /// <summary>The real match: 2000 steps of random inputs, confirmations late by 0-4 steps, some own inputs replaced by the server's
    /// prediction; every confirmed state and the end equal an offline run with the true inputs.</summary>
    [SkippableFact]
    public void CorrectionRollsBackAndMatchesTruth()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var config = new MatchConfig(humans0: 1, humans1: 1, team0: 3, team1: 5);
        (RollbackSession session, List<ulong> truth, List<ulong> confirmed) = Play(() => ClassicNetMatch.Create(rom, config, 0x1234), 2000, 4, 0,
            7, false, j => j % 97 == 13);
        Assert.Equal(truth, confirmed);
        Assert.True(truth.Distinct().Count() > 1900, $"{truth.Distinct().Count()} distinct states");          // the match really moves
        Assert.True(session.ResimulatedSteps > 300, $"{session.ResimulatedSteps} re-simulated, {session.Rollbacks} rollbacks");
        Assert.Equal(truth[^1], session.Match.Hash());
        Assert.True(session.Rollbacks > 100, $"{session.Rollbacks} rollbacks");
    }
}
