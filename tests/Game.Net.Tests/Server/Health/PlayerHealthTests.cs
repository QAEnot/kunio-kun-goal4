using Kunio.Game.Net.Server.Health;

namespace Kunio.Game.Net.Tests.Server.Health;

/// <summary>E5.p: the health states of NETPLAY.md §10 (developer 2026-12-09).</summary>
public sealed class PlayerHealthTests
{
    [Fact]
    public void StalledAfterOneSecondAndBack()
    {
        var h = new PlayerHealth(1000);
        Assert.Equal(HealthState.Active, h.Update(1500, true, true));                     // the start counts as progress
        h.OnPacket(1900);
        Assert.Equal(HealthState.Active, h.Update(1999, true, true));
        Assert.Equal(HealthState.Stalled, h.Update(2000, true, true));
        h.OnPacket(2100);
        h.OnClientStep(2100, 5);                                                        // the client's step moves again
        Assert.Equal(HealthState.Active, h.Update(2100, true, true));
        h.OnPacket(2200);
        h.OnClientStep(2200, 5);                                                        // the same step: no progress
        Assert.Equal(HealthState.Stalled, h.Update(3100, true, true));
        h.OnPacket(3200);
        h.OnInput(3200, 9, 0);
        Assert.Equal(HealthState.Active, h.Update(3200, true, true));
    }

    [Fact]
    public void NothingStallsInAHeldBreak()
    {
        var h = new PlayerHealth(0);
        for (long t = 250; t <= 30_000; t += 250)
        {
            h.OnPacket(t);
            Assert.Equal(HealthState.Active, h.Update(t, false, false));
        }

        Assert.Equal(HealthState.Active, h.Update(30_500, true, true));
        Assert.Equal(HealthState.Stalled, h.Update(31_000, true, true));
    }

    [Fact]
    public void AwayAfterSixtySecondsOfPlayOnly()
    {
        var h = new PlayerHealth(0);
        long t = 0;
        void Run(long ms, bool inPlay)
        {
            for (long end = t + ms; t < end;)
            {
                t += 50;
                h.OnPacket(t);
                h.OnInput(t, (int)(t / 50), 0);
                h.Update(t, true, inPlay);
            }
        }

        Run(40_000, true);
        Run(120_000, false);                                                            // a pause does not count
        Assert.Equal(HealthState.Active, h.State);
        Run(19_950, true);
        Assert.Equal(HealthState.Active, h.State);
        Run(100, true);
        Assert.Equal(HealthState.Away, h.State);
        t += 50;
        h.OnPacket(t);
        h.OnInput(t, (int)(t / 50), 0x10);                                              // a button
        Assert.Equal(HealthState.Active, h.Update(t, true, true));

        h.RequestAway();                                                                // the player says so
        Assert.Equal(HealthState.Away, h.Update(t, true, true));
        t += 50;
        h.OnPacket(t);
        h.OnInput(t, (int)(t / 50), 0);
        Assert.Equal(HealthState.Active, h.Update(t, true, true));
    }

    [Fact]
    public void DisconnectedAfterFiveSeconds()
    {
        var h = new PlayerHealth(0);
        h.OnPacket(1000);
        Assert.Equal(HealthState.Stalled, h.Update(5999, true, true));
        Assert.Equal(HealthState.Disconnected, h.Update(6000, true, true));
        h.OnPacket(6100);
        h.OnInput(6100, 3, 0);
        Assert.Equal(HealthState.Active, h.Update(6100, true, true));
        h.Drop();
        h.OnPacket(6200);
        Assert.Equal(HealthState.Disconnected, h.Update(6200, true, true));
    }
}
