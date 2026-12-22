using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

namespace Cuemon.Threading;
/// <summary>
/// CPU-bound work with the same limit of concurrency for every implementation. The total amount of work is the same whether it is spread evenly over the elements or not.
/// </summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByParams, BenchmarkLogicalGroupRule.ByCategory)]
public class ParallelFactoryBenchmark
{
    private const int Count = 2048;
    private int[] _rounds;
    private long _expected;
    private long _sum;

    [Params(4, 8)]
    public int Concurrency { get; set; }

    [Params("Even", "Uneven")]
    public string Workload { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _rounds = Enumerable.Range(0, Count).Select(i => Workload == "Even" ? 10000 : i % 16 == 0 ? 130000 : 2000).ToArray();
        _expected = Enumerable.Range(0, Count).Sum(i => Compute(i, _rounds[i]));
    }

    [BenchmarkCategory("Synchronous")]
    [Benchmark(Baseline = true, Description = "Parallel.ForEach")]
    public long ForEach_Platform()
    {
        Parallel.ForEach(Iterate(), new ParallelOptions { MaxDegreeOfParallelism = Concurrency }, Work);
        return VerifyResult();
    }

    [BenchmarkCategory("Synchronous")]
    [Benchmark(Description = "ParallelFactory.ForEach - PartitionSize")]
    public long ForEach_PartitionSize()
    {
        ParallelFactory.ForEach(Iterate(), Work, o => o.PartitionSize = Concurrency);
        return VerifyResult();
    }

    [BenchmarkCategory("Synchronous")]
    [Benchmark(Description = "ParallelFactory.ForEach - MaximumConcurrency")]
    public long ForEach_MaximumConcurrency()
    {
        ParallelFactory.ForEach(Iterate(), Work, o => o.MaximumConcurrency = Concurrency);
        return VerifyResult();
    }

    [BenchmarkCategory("Asynchronous")]
    [Benchmark(Baseline = true, Description = "Parallel.ForEachAsync")]
    public async Task<long> ForEachAsync_Platform()
    {
        await Parallel.ForEachAsync(Iterate(), new ParallelOptions { MaxDegreeOfParallelism = Concurrency }, (element, ct) => new ValueTask(WorkAsync(element, ct))).ConfigureAwait(false);
        return VerifyResult();
    }

    [BenchmarkCategory("Asynchronous")]
    [Benchmark(Description = "ParallelFactory.ForEachAsync - MaximumConcurrency")]
    public async Task<long> ForEachAsync_MaximumConcurrency() // a partition is not an equivalent here; its workers are started one by one, hence those that complete synchronously do not run concurrently
    {
        await ParallelFactory.ForEachAsync(Iterate(), WorkAsync, o => o.MaximumConcurrency = Concurrency).ConfigureAwait(false);
        return VerifyResult();
    }

    private static IEnumerable<int> Iterate()
    {
        for (var i = 0; i < Count; i++) { yield return i; }
    }

    private Task WorkAsync(int element, CancellationToken cancellationToken)
    {
        Work(element);
        return Task.CompletedTask;
    }

    private void Work(int element)
    {
        Interlocked.Add(ref _sum, Compute(element, _rounds[element]));
    }

    private static long Compute(int seed, int rounds)
    {
        var x = (ulong)seed + 0x9E3779B97F4A7C15UL;
        for (var i = 0; i < rounds; i++)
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
