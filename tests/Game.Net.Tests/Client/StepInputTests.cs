using Kunio.Game.Core.Flow;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Client.Timing;
using Kunio.Game.Net.Messages;
using Kunio.Game.Net.Tests.Server;

namespace Kunio.Game.Net.Tests.Client;

public sealed class StepInputTests
{
    private static MatchClient Client(ServerCoreTests.FakeMatch game, int fps = 20, int human = 1)
    {
        game.Frames = MatchRate.FramesPerStep(fps);
        var start = new Start(new MatchConfig(1, 1, simulationFps: fps), new Series(1), 1, game.Hash(), 0);
        return new MatchClient(game, start, human, new ClientTiming(), 0, _ => { });
    }

    [Theory]
    [InlineData(20)]
    [InlineData(30)]
    [InlineData(60)]
    public void TapHoldAndAlternatingDirectionsAreReadPerStep(int fps)
    {
        var game = new ServerCoreTests.FakeMatch();
        var client = Client(game, fps);
        byte tap = 0;
        var samples = new List<int>();
        byte Read(int step)
        {
            samples.Add(step);
            byte pad = (byte)(tap | (step < 2 ? 1 : step % 2 == 0 ? 2 : 1));
            tap = 0;
            return pad;
        }
        client.Tick(0, Read);
        tap = 0x80;
        client.Tick(1, Read);
        Assert.Equal(0x80, tap); // no new step
        client.Tick(3000 / fps, Read);
        Assert.Equal(new[] { 0, 1, 2, 3 }, samples);
        Assert.Equal(new byte[] { 1, 0x81, 2, 1 }, game.Inputs.Select(p => p[0]));

        int window = client.Session.Window;
        for (int step = 4; step < window; step++) client.Tick(step * 1000 / fps + 1, Read);
        tap = 0x40;
        long stalled = window * 1000 / fps + 1;
        client.Tick(stalled, Read);
        client.Tick(stalled, Read);
        Assert.Equal(1, client.HeldSteps);
        Assert.Equal(0x40, tap);
        client.Session.OnConfirmed(0, new ConfirmedStep(game.Inputs[0]));
        client.Tick(stalled, Read);
        Assert.Equal(0x42, game.Inputs[window][0]);
        Assert.Equal(window + 1, samples.Count);
    }

    [Fact]
    public void NoDeviceReadWhenWatchingOrWhileWaitingForTheBreakCommand()
    {
        var spectator = Client(new ServerCoreTests.FakeMatch(), human: 0);
        spectator.Tick(150, _ => throw new InvalidOperationException("Spectator read a pad"));
        Assert.True(spectator.Session.Present > 0);

        var game = new ServerCoreTests.FakeMatch { BreakAfter = 1 };
        var player = Client(game);
        player.Tick(0, _ => 1);
        Assert.True(player.Session.InHeldBreak);
        player.Tick(250, _ => throw new InvalidOperationException("Held break read a pad"));
        Assert.Single(game.Inputs);
    }
}
