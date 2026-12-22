using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;

namespace Cuemon.Threading;
/// <summary>
/// The cost of handing out elements in relation to the amount of CPU-bound work per element, with the same limit of concurrency for every implementation.
/// </summary>
/// <remarks>By default, a partition runs every element on a thread of its own, which is intended for work that blocks. This tells from which amount of work this cost ceases to matter, and what the thread pool and a rolling limit have to offer instead.</remarks>
[MemoryDiagnoser]
public class ParallelFactoryOverheadBenchmark
{
    private const int Count = 1000;
    private const int Concurrency = 8;
    private int[] _source;
    private long _expected;
    private long _sum;

    [Params(0, 1000, 10000, 100000)] // approximately 0, 1, 10 and 100 microseconds
    public int Rounds { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _source = Enumerable.Range(0, Count).ToArray();
        _expected = _source.Sum(Compute);
    }

    [Benchmark(Baseline = true, Description = "Parallel.ForEach")]
    public long Platform()
    {
        Parallel.ForEach(_source, new ParallelOptions { MaxDegreeOfParallelism = Concurrency }, Work);
        return VerifyResult();
    }

    [Benchmark(Description = "foreach")]
    public long Sequential()
    {
        foreach (var element in _source) { Work(element); }
        return VerifyResult();
    }

    [Benchmark(Description = "ParallelFactory.ForEach - PartitionSize")]
    public long PartitionSize()
    {
        ParallelFactory.ForEach(_source, Work, o => o.PartitionSize = Concurrency);
        return VerifyResult();
    }

    [Benchmark(Description = "ParallelFactory.ForEach - PartitionSize, thread pool")]
    public long PartitionSize_ThreadPool()
    {
        ParallelFactory.ForEach(_source, Work, o =>
        {
            o.PartitionSize = Concurrency;
            o.CreationOptions = TaskCreationOptions.None;
        });
        return VerifyResult();
    }

    [Benchmark(Description = "ParallelFactory.ForEach - MaximumConcurrency")]
    public long MaximumConcurrency()
    {
        ParallelFactory.ForEach(_source, Work, o => o.MaximumConcurrency = Concurrency);
        return VerifyResult();
    }

    [Benchmark(Description = "ParallelFactory.ForEach - MaximumConcurrency, thread pool")]
    public long MaximumConcurrency_ThreadPool()
    {
        ParallelFactory.ForEach(_source, Work, o =>
        {
            o.MaximumConcurrency = Concurrency;
            o.CreationOptions = TaskCreationOptions.None;
        });
        return VerifyResult();
    }

    [Benchmark(Description = "ParallelFactory.ForEach - MaximumConcurrency, thread pool, chunks")]
    public long MaximumConcurrency_ThreadPool_Chunks()
    {
        ParallelFactory.ForEach(_source.Chunk(32), chunk =>
        {
            foreach (var element in chunk) { Work(element); }
        }, o =>
        {
            o.MaximumConcurrency = Concurrency;
            o.CreationOptions = TaskCreationOptions.None;
        });
        return VerifyResult();
    }

    private void Work(int element)
    {
        Interlocked.Add(ref _sum, Compute(element));
    }

    private long Compute(int seed)
    {
        var x = (ulong)seed + 0x9E3779B97F4A7C15UL;
        for (var i = 0; i < Rounds; i++)
        {
            x ^= x << 13;
            x ^= x >> 7;
            x ^= x << 17;
        }
        return (long)(x & 0xFFFF);
    }

    private long VerifyResult()
    {
        var actual = Interlocked.Exchange(ref _sum, 0);
        if (actual != _expected) { throw new InvalidOperationException($"Expected {_expected}, but got {actual}."); }
        return actual;
    }
}
