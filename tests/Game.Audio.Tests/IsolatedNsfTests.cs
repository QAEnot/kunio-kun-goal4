using System.Diagnostics;
using Kunio.Game.Content.Packs;

namespace Kunio.Game.Audio.Tests;

public sealed class IsolatedNsfTests
{
    private static ProcessStartInfo Worker()
    {
        string configuration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        string folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
            "../../../../../src/Kunio.Nsf/bin", configuration, "net8.0"));
        var start = new ProcessStartInfo(Path.Combine(Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? "",
            OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));
        start.ArgumentList.Add(Path.Combine(folder, "Kunio.Nsf.dll"));
        start.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return start;
    }

    [Fact]
    public async Task MissingWorkerOrChangedFileIsLocalFailure()
    {
        foreach (var start in new[] { new ProcessStartInfo(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())), Worker() })
        {
            using var stream = new IsolatedNsf(start, () => new byte[129], 1, 180, true);
            await stream.Completion.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(stream.Failed);
            float[] effects = [0.25f, -0.5f];
            Assert.False(stream.Mix(effects, 1));
            Assert.Equal(new[] { 0.25f, -0.5f }, effects);
        }
    }

    [Fact]
    public async Task SlowFileAndRapidPreviewChangesDontBlockMix()
    {
        using var waiting = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var pending = new IsolatedNsf(Worker(), () =>
        {
            waiting.Set();
            release.Wait(TimeSpan.FromSeconds(10));
            return new byte[129];
        }, 1, 180, true);
        try
        {
            Assert.True(waiting.Wait(TimeSpan.FromSeconds(3)));
            float[] samples = new float[800];
            for (int i = 0; i < 180; i++) Assert.False(pending.Mix(samples, 1));
            Assert.False(pending.Completion.IsCompleted);
            pending.Dispose();
            var previews = Enumerable.Range(0, 40).Select(_ =>
            {
                using var preview = new IsolatedNsf(Worker(), () => throw new IOException(), 1, 180, true);
                return preview.Completion;
            });
            await Task.WhenAll(previews).WaitAsync(TimeSpan.FromSeconds(2));
        }
        finally { release.Set(); }
        await pending.Completion.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.False(pending.Failed);
    }

    [Fact]
    public async Task UnresponsiveChildTimesOutWithoutBlockingTheCaller()
    {
        if (!OperatingSystem.IsWindows()) return;
        // Stand in for a decoder that opens its pipes but never produces the first block.
        var silent = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"));
        foreach (string arg in new[] { "-NoProfile", "-NonInteractive", "-Command", "Start-Sleep -Seconds 30" })
            silent.ArgumentList.Add(arg);
        using var stream = new IsolatedNsf(silent, () => new byte[129], 1, 180, true);
        var samples = new float[800];
        var clock = Stopwatch.StartNew();
        int polls = 0;
        while (!stream.Completion.IsCompleted && clock.Elapsed < TimeSpan.FromSeconds(15))
        {
            Assert.False(stream.Mix(samples, 1));
            polls++;
            await Task.Delay(20);
        }
        Assert.True(polls > 10);
        Assert.True(stream.Completion.IsCompleted && stream.Failed);
        Assert.InRange(clock.Elapsed.TotalSeconds, 4, 15);
    }

    [Fact]
    public async Task EverySuppliedLocalEntryStreamsAndStops()
    {
        if (Environment.GetEnvironmentVariable("KUNIO_TEST_MUSIC_MODS") is not { Length: > 0 } mods) return;
        var library = new MusicLibrary(mods);
        Assert.NotEmpty(library.Tracks);
        int checkedTracks = 0;
        await Parallel.ForEachAsync(library.Tracks.Values, new ParallelOptions { MaxDegreeOfParallelism = 2 }, async (song, token) =>
        {
            using var stream = new IsolatedNsf(Worker(), () => library.Read(song), song.Number, song.Seconds, song.Loop);
            var samples = new float[800];
            var timer = Stopwatch.StartNew();
            int mixed = 0;
            while (mixed < 60 && !stream.Ended && timer.Elapsed < TimeSpan.FromSeconds(10))
            {
                Array.Clear(samples);
                if (stream.Mix(samples, 1))
                {
                    Assert.True(Array.TrueForAll(samples, float.IsFinite));
                    mixed++;
                }
                else await Task.Delay(2, token);
            }
            Assert.False(stream.Failed);
            Assert.True(mixed >= 30, $"Only {mixed} PCM chunks at local track index {song.Number}");
            stream.Dispose();
            await stream.Completion.WaitAsync(TimeSpan.FromSeconds(3), token);
            Interlocked.Increment(ref checkedTracks);
        });
        Assert.Equal(library.Tracks.Count, checkedTracks);
        Console.WriteLine($"NSF worker checked {checkedTracks} entries");
    }
}
