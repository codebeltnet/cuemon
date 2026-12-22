using System;
using System.Collections.Generic;
using System.Linq;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

namespace Cuemon.Collections.Generic;
/// <summary>
/// Consumes every element of a sequence in portions; the sum of the elements is the observable result.
/// </summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByParams, BenchmarkLogicalGroupRule.ByCategory)]
public class PartitionerEnumerableBenchmark
{
    private const int PartitionSize = 128;
    private List<int> _list;

    [Params(100, 1000, 100000)]
    public int Count { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _list = Enumerable.Range(0, Count).ToList();
        var expected = (long)Count * (Count - 1) / 2;
        foreach (var actual in new[] { Iterator_Chunk(), Iterator_SingleEnumerator(), Iterator_Partitioner(), List_Chunk(), List_SingleEnumerator(), List_Partitioner() })
        {
            if (actual != expected) { throw new InvalidOperationException($"Expected {expected}, but got {actual}."); }
        }
    }

    [BenchmarkCategory("Iterator")]
    [Benchmark(Baseline = true, Description = "Enumerable.Chunk - iterator")]
    public long Iterator_Chunk()
    {
        return SumByChunk(Iterate());
    }

    [BenchmarkCategory("Iterator")]
    [Benchmark(Description = "Single enumerator - iterator")]
    public long Iterator_SingleEnumerator()
    {
        return SumBySingleEnumerator(Iterate());
    }

    [BenchmarkCategory("Iterator")]
    [Benchmark(Description = "PartitionerEnumerable - iterator")]
    public long Iterator_Partitioner()
    {
        return SumByPartitioner(Iterate());
    }

    [BenchmarkCategory("List")]
    [Benchmark(Baseline = true, Description = "Enumerable.Chunk - list")]
    public long List_Chunk()
    {
        return SumByChunk(_list);
    }

    [BenchmarkCategory("List")]
    [Benchmark(Description = "Single enumerator - list")]
    public long List_SingleEnumerator()
    {
        return SumBySingleEnumerator(_list);
    }

    [BenchmarkCategory("List")]
    [Benchmark(Description = "PartitionerEnumerable - list")]
    public long List_Partitioner()
    {
        return SumByPartitioner(_list);
    }

    private IEnumerable<int> Iterate()
    {
        for (var i = 0; i < Count; i++) { yield return i; }
    }

    private static long SumByChunk(IEnumerable<int> source)
    {
        long sum = 0;
        foreach (var chunk in source.Chunk(PartitionSize))
        {
            foreach (var element in chunk) { sum += element; }
        }
        return sum;
    }

    private static long SumBySingleEnumerator(IEnumerable<int> source) // the least code that hands out portions of a sequence; neither state nor boundaries are exposed to a consumer
    {
        long sum = 0;
        using (var enumerator = source.GetEnumerator())
        {
            var hasElement = enumerator.MoveNext();
            while (hasElement)
            {
                for (var i = 0; i < PartitionSize && hasElement; i++)
                {
                    sum += enumerator.Current;
                    hasElement = enumerator.MoveNext();
                }
            }
        }
        return sum;
    }

    private static long SumByPartitioner(IEnumerable<int> source)
    {
        long sum = 0;
        using (var partitioner = new PartitionerEnumerable<int>(source, PartitionSize))
        {
            while (partitioner.HasPartitions)
            {
                foreach (var element in partitioner) { sum += element; }
            }
        }
        return sum;
    }
}
