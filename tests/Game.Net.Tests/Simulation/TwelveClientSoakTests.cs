using System.Diagnostics;
using System.Runtime.CompilerServices;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Server;
using Kunio.Game.Net.Simulation;
using Kunio.Game.Net.Transport;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;
using static Kunio.Game.Net.Tests.Simulation.NetplaySimulationTests;

namespace Kunio.Game.Net.Tests.Simulation;

/// <summary>One persistent room with twelve real match clients. Set KUNIO_TWELVE_SOAK
/// to the number of matches per rate. Only the last match goes beyond half time.</summary>
public sealed class TwelveClientSoakTests(ITestOutputHelper output)
{
    private readonly record struct Sample(int FirstHalf, TimeSpan Elapsed, int Steps, int Hashes,
        int Rollbacks, int Held, long LiveBytes);

    [SkippableTheory]
    [InlineData(20)]
    [InlineData(30)]
    public void RepeatedRematchesReleaseThePreviousSessions(int fps)
    {
        string? count = Environment.GetEnvironmentVariable("KUNIO_TWELVE_SOAK");
        Skip.If(string.IsNullOrEmpty(count), "Set KUNIO_TWELVE_SOAK to a match count (2..20).");
        Assert.True(int.TryParse(count, out int matches));
        Assert.InRange(matches, 2, 20);
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var config = new MatchConfig(0, 0, simulationFps: fps, halfSeconds: MatchConfig.MinHalfSeconds,
            overtime: false, penalties: false);
        var run = new Run(new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr), config);
        using var server = run.Core;
        var peers = StartMatch(run, 12, 0, _ => new LinkConditions(50, 10));
        byte[] opening = server.Lobby.Config.ToBytes();
        long start = run.Network.Now;
        // Keep the measurements fixed-size. Defer xUnit's captured strings
        // until after the last heap sample.
        var samples = new Sample[matches];
        for (int round = 1; round <= matches; round++)
        {
            Assert.Equal(0, server.NextStep);
            Assert.Equal(0, server.Lobby.Series.Games);
            Assert.Equal(opening, server.Lobby.Config.ToBytes());
            foreach (Peer peer in peers)
            {
                Assert.Equal(peer.Number, peer.Match!.Session.Human);
                Assert.Equal(peer.Handshake.PlayerId, server.Lobby.HolderOf(peer.Number));
                Assert.Equal(fps, peer.Start!.Config.SimulationFps);
                // A step-indexed pad source must start over at step zero.
                peer.PadSource = new Pads(31 * peer.Number + 5).At;
            }

            var watch = Stopwatch.StartNew();
            Play(run, untilBreak: true);
            watch.Stop();
            int firstHalf = server.NextStep;
            // ClassicMatchClock reloads 19 on both rates. Each displayed
            // second still takes twenty field steps at the faster rate.
            Assert.True(firstHalf >= 20 * config.HalfSeconds);
            if (round == matches)
            {
                foreach (Peer captain in peers.Take(2))
                    captain.Send(new CommandRequest(MatchCommands.EndBreak(server.Lobby.Config)));
                Play(run, untilBreak: false);
                Assert.Equal(LobbyPhase.Result, server.Lobby.Phase);
                Assert.Equal(1, server.Lobby.Series.Games);
                Assert.True(server.NextStep > firstHalf);
            }

            // No new steps during the break or after the final whistle.
            int held = peers.Sum(p => p.Match!.HeldSteps);
            run.Pump(500);
            int n = server.NextStep;
            Assert.Equal(n / ServerCore.HashInterval, run.ServerHashes.Count);
            foreach (Peer peer in peers)
            {
                Assert.Null(peer.Left);
                Assert.Equal(0, peer.Desyncs);
                Assert.Equal(0, peer.Match!.Session.Resyncs);
                Assert.Equal(n, peer.Match!.Session.ConfirmedSteps);
                Assert.Equal(run.ServerHashes, peer.Hashes);
            }
            int comparisons = peers.Sum(p => p.Hashes.Count);
            int rollbacks = peers.Sum(p => p.Match!.Session.Rollbacks);
            long retained = 0;
            if (round < matches)
            {
                var old = Rematch(run, peers);
                retained = GC.GetTotalMemory(forceFullCollection: true);
                Assert.All(old, reference => Assert.False(reference.IsAlive));
            }
            samples[round - 1] = new(firstHalf, watch.Elapsed, n, comparisons, rollbacks, held, retained);
        }
        int checks = samples.Sum(s => s.Hashes);
        Assert.Equal(12 * samples.Sum(s => s.Steps / ServerCore.HashInterval), checks);
        output.WriteLine("round  first-half steps  us/step  total steps  checks  rollbacks  held  live bytes after restart");
        for (int i = 0; i < samples.Length; i++)
        {
            Sample s = samples[i];
            output.WriteLine($"{i + 1,5} {s.FirstHalf,17} {s.Elapsed.TotalMicroseconds / s.FirstHalf,8:F1} " +
                $"{s.Steps,12} {s.Hashes,7} {s.Rollbacks,10} {s.Held,5} {(s.LiveBytes == 0 ? "-" : s.LiveBytes.ToString()),10}");
        }
        output.WriteLine($"{fps} Hz total {matches} matches, {samples.Sum(s => s.Steps)} server steps, " +
            $"{checks} hash comparisons, {samples.Sum(s => s.Rollbacks)} rollbacks, " +
            $"{run.Network.Now - start} virtual ms, {server.LateInputs} late inputs");
    }

    // Tick the server every virtual ms and each client at 60 Hz with staggered phases.
    private static void Play(Run run, bool untilBreak)
    {
        long deadline = run.Network.Now + 600_000;
        while (run.Core.Match != null && !(untilBreak && run.Core.Lobby.BreakOpen))
        {
            run.Network.Advance(1);
            long now = run.Network.Now;
            if (now >= deadline) Assert.Fail($"No progress past step {run.Core.NextStep}, waiting for break={untilBreak}");
            run.Core.Tick();
            foreach (Peer peer in run.Peers)
            {
                if ((now * 60 + peer.Number * 83) % 1000 >= 60) continue;
                peer.Transport.Poll();
                peer.Tick();
            }
        }
        Assert.Equal(untilBreak, run.Core.Lobby.BreakOpen);
    }

    // Only weak references to the retired objects leave this stack frame.
    // Clear per-match diagnostics, preserving the room, connections and clocks.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> Rematch(Run run, List<Peer> peers)
    {
        run.Edit(peers[0], MenuEditKind.ReturnToTeams, (byte)ReturnAction.Rematch);
        Assert.True(run.Core.Lobby.State.RematchRequested);
        var old = new List<WeakReference> { new(run.Core.Match!) };
        foreach (Peer peer in peers)
        {
            old.Add(new WeakReference(peer.Match!));
            old.Add(new WeakReference(peer.Match!.Session));
            peer.Start = null;
            peer.Match = null;
            peer.Hashes.Clear();
            peer.Log.Clear();
        }
        run.ServerHashes.Clear();
        run.Log.Clear();
        run.Edit(peers[1], MenuEditKind.ReturnToTeams, (byte)ReturnAction.Accept);
        Assert.False(run.Core.Lobby.State.RematchRequested);
        Assert.NotNull(run.Core.Match);
        return old;
    }
}
