using Kunio.Game.Update;

namespace Kunio.Game.Update.Tests;

/// <summary>E30.s: the requests in flight follow the link: up to the most on a prompt one, back when the answers wait in a queue.</summary>
public sealed class DownloadWindowTests
{
    /// <summary>A link that carries one chunk each <paramref name="chunkMs"/> with a base round trip; the client looks each
    /// <paramref name="frame"/> ms. Returns the window's mean size and the chunks answered over the second half of the run.</summary>
    private static (double Size, int Answered) Run(DownloadWindow w, double chunkMs, int rtt, int frame, int ms = 20_000, Func<int, int>? late = null)
    {
        var flying = new List<(long Sent, double At)>();
        double free = 0, sizes = 0;
        long before = long.MaxValue, tick = long.MaxValue;
        int n = 0, looks = 0, answered = 0;
        for (long now = 0; now < ms; now += frame)
        {
            before = tick;
            tick = now;
            foreach ((long sent, double at) in flying.Where(f => f.At <= now).OrderBy(f => f.At).ToList())
            {
                flying.Remove((sent, at));
                w.OnAnswer(sent, now, before);
                if (now >= ms / 2) answered++;
            }
            while (flying.Count < w.Size)
            {
                free = Math.Max(free, now) + chunkMs;
                flying.Add((now, free + rtt + (late?.Invoke(n) ?? 0) + n * 1e-9));
                n++;
            }
            if (now >= ms / 2) { sizes += w.Size; looks++; }
        }
        return (sizes / looks, answered);
    }

    [Fact]
    public void GrowsToTheMostOnAPromptLink()
    {
        var w = new DownloadWindow(128);
        Assert.Equal(DownloadWindow.First, w.Size);
        Assert.Equal(128, Run(w, 0.1, 50, 16).Size);
        Assert.Equal(3, Run(new DownloadWindow(3), 0.1, 50, 16).Size);                       // never more than the most
    }

    [Fact]
    public void ShrinksToWhatANarrowLinkCarriesWithoutLosingSpeed()
    {
        // 4 ms a chunk (1 MB/s), 30 ms round trip: 128 in flight would wait half a second.
        (double size, int answered) = Run(new DownloadWindow(128), 4, 30, 16);
        Assert.InRange(size, 15, 50);
        Assert.InRange(answered, 2300, 2510);                                               // of 2500 the link can carry in 10 s
    }

    [Fact]
    public void ASlowFrameOrAFewLateAnswersDoNotShrinkIt()
    {
        Assert.Equal(128, Run(new DownloadWindow(128), 0.1, 50, 200).Size);                  // 5 frames a second
        Assert.Equal(128, Run(new DownloadWindow(128), 0.1, 50, 16, late: i => i % 10 == 0 ? 150 : 0).Size);   // a tenth sent again
    }

    [Fact]
    public void KeepsTheLeastOnAVerySlowLink()
    {
        Assert.Equal(DownloadWindow.Least, Run(new DownloadWindow(128), 100, 30, 16, 60_000).Size, 0.0);
    }
}
