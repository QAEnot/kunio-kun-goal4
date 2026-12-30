using Kunio.Client.Loop;
using Phase = Kunio.Client.Loop.CallbackProfile.Phase;
using Stamp = Kunio.Client.Loop.CallbackProfile.Stamp;

namespace Kunio.Game.Net.Tests;

public sealed class CallbackProfileTests
{
    [Fact]
    public void SteadySamplingDoesNotAllocateOnTheClientThread()
    {
        var trace = new CallbackProfile("test");
        static void Sample(CallbackProfile profile, int step)
        {
            profile.Begin(6_900, step);
            profile.Mark(Phase.Client);
            profile.Mark(Phase.Draw);
            profile.End(Phase.Ui);
        }
        for (int i = 0; i < 100; i++) Sample(trace, i);
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 100; i < 1_100; i++) Sample(trace, i);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - start);
    }

    [Fact]
    public void SeparatesPreviousWorkFromOutsideTimeAndEngineDelta()
    {
        var trace = new CallbackProfile("test");
        trace.Begin(new Stamp(500_000, 20, 90), 70_000, 41, false);
        trace.Mark(Phase.Draw, 510_000);
        trace.Mark(Phase.Audio, 511_000);
        trace.Mark(Phase.Draw, 520_000);
        trace.End(Phase.Ui, new Stamp(520_010, 25, 100));

        trace.Begin(new Stamp(560_010, 32, 500), 16_666, 42, true);
        trace.Mark(Phase.Draw, 560_020);
        trace.End(Phase.Ui, new Stamp(560_110, 32, 520));

        string report = trace.Report();
        Assert.Contains("calls=2 interval=<60100/60010/1/1 outside=<40100/40000/1/1 work=<20100/20010/1/0", report);
        Assert.Contains("gcWorkUs=5 gcOutsideUs=7 threadBytes=30", report);
        Assert.Contains("worstOutside=40000@42/1/16666/7/20010", report);
        Assert.Contains("worstWork=20010@41/0/70000/5/0", report);
        Assert.Contains("Draw=19000/19000/1 Audio=1000/1000/0 Ui=10/90/0", report);
    }

    [Fact]
    public void FirstCallbackHasNoOutsideSampleAndLargeValuesStayBounded()
    {
        var trace = new CallbackProfile("test");
        Assert.Contains("calls=0 interval=-/0/0/0", trace.Report());
        trace.Begin(new Stamp(9_000_000, 0, 0), 2_000, 50, false);
        trace.End(Phase.Client, new Stamp(10_000_000, 0, 0));
        Assert.Contains("interval=-/0/0/0 outside=-/0/0/0 work=>=100000/1000000/1/1", trace.Report());
        for (int i = 0; i < 99; i++)
        {
            long start = 10_000_000 + i * 1000;
            trace.Begin(new Stamp(start, 0, 0), 1_000, i + 51, false);
            trace.End(Phase.Client, new Stamp(start + 50, 0, 0));
        }
        Assert.Contains("work=<100/1000000/1/1", trace.Report());
    }
}
