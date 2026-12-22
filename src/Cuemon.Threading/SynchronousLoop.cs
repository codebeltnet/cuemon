using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Cuemon.Threading;
internal sealed class SynchronousLoop<TElement>
{
    private readonly ConcurrentQueue<Exception> _exceptions = new ConcurrentQueue<Exception>();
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
            RunPartitions(workerFactory);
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
                for (var i = 0; i < partition.Count; i++) { tasks.Add(StartWorker(workers[i], _count + i, partition[i])); }
            }
            catch (Exception e) // the scheduler was unable to start a worker
            {
                _exceptions.Enqueue(e);
                _hasElements = false;
            }
            WaitAll(tasks);
            _count += partition.Count;
            _hasElements &= !Options.CancellationToken.IsCancellationRequested;
        }
    }

    private bool TryFillPartition(List<TElement> partition)
    {
        partition.Clear();
        while (_hasElements && partition.Count < Options.PartitionSize)
        {
            if (Iterator.Read())
            {
                partition.Add(Iterator.Current);
                _hasElements = !Options.CancellationToken.IsCancellationRequested;
            }
            else
            {
                _hasElements = false;
            }
        }
        return partition.Count > 0;
    }

    private Task StartWorker(Action<int, TElement> worker, int index, TElement element)
    {
        return Task.Factory.StartNew(() =>
        {
            try
            {
                worker(index, element);
            }
            catch (Exception e)
            {
                _exceptions.Enqueue(e);
            }
        }, Options.CancellationToken, Options.CreationOptions, Options.Scheduler);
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
}
