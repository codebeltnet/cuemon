using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Cuemon.Threading;
internal sealed class AsynchronousLoop<TElement>
{
    private bool _hasElements = true;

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
        return RunPartitionsAsync((element, ct) =>
        {
            workerFactory.GenericArguments.Arg1 = element;
            return workerFactory.ExecuteMethodAsync(ct);
        });
    }

    public async Task<IReadOnlyCollection<TResult>> RunAsync<TWorker, TResult>(AsyncFuncFactory<TWorker, TResult> workerFactory) where TWorker : MutableTuple<TElement>
    {
        var result = new LoopResult<TResult>();
        await RunPartitionsAsync((element, ct) =>
        {
            workerFactory.GenericArguments.Arg1 = element;
            return workerFactory.ExecuteMethodAsync(ct);
        }, (index, task) => result.Set(index, ((Task<TResult>)task).Result)).ConfigureAwait(false);
        return result.ToReadOnlyCollection();
    }

    private async Task RunPartitionsAsync(Func<TElement, CancellationToken, Task> worker, Action<int, Task> completed = null)
    {
        var count = 0;
        var partition = new List<Task>();
        while (await TryFillPartitionAsync(partition, worker).ConfigureAwait(false))
        {
            await Task.WhenAll(partition).ConfigureAwait(false);
            for (var i = 0; i < partition.Count; i++) { completed?.Invoke(count + i, partition[i]); }
            count += partition.Count;
        }
    }

    private async Task<bool> TryFillPartitionAsync(List<Task> partition, Func<TElement, CancellationToken, Task> worker)
    {
        partition.Clear();
        while (_hasElements && partition.Count < Options.PartitionSize)
        {
            try
            {
                _hasElements = Iterator?.Read() ?? await AsyncIterator.ReadAsync().ConfigureAwait(false);
                if (_hasElements) { partition.Add(StartWorker(worker)); }
            }
            catch (Exception e) // workers that are already running must complete before the exception is surfaced
            {
                _hasElements = false;
                partition.Add(Task.FromException(e));
            }
        }
        return partition.Count > 0;
    }

    private Task StartWorker(Func<TElement, CancellationToken, Task> worker)
    {
        var element = Iterator == null ? AsyncIterator.Current : Iterator.Current;
        return worker(element, Options.CancellationToken) ?? throw new InvalidOperationException("The worker returned null; a Task was expected.");
    }
}
