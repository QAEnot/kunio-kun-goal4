using Kunio.Game.Core;
using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Simulation;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Net.Tests.Server;

public sealed class RefereeHostTests
{
    private sealed class Result : IMatchObserver, IMatchResultSource
    {
        public readonly byte[] Bytes = Enumerable.Range(0, 9000).Select(i => (byte)i).ToArray();
        private bool _finished;
        public void Record(ReadOnlySpan<byte> ram, HumanControl? humans, IReadOnlyList<MatchFact> facts) { }
        public void End(bool finished) => _finished = finished;
        public byte[] ExportResult() => _finished ? Bytes : [];
    }

    [SkippableFact]
    public void PlayersAndSpectatorReceiveOneOrderedReportAfterFullTime()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var observer = new Result();
        var room = new ServerCoreTests.Room(factory: (config, seed) => ClassicNetMatch.Create(rom, config, seed),
            setup: o => o.Referee = (_, _, _) => observer);
        var (a, b) = room.Started();
        var spectator = room.Join("spectator", HelloRole.Watch);
        var match = Assert.IsType<ClassicNetMatch>(room.Core.Match);
        Assert.Empty(a.Got<ReportChunk>());
        var ram = match.SaveState();
        ram[0x58] = 2;
        ram[0x59] = 1;
        match.LoadState(ram);
        room.Pump(1000);
        foreach (var client in new[] { a, b, spectator })
        {
            var receiver = new ReportReceiver();
            var chunks = client.Got<ReportChunk>().ToArray();
            Assert.Equal(3, chunks.Length);
            Assert.Null(receiver.Receive(chunks[1]));
            Assert.Equal(observer.Bytes, Assert.Single(chunks.Select(receiver.Receive).OfType<byte[]>()));
            Assert.Null(receiver.Receive(chunks[2]));
        }
    }

    private sealed class Failing : IMatchObserver
    {
        public int Steps, Ended;
        public void Record(ReadOnlySpan<byte> ram, HumanControl? humans, IReadOnlyList<MatchFact> facts)
        {
            Steps++;
            throw new IOException("disk unavailable");
        }
        public void End(bool finished) => Ended++;
    }

    [SkippableTheory]
    [InlineData(MatchMode.Minibattle, 1)]
    [InlineData(MatchMode.PenaltyTraining, 0)]
    [InlineData(MatchMode.PenaltyTournament, 1)]
    public void NoTrainingAndExportFailureCannotStopTheServer(MatchMode mode, int expected)
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        var observer = new Failing();
        int opened = 0;
        var room = new ServerCoreTests.Room(factory: (config, seed) => ClassicNetMatch.Create(rom, config, seed),
            setup: o =>
            {
                o.Config = new MatchConfig(humans0: 0, humans1: 0, mode: mode);
                o.Referee = (_, _, _) => { opened++; return observer; };
            });
        room.Started();
        room.Pump(1000);
        Assert.True(room.Core.NextStep > 5);
        Assert.Equal(expected, opened);
        Assert.Equal(expected, observer.Steps);
        Assert.Equal(expected, observer.Ended);
        Assert.Null(Assert.IsType<ClassicNetMatch>(room.Core.Match).Match.Facts);
    }
}
