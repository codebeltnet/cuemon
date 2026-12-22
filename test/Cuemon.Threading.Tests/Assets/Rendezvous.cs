using System;
using System.Threading;
using System.Threading.Tasks;

namespace Cuemon.Threading.Assets;
/// <summary>
/// Completes when the expected number of participants are present at the same time.
/// </summary>
internal sealed class Rendezvous
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20); // only ever elapses when a test is about to fail
    private readonly TaskCompletionSource<object> _completion = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly int _participants;
    private int _arrived;

    public Rendezvous(int participants)
    {
        _participants = participants;
    }

    public int Arrived => Volatile.Read(ref _arrived);

    public bool IsComplete => _completion.Task.IsCompleted;

    public Task ArriveAsync()
    {
        if (Interlocked.Increment(ref _arrived) >= _participants) { _completion.TrySetResult(null); }
        return WaitAsync();
    }

    public async Task WaitAsync()
    {
        using (var cts = new CancellationTokenSource())
        {
            var winner = await Task.WhenAny(_completion.Task, Task.Delay(Patience, cts.Token)).ConfigureAwait(false);
            cts.Cancel();
            if (winner != _completion.Task) { throw new TimeoutException($"Only {Arrived} of {_participants} participants arrived."); }
        }
    }
}
