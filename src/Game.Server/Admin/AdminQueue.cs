using System.Collections.Concurrent;
using Kunio.Game.Net.Server;

namespace Kunio.Game.Server.Admin;

/// <summary>
/// E29.e (docs/ADMIN.md §3): actions from HTTP threads for the loop thread. A handler enqueues a function of the room; the loop
/// <see cref="Drain"/>s the queue after <c>core.Tick()</c> and completes each request there, in arrival order. The handler waits at
/// most <see cref="WaitMs"/> (then 503 timeout; the action may still apply and is in the log).
/// </summary>
public sealed class AdminQueue
{
    public const int WaitMs = 2000;

    private readonly ConcurrentQueue<(Func<ServerCore, string> Apply, TaskCompletionSource<string> Done)> _queue = new();

    /// <summary>Queues <paramref name="apply"/> (empty when applied, else why not); null when the loop did not answer in time.</summary>
    public async Task<string?> Run(Func<ServerCore, string> apply, CancellationToken cancel = default)
    {
        var done = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        _queue.Enqueue((apply, done));
        Task finished = await Task.WhenAny(done.Task, Task.Delay(WaitMs, cancel)).ConfigureAwait(false);
        return finished == done.Task ? done.Task.Result : null;
    }

    /// <summary>Applies every queued request on the loop thread; the number applied (the owner then publishes a fresh snapshot).</summary>
    public int Drain(ServerCore core)
    {
        int n = 0;
        while (_queue.TryDequeue(out var r))
        {
            try
            {
                r.Done.TrySetResult(r.Apply(core));
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                r.Done.TrySetResult("invalid: " + e.Message);
            }

            n++;
        }

        return n;
    }
}
