using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

namespace Cuemon.Threading;
/// <summary>
/// I/O-like work, i.e., awaited delays, with the same limit of concurrency for every implementation. When uneven, every eighth element takes ten times longer than the others.
/// </summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByParams)]
public class ParallelFactoryAsyncBenchmark
{
    private const int Count = 64;
    private int _completed;

    [Params(8)]
    public int Concurrency { get; set; }

    [Params("Even", "Uneven")]
    public string Workload { get; set; }

    [Benchmark(Baseline = true, Description = "Parallel.ForEachAsync")]
    public async Task<int> ForEachAsync_Platform()
    {
        await Parallel.ForEachAsync(Iterate(), new ParallelOptions { MaxDegreeOfParallelism = Concurrency }, (element, ct) => new ValueTask(WorkAsync(element, ct))).ConfigureAwait(false);
        return VerifyResult();
    }

    [Benchmark(Description = "SemaphoreSlim and Task.WhenAll")]
    public async Task<int> WhenAll_Semaphore()
    {
        using (var semaphore = new SemaphoreSlim(Concurrency))
        {
            await Task.WhenAll(Iterate().Select(async element =>
            {
                await semaphore.WaitAsync().ConfigureAwait(false);
                try
                {
                    await WorkAsync(element, default).ConfigureAwait(false);
                }
                finally
                {
                    semaphore.Release();
                }
            })).ConfigureAwait(false);
        }
        return VerifyResult();
    }

    [Benchmark(Description = "Enumerable.Chunk and Task.WhenAll")]
    public async Task<int> WhenAll_Chunk()
    {
        foreach (var chunk in Iterate().Chunk(Concurrency))
        {
            await Task.WhenAll(chunk.Select(element => WorkAsync(element, default))).ConfigureAwait(false);
        }
        return VerifyResult();
    }

    [Benchmark(Description = "ParallelFactory.ForEachAsync - PartitionSize")]
    public async Task<int> ForEachAsync_PartitionSize()
    {
        await ParallelFactory.ForEachAsync(Iterate(), WorkAsync, o => o.PartitionSize = Concurrency).ConfigureAwait(false);
        return VerifyResult();
    }

    [Benchmark(Description = "ParallelFactory.ForEachAsync - MaximumConcurrency")]
    public async Task<int> ForEachAsync_MaximumConcurrency()
    {
        await ParallelFactory.ForEachAsync(Iterate(), WorkAsync, o => o.MaximumConcurrency = Concurrency).ConfigureAwait(false);
        return VerifyResult();
    }

    private static IEnumerable<int> Iterate()
    {
        for (var i = 0; i < Count; i++) { yield return i; }
    }

    private async Task WorkAsync(int element, CancellationToken cancellationToken)
    {
        await Task.Delay(Workload == "Uneven" && element % 8 == 0 ? 100 : 10, cancellationToken).ConfigureAwait(false);
        Interlocked.Increment(ref _completed);
    }

    private int VerifyResult()
    {
        var actual = Interlocked.Exchange(ref _completed, 0);
        if (actual != Count) { throw new InvalidOperationException($"Expected {Count}, but got {actual}."); }
        return actual;
    }
}
