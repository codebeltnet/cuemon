using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

namespace Cuemon.Threading;
internal sealed class AsynchronousLoop<TElement>
{
#if NET10_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif
    private readonly ConcurrentQueue<Task> _runners = new ConcurrentQueue<Task>();
    private volatile Exception _failure;
    private bool _hasElements = true;
    private int _count;

    internal AsynchronousLoop(ForwardIterator<TElement> iterator, AsyncWorkloadOptions options) : this(options)
    {
        Iterator = iterator;
    }

    internal AsynchronousLoop(AsyncForwardIterator<TElement> iterator, AsyncWorkloadOptions options) : this(options)
    {
        AsyncIterator = iterator;
    }

    private AsynchronousLoop(AsyncWorkloadOptions options)
    {
        Options = options;
    }

    private ForwardIterator<TElement> Iterator { get; }

    private AsyncForwardIterator<TElement> AsyncIterator { get; }

    private AsyncWorkloadOptions Options { get; }

    public Task RunAsync<TWorker>(AsyncActionFactory<TWorker> workerFactory) where TWorker : MutableTuple<TElement>
    {
        return RunAsync(() =>
        {
            var worker = (AsyncActionFactory<TWorker>)workerFactory.Clone(); // arguments are mutable; hence each concurrent runner needs its own copy
            return (element, ct) =>
            {
                worker.GenericArguments.Arg1 = element;
                return worker.ExecuteMethodAsync(ct);
            };
        }, null);
    }

    public async Task<IReadOnlyCollection<TResult>> RunAsync<TWorker, TResult>(AsyncFuncFactory<TWorker, TResult> workerFactory) where TWorker : MutableTuple<TElement>
    {
        var result = new LoopResult<TResult>();
        await RunAsync(() =>
        {
            var worker = (AsyncFuncFactory<TWorker, TResult>)workerFactory.Clone(); // arguments are mutable; hence each concurrent runner needs its own copy
            return (element, ct) =>
            {
                worker.GenericArguments.Arg1 = element;
                return worker.ExecuteMethodAsync(ct);
            };
        }, (index, task) => result.Set(index, ((Task<TResult>)task).Result)).ConfigureAwait(false);
        return result.ToReadOnlyCollection();
    }

    private Task RunAsync(Func<Func<TElement, CancellationToken, Task>> workerFactory, Action<int, Task> completed)
    {
        return Options.MaximumConcurrency > 0
            ? RunContinuouslyAsync(workerFactory, completed)
            : RunPartitionsAsync(workerFactory(), completed);
    }

    private async Task RunPartitionsAsync(Func<TElement, CancellationToken, Task> worker, Action<int, Task> completed)
    {
        var partition = new List<Task>();
        while (await TryFillPartitionAsync(partition, worker).ConfigureAwait(false))
        {
            await Task.WhenAll(partition).ConfigureAwait(false);
            for (var i = 0; i < partition.Count; i++) { completed?.Invoke(_count - partition.Count + i, partition[i]); }
        }
    }

    private async Task<bool> TryFillPartitionAsync(List<Task> partition, Func<TElement, CancellationToken, Task> worker)
    {
        partition.Clear();
        while (_hasElements && partition.Count < Options.PartitionSize)
        {
            try
            {
                if (Iterator == null ? await TryReadAsyncIteratorAsync().ConfigureAwait(false) : TryReadIterator()) { partition.Add(StartWorker(worker, Current)); }
            }
            catch (Exception e) // workers that are already running must complete before the exception is surfaced
            {
                _hasElements = false;
                partition.Add(Task.FromException(e));
            }
        }
        return partition.Count > 0;
    }

    private async Task RunContinuouslyAsync(Func<Func<TElement, CancellationToken, Task>> workerFactory, Action<int, Task> completed)
    {
        using (var turnstile = new SemaphoreSlim(1, 1))
        {
            StartRunner(workerFactory, completed, turnstile, Options.MaximumConcurrency);
            while (_runners.TryDequeue(out var runner)) { await runner.ConfigureAwait(false); } // a runner enqueues its successor, if any, before it completes
        }
        if (_failure != null) { ExceptionDispatchInfo.Capture(_failure).Throw(); }
    }

    private void StartRunner(Func<Func<TElement, CancellationToken, Task>> workerFactory, Action<int, Task> completed, SemaphoreSlim turnstile, int remainingConcurrency)
    {
        _runners.Enqueue(Task.Run(() => ConsumeAsync(workerFactory, completed, turnstile, remainingConcurrency - 1)));
    }

    private async Task ConsumeAsync(Func<Func<TElement, CancellationToken, Task>> workerFactory, Action<int, Task> completed, SemaphoreSlim turnstile, int remainingConcurrency)
    {
        try
        {
            var worker = workerFactory();
            while (true)
            {
                var next = Iterator == null ? await TakeAsync(turnstile).ConfigureAwait(false) : Take();
                if (next == null) { return; }
                if (remainingConcurrency > 0)
                {
                    StartRunner(workerFactory, completed, turnstile, remainingConcurrency); // looks for more work while this runner is occupied
                    remainingConcurrency = 0;
                }
                var task = StartWorker(worker, next.Value.Element);
                await task.ConfigureAwait(false);
                completed?.Invoke(next.Value.Index, task);
            }
        }
        catch (Exception e)
        {
            OnFailed(e);
        }
    }

    private (int Index, TElement Element)? Take()
    {
        lock (_gate)
        {
            return _failure == null && TryReadIterator() ? (_count - 1, Current) : null;
        }
    }

    private async Task<(int Index, TElement Element)?> TakeAsync(SemaphoreSlim turnstile)
    {
        await turnstile.WaitAsync().ConfigureAwait(false);
        try
        {
            return _failure == null && await TryReadAsyncIteratorAsync().ConfigureAwait(false) ? (_count - 1, Current) : null;
        }
        finally
        {
            turnstile.Release();
        }
    }

    private TElement Current => Iterator == null ? AsyncIterator.Current : Iterator.Current;

    private bool TryReadIterator()
    {
        if (!_hasElements) { return false; }
        _hasElements = false; // stays that way if the source fails
        return OnRead(Iterator.Read());
    }

    private async Task<bool> TryReadAsyncIteratorAsync()
    {
        if (!_hasElements) { return false; }
        _hasElements = false; // stays that way if the source fails
        return OnRead(await AsyncIterator.ReadAsync().ConfigureAwait(false));
    }

    private bool OnRead(bool hasElement)
    {
        _hasElements = hasElement;
        if (hasElement) { _count++; }
        return hasElement;
    }

    private Task StartWorker(Func<TElement, CancellationToken, Task> worker, TElement element)
    {
        return worker(element, Options.CancellationToken) ?? throw new InvalidOperationException("The worker returned null; a Task was expected.");
    }

    private void OnFailed(Exception exception)
    {
        lock (_gate)
        {
            if (_failure == null || (_failure is OperationCanceledException && exception is not OperationCanceledException)) { _failure = exception; } // cancellation is often a consequence of a failure
        }
    }
}
