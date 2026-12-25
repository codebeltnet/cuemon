using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

namespace Cuemon.Threading;
internal sealed class SynchronousLoop<TElement>
{
#if NET10_0_OR_GREATER
    private readonly Lock _gate = new();
#else
    private readonly object _gate = new();
#endif
    private readonly ConcurrentQueue<Exception> _exceptions = new ConcurrentQueue<Exception>();
    private readonly ConcurrentQueue<Task> _runners = new ConcurrentQueue<Task>();
    private ExceptionDispatchInfo _sourceFailure;
    private bool _hasElements = true;
    private int _count;

    internal SynchronousLoop(ForwardIterator<TElement> iterator, AsyncTaskFactoryOptions options)
    {
        Iterator = iterator;
        Options = options;
    }

    private ForwardIterator<TElement> Iterator { get; }

    private AsyncTaskFactoryOptions Options { get; }

    public void Run<TWorker>(ActionFactory<TWorker> workerFactory) where TWorker : MutableTuple<TElement>
    {
        Run(() =>
        {
            var worker = (ActionFactory<TWorker>)workerFactory.Clone(); // arguments are mutable; hence each concurrent worker needs its own copy
            return (index, element) =>
            {
                worker.GenericArguments.Arg1 = element;
                worker.ExecuteMethod();
            };
        });
    }

    public IReadOnlyCollection<TResult> Run<TWorker, TResult>(FuncFactory<TWorker, TResult> workerFactory) where TWorker : MutableTuple<TElement>
    {
        var result = new LoopResult<TResult>();
        Run(() =>
        {
            var worker = (FuncFactory<TWorker, TResult>)workerFactory.Clone(); // arguments are mutable; hence each concurrent worker needs its own copy
            return (index, element) =>
            {
                worker.GenericArguments.Arg1 = element;
                result.Set(index, worker.ExecuteMethod());
            };
        });
        return result.ToReadOnlyCollection();
    }

    private void Run(Func<Action<int, TElement>> workerFactory)
    {
        try
        {
            if (Options.MaximumConcurrency > 0)
            {
                RunContinuously(workerFactory);
            }
            else
            {
                RunPartitions(workerFactory);
            }
        }
        catch (Exception e) when (!_exceptions.IsEmpty) // the source failed; include what has already failed
        {
            _exceptions.Enqueue(e);
        }

        var cancellationToken = Options.CancellationToken;
        if (_count > 0 && cancellationToken.IsCancellationRequested) { _exceptions.Enqueue(new OperationCanceledException(cancellationToken)); }
        if (!_exceptions.IsEmpty) { throw new AggregateException(_exceptions); }
    }

    private void RunPartitions(Func<Action<int, TElement>> workerFactory)
    {
        var workers = new List<Action<int, TElement>>();
        var partition = new List<TElement>();
        while (TryFillPartition(partition))
        {
            while (workers.Count < partition.Count) { workers.Add(workerFactory()); }
            var tasks = new List<Task>(partition.Count);
            try
            {
                for (var i = 0; i < partition.Count; i++) { tasks.Add(StartWorker(workers[i], _count - partition.Count + i, partition[i])); }
            }
            catch (Exception e)
            {
                OnStartFailed(e);
            }
            WaitAll(tasks);
        }
    }

    private bool TryFillPartition(List<TElement> partition)
    {
        partition.Clear();
        while (partition.Count < Options.PartitionSize && TryRead(out _, out var element)) { partition.Add(element); }
        return partition.Count > 0;
    }

    private Task StartWorker(Action<int, TElement> worker, int index, TElement element)
    {
        return Task.Factory.StartNew(() => Execute(worker, index, element), Options.CancellationToken, Options.CreationOptions, Options.Scheduler);
    }

    private static void WaitAll(List<Task> tasks)
    {
        try
        {
            Task.WaitAll(tasks.ToArray());
        }
        catch (AggregateException e)
        {
            e.Handle(inner => inner is OperationCanceledException); // canceled before the worker was started
        }
    }

    private void RunContinuously(Func<Action<int, TElement>> workerFactory)
    {
        var maximumConcurrency = Math.Min(Options.MaximumConcurrency, Options.Scheduler?.MaximumConcurrencyLevel ?? 1);
        StartRunner(workerFactory, maximumConcurrency);
        while (_runners.TryDequeue(out var runner)) { runner.Wait(); } // a runner enqueues its successor, if any, before it completes
        _sourceFailure?.Throw();
    }

    private void StartRunner(Func<Action<int, TElement>> workerFactory, int remainingConcurrency)
    {
        try
        {
            _runners.Enqueue(Task.Factory.StartNew(() => Consume(workerFactory, remainingConcurrency - 1), CancellationToken.None, Options.CreationOptions, Options.Scheduler));
        }
        catch (Exception e)
        {
            OnStartFailed(e);
        }
    }

    private void Consume(Func<Action<int, TElement>> workerFactory, int remainingConcurrency)
    {
        var worker = workerFactory();
        while (TryTake(out var index, out var element))
        {
            if (remainingConcurrency > 0)
            {
                StartRunner(workerFactory, remainingConcurrency); // looks for more work while this runner is occupied
                remainingConcurrency = 0;
            }
            Execute(worker, index, element);
        }
    }

    private bool TryTake(out int index, out TElement element)
    {
        lock (_gate)
        {
            try
            {
                return TryRead(out index, out element);
            }
            catch (Exception e)
            {
                _sourceFailure = ExceptionDispatchInfo.Capture(e);
                index = default;
                element = default;
                return false;
            }
        }
    }

    private bool TryRead(out int index, out TElement element)
    {
        index = _count;
        element = default;
        if (!_hasElements || (_count > 0 && Options.CancellationToken.IsCancellationRequested)) { return false; }
        _hasElements = false; // stays that way if the source fails
        _hasElements = Iterator.Read();
        if (!_hasElements) { return false; }
        _count++;
        element = Iterator.Current;
        return !Options.CancellationToken.IsCancellationRequested;
    }

    private void Execute(Action<int, TElement> worker, int index, TElement element)
    {
        try
        {
            worker(index, element);
        }
        catch (Exception e)
        {
            _exceptions.Enqueue(e);
        }
    }

    private void OnStartFailed(Exception exception) // the scheduler was unable to start a worker
    {
        _exceptions.Enqueue(exception);
        lock (_gate) { _hasElements = false; }
    }
}
