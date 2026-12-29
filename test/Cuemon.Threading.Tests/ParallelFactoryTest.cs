using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Cuemon.Collections.Generic;
using Cuemon.Extensions.Collections.Generic;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Threading;
[Trait("Category", "Threading")]
public class ParallelFactoryTest : Test
{
    private static readonly bool IsLinux = RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
    private readonly TimeSpan _maxAllowedTestTime = TimeSpan.FromMinutes(1);
    private readonly TimeSpan _longRunningTaskWaitTime = IsLinux ? TimeSpan.FromMilliseconds(1) : TimeSpan.FromMilliseconds(10);

    public ParallelFactoryTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void For_ShouldRunConcurrent()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 1000;
        var expected = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        ParallelFactory.For(0, count, i =>
        {
            Thread.Sleep(50);
            cb.Add(i);
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.CreationOptions = TaskCreationOptions.None;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(expected.SequenceEqual(cb.OrderBy(i => i)), "expected.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void For_ShouldRunConcurrent_IgniteCancellation()
    {
        var count = 1000;
        var cb = new ConcurrentBag<int>();
        var cts = new CancellationTokenSource();
        var x = 0;
        var ae = Assert.Throws<AggregateException>(() =>
        {
            ParallelFactory.For(0, count, i =>
            {
                Interlocked.Increment(ref x);
                if (i > 450) { cts.Cancel(); }
                Thread.Sleep(Generate.RandomNumber(25, 75));
                cb.Add(i);
            }, o =>
            {
                o.CancellationToken = cts.Token;
                o.CreationOptions = TaskCreationOptions.None;
            });
        });

        Assert.IsAssignableFrom<OperationCanceledException>(ae.InnerExceptions.FirstOrDefault(ex => ex.GetType().IsAssignableFrom(typeof(TaskCanceledException))));

        TestOutput.WriteLine(x.ToString());
        TestOutput.WriteLine($"Threads processed: {cb.Count}.");

        Assert.InRange(cb.Count, 200, 500); // most threads should have executed before cancellation
    }

    [Fact]
    public void For_ShouldRunConcurrent_LongRunning_SystemPartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = sbyte.MaxValue;
        var expected = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        ParallelFactory.For(0, count, i =>
        {
            Thread.Sleep(_longRunningTaskWaitTime);
            cb.Add(i);
        }, o => o.CancellationToken = cts.Token);

        Assert.Equal(count, cb.Count);
        Assert.True(expected.SequenceEqual(cb.OrderBy(i => i)), "expected.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void For_ShouldRunConcurrent_LongRunning_ExtremePartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 8192;
        var expected = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        ParallelFactory.For(0, count, i =>
        {
            Thread.Sleep(5);
            cb.Add(i);
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.PartitionSize = MaxThreadCount;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(expected.SequenceEqual(cb.OrderBy(i => i)), "expected.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void ForResult_ShouldRunConcurrent()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 1000;
        var cb = new ConcurrentBag<int>();

        var result = ParallelFactory.ForResult(0, count, i =>
        {
            Thread.Sleep(50);
            cb.Add(i);
            return i;
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.CreationOptions = TaskCreationOptions.None;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(result.SequenceEqual(cb.OrderBy(i => i)), "result.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void ForResult_ShouldRunConcurrent_IgniteCancellation()
    {
        var count = 1000;
        var cb = new ConcurrentBag<int>();
        var cts = new CancellationTokenSource();
        var x = 0;
        var ae = Assert.Throws<AggregateException>(() =>
        {
            ParallelFactory.ForResult(0, count, i =>
            {
                Interlocked.Increment(ref x);
                if (i > 450) { cts.Cancel(); }
                Thread.Sleep(Generate.RandomNumber(25, 75));
                cb.Add(i);
                return i;
            }, o =>
            {
                o.CancellationToken = cts.Token;
                o.CreationOptions = TaskCreationOptions.None;
            });
        });

        Assert.IsAssignableFrom<OperationCanceledException>(ae.InnerExceptions.FirstOrDefault(ex => ex.GetType().IsAssignableFrom(typeof(TaskCanceledException))));

        TestOutput.WriteLine(x.ToString());
        TestOutput.WriteLine($"Threads processed: {cb.Count}.");

        Assert.InRange(cb.Count, 200, 500); // most threads should have executed before cancellation
    }

    [Fact]
    public void ForResult_ShouldRunConcurrent_LongRunning_SystemPartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = sbyte.MaxValue;
        var cb = new ConcurrentBag<int>();

        var result = ParallelFactory.ForResult(0, count, i =>
        {
            Thread.Sleep(_longRunningTaskWaitTime);
            cb.Add(i);
            return i;
        }, o => o.CancellationToken = cts.Token);

        Assert.Equal(count, cb.Count);
        Assert.True(result.SequenceEqual(cb.OrderBy(i => i)), "result.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void ForResult_ShouldRunConcurrent_LongRunning_ExtremePartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 8192;
        var cb = new ConcurrentBag<int>();

        var result = ParallelFactory.ForResult(0, count, i =>
        {
            Thread.Sleep(5);
            cb.Add(i);
            return i;
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.PartitionSize = MaxThreadCount;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(result.SequenceEqual(cb.OrderBy(i => i)), "result.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void ForEach_ShouldRunConcurrent()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 1000;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        ParallelFactory.ForEach(ic, i =>
        {
            Thread.Sleep(50);
            cb.Add(i);
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.CreationOptions = TaskCreationOptions.None;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(ic.SequenceEqual(cb.OrderBy(i => i)), "ic.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void ForEach_ShouldRunConcurrent_IgniteCancellation()
    {
        var count = 1000;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();
        var cts = new CancellationTokenSource();
        var x = 0;
        var ae = Assert.Throws<AggregateException>(() =>
        {
            ParallelFactory.ForEach(ic, i =>
            {
                Interlocked.Increment(ref x);
                if (i > 450) { cts.Cancel(); }
                Thread.Sleep(Generate.RandomNumber(25, 75));
                cb.Add(i);
            }, o =>
            {
                o.CancellationToken = cts.Token;
                o.CreationOptions = TaskCreationOptions.None;
            });
        });

        Assert.IsAssignableFrom<OperationCanceledException>(ae.InnerExceptions.FirstOrDefault(ex => ex.GetType().IsAssignableFrom(typeof(TaskCanceledException))));

        TestOutput.WriteLine(x.ToString());
        TestOutput.WriteLine($"Threads processed: {cb.Count}.");

        Assert.InRange(cb.Count, 200, 500); // most threads should have executed before cancellation
    }

    [Fact]
    public void ForEach_ShouldRunConcurrent_LongRunning_SystemPartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = sbyte.MaxValue;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        ParallelFactory.ForEach(ic, i =>
        {
            Thread.Sleep(_longRunningTaskWaitTime);
            cb.Add(i);
        }, o => o.CancellationToken = cts.Token);

        Assert.Equal(count, cb.Count);
        Assert.True(ic.SequenceEqual(cb.OrderBy(i => i)), "ic.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void ForEach_ShouldRunConcurrent_LongRunning_ExtremePartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 8192;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        ParallelFactory.ForEach(ic, i =>
        {
            Thread.Sleep(5);
            cb.Add(i);
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.PartitionSize = MaxThreadCount;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(ic.SequenceEqual(cb.OrderBy(i => i)), "ic.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void ForEachResult_ShouldRunConcurrent()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 1000;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        var result = ParallelFactory.ForEachResult(ic, i =>
        {
            Thread.Sleep(50);
            cb.Add(i);
            return i;
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.CreationOptions = TaskCreationOptions.None;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(result.SequenceEqual(cb.OrderBy(i => i)), "result.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void ForEachResult_ShouldRunConcurrent_IgniteCancellation()
    {
        var count = 1000;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();
        var cts = new CancellationTokenSource();
        var x = 0;
        var ae = Assert.Throws<AggregateException>(() =>
        {
            ParallelFactory.ForEachResult(ic, i =>
            {
                Interlocked.Increment(ref x);
                if (i > 450) { cts.Cancel(); }
                Thread.Sleep(Generate.RandomNumber(25, 75));
                cb.Add(i);
                return i;
            }, o =>
            {
                o.CancellationToken = cts.Token;
                o.CreationOptions = TaskCreationOptions.None;
            });
        });

        Assert.IsAssignableFrom<OperationCanceledException>(ae.InnerExceptions.FirstOrDefault(ex => ex.GetType().IsAssignableFrom(typeof(TaskCanceledException))));

        TestOutput.WriteLine(x.ToString());
        TestOutput.WriteLine($"Threads processed: {cb.Count}.");

        Assert.InRange(cb.Count, 200, 500); // most threads should have executed before cancellation
    }

    [Fact]
    public void ForEachResult_ShouldRunConcurrent_LongRunning_SystemPartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = sbyte.MaxValue;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        var result = ParallelFactory.ForEachResult(ic, i =>
        {
            Thread.Sleep(_longRunningTaskWaitTime);
            cb.Add(i);
            return i;
        }, o => o.CancellationToken = cts.Token);

        Assert.Equal(count, cb.Count);
        Assert.True(result.SequenceEqual(cb.OrderBy(i => i)), "result.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void ForEachResult_ShouldRunConcurrent_LongRunning_ExtremePartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 8192;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        var result = ParallelFactory.ForEachResult(ic, i =>
        {
            Thread.Sleep(5);
            cb.Add(i);
            return i;
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.PartitionSize = MaxThreadCount;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(result.SequenceEqual(cb.OrderBy(i => i)), "result.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void While_ShouldRunConcurrent()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 1000;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();

        AdvancedParallelFactory.While(ic, () => ic.Count > 0, intProvider => intProvider.Dequeue(), i =>
        {
            Thread.Sleep(50);
            cb.Add(i);
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.CreationOptions = TaskCreationOptions.None;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(expected.SequenceEqual(cb.OrderBy(i => i)), "expected.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void While_ShouldRunConcurrent_IgniteCancellation()
    {
        var count = 1000;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();
        var cts = new CancellationTokenSource();
        var x = 0;
        var ae = Assert.Throws<AggregateException>(() =>
        {
            AdvancedParallelFactory.While(ic, () => ic.Count > 0, intProvider => intProvider.Dequeue(), i =>
            {
                Interlocked.Increment(ref x);
                if (i > 450) { cts.Cancel(); }
                Thread.Sleep(Generate.RandomNumber(25, 75));
                cb.Add(i);
            }, o =>
            {
                o.CancellationToken = cts.Token;
                o.CreationOptions = TaskCreationOptions.None;
            });
        });

        Assert.IsAssignableFrom<OperationCanceledException>(ae.InnerExceptions.FirstOrDefault(ex => ex.GetType().IsAssignableFrom(typeof(TaskCanceledException))));

        TestOutput.WriteLine(x.ToString());
        TestOutput.WriteLine($"Threads processed: {cb.Count}.");

        Assert.InRange(cb.Count, 200, 500); // most threads should have executed before cancellation
    }

    [Fact]
    public void While_ShouldRunConcurrent_LongRunning_SystemPartition()
    {
        var count = sbyte.MaxValue;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();

        AdvancedParallelFactory.While(ic, () => ic.Count > 0, intProvider => intProvider.Dequeue(), i =>
        {
            Thread.Sleep(_longRunningTaskWaitTime);
            cb.Add(i);
        });

        Assert.Equal(count, cb.Count);
        Assert.True(expected.SequenceEqual(cb.OrderBy(i => i)), "expected.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void While_ShouldRunConcurrent_LongRunning_ExtremePartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 8192;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();

        AdvancedParallelFactory.While(ic, () => ic.Count > 0, intProvider => intProvider.Dequeue(), i =>
        {
            Thread.Sleep(5);
            cb.Add(i);
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.PartitionSize = MaxThreadCount;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(expected.SequenceEqual(cb.OrderBy(i => i)), "expected.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void WhileResult_ShouldRunConcurrent()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 1000;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();

        var result = AdvancedParallelFactory.WhileResult(ic, () => ic.Count > 0, intProvider => intProvider.Dequeue(), i =>
        {
            Thread.Sleep(50);
            cb.Add(i);
            return i;
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.CreationOptions = TaskCreationOptions.None;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(result.SequenceEqual(cb.OrderBy(i => i)), "result.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void WhileResult_ShouldRunConcurrent_IgniteCancellation()
    {
        var count = 1000;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();
        var cts = new CancellationTokenSource();
        var x = 0;
        var ae = Assert.Throws<AggregateException>(() =>
        {
            AdvancedParallelFactory.WhileResult(ic, () => ic.Count > 0, intProvider => intProvider.Dequeue(), i =>
            {
                Interlocked.Increment(ref x);
                if (i > 450) { cts.Cancel(); }
                Thread.Sleep(Generate.RandomNumber(25, 75));
                cb.Add(i);
                return i;
            }, o =>
            {
                o.CancellationToken = cts.Token;
                o.CreationOptions = TaskCreationOptions.None;
            });
        });

        Assert.IsAssignableFrom<OperationCanceledException>(ae.InnerExceptions.FirstOrDefault(ex => ex.GetType().IsAssignableFrom(typeof(TaskCanceledException))));

        TestOutput.WriteLine(x.ToString());
        TestOutput.WriteLine($"Threads processed: {cb.Count}.");

        Assert.InRange(cb.Count, 200, 500); // most threads should have executed before cancellation
    }

    [Fact]
    public void WhileResult_ShouldRunConcurrent_LongRunning_SystemPartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = sbyte.MaxValue;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();

        var result = AdvancedParallelFactory.WhileResult(ic, () => ic.Count > 0, intProvider => intProvider.Dequeue(), i =>
        {
            Thread.Sleep(_longRunningTaskWaitTime);
            cb.Add(i);
            return i;
        }, o => o.CancellationToken = cts.Token);

        Assert.Equal(count, cb.Count);
        Assert.True(result.SequenceEqual(cb.OrderBy(i => i)), "result.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public void WhileResult_ShouldRunConcurrent_LongRunning_ExtremePartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 8192;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();

        var result = AdvancedParallelFactory.WhileResult(ic, () => ic.Count > 0, intProvider => intProvider.Dequeue(), i =>
        {
            Thread.Sleep(5);
            cb.Add(i);
            return i;
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.PartitionSize = MaxThreadCount;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(result.SequenceEqual(cb.OrderBy(i => i)), "result.SequenceEqual(cb.OrderBy(i => i))");
    }

    private static int MaxThreadCount => IsLinux ? 1024 : 4096;

    // The lifetimes of the methods that iterate over a sequence. Partitions have a size of three.

    [Theory]
    [InlineData("ForEach", 2, 2, 4)]
    [InlineData("ForEach", 3, 2, 6)]
    [InlineData("ForEach", 7, 4, 25)]
    [InlineData("ForEachResult", 2, 1, 2)]
    [InlineData("ForEachResult", 3, 1, 3)]
    [InlineData("ForEachResult", 7, 3, 18)]
    [InlineData("ForEachAsync", 2, 1, 2)]
    [InlineData("ForEachAsync", 3, 1, 3)]
    [InlineData("ForEachAsync", 7, 3, 18)]
    [InlineData("ForEachResultAsync", 2, 1, 2)]
    [InlineData("ForEachResultAsync", 3, 1, 3)]
    [InlineData("ForEachResultAsync", 7, 3, 18)]
    public async Task ForEach_ShouldEnumerateSourceOncePerPartition_WhenLifetimeIsNotSpecified(string family, int count, int expectedOpened, int expectedReads)
    {
        var source = new Source(count);

        var processed = await ProcessAsync(family, source, null, _ => { });

        Assert.Equal(Enumerable.Range(1, count), processed);
        Assert.Equal(expectedOpened, source.Opened); // ForEach ends with an empty partition, hence one more
        Assert.Equal(expectedOpened, source.Released);
        Assert.Equal(expectedReads, source.Reads);
    }

    [Theory]
    [InlineData("ForEach", 4)]
    [InlineData("ForEachResult", 3)]
    [InlineData("ForEachAsync", 3)]
    [InlineData("ForEachResultAsync", 3)]
    public async Task ForEach_ShouldEnumerateSourceOncePerPartition_UsingTransient(string family, int expectedOpened)
    {
        var source = new Source(7);

        var processed = await ProcessAsync(family, source, PartitionerLifetime.Transient, _ => { });

        Assert.Equal(Enumerable.Range(1, 7), processed);
        Assert.Equal(expectedOpened, source.Opened);
    }

    [Fact]
    public async Task ForEach_ShouldEnumerateSourceOncePerPartition_WhenOptionsAreNotSpecified()
    {
        var count = new AsyncWorkloadOptions().PartitionSize + 1; // two partitions

        var forEach = new Source(count);
        ParallelFactory.ForEach(forEach, _ => { });
        Assert.Equal(3, forEach.Opened); // ends with an empty partition

        var forEachResult = new Source(count);
        ParallelFactory.ForEachResult(forEachResult, i => i);
        Assert.Equal(2, forEachResult.Opened);

        var forEachAsync = new Source(count);
        await ParallelFactory.ForEachAsync(forEachAsync, (_, _) => Task.CompletedTask);
        Assert.Equal(2, forEachAsync.Opened);

        var forEachResultAsync = new Source(count);
        await ParallelFactory.ForEachResultAsync(forEachResultAsync, (i, _) => Task.FromResult(i));
        Assert.Equal(2, forEachResultAsync.Opened);
    }

    [Theory]
    [InlineData("ForEach", 0)]
    [InlineData("ForEach", 2)]
    [InlineData("ForEach", 3)]
    [InlineData("ForEach", 7)]
    [InlineData("ForEachResult", 0)]
    [InlineData("ForEachResult", 2)]
    [InlineData("ForEachResult", 3)]
    [InlineData("ForEachResult", 7)]
    [InlineData("ForEachAsync", 0)]
    [InlineData("ForEachAsync", 2)]
    [InlineData("ForEachAsync", 3)]
    [InlineData("ForEachAsync", 7)]
    [InlineData("ForEachResultAsync", 0)]
    [InlineData("ForEachResultAsync", 2)]
    [InlineData("ForEachResultAsync", 3)]
    [InlineData("ForEachResultAsync", 7)]
    public async Task ForEach_ShouldProcessEveryElement_WhenSourceCanOnlyBeEnumeratedOnce_UsingScoped(string family, int count)
    {
        var source = new Source(count) { IsEnumerableOnce = true };

        var processed = await ProcessAsync(family, source, PartitionerLifetime.Scoped, _ => { });

        Assert.Equal(Enumerable.Range(1, count), processed);
        Assert.Equal(1, source.Opened);
        Assert.Equal(1, source.Released);
        Assert.Equal(count, source.Reads);
    }

    [Theory] // the source holds a lock that is owned by a thread, and the workers need that lock
    [InlineData("ForEach", 2)]
    [InlineData("ForEach", 3)]
    [InlineData("ForEach", 7)]
    [InlineData("ForEachResult", 2)]
    [InlineData("ForEachResult", 3)]
    [InlineData("ForEachResult", 7)]
    [InlineData("ForEachAsync", 2)]
    [InlineData("ForEachAsync", 3)]
    [InlineData("ForEachAsync", 7)]
    [InlineData("ForEachResultAsync", 2)]
    [InlineData("ForEachResultAsync", 3)]
    [InlineData("ForEachResultAsync", 7)]
    public async Task ForEach_ShouldNotHoldLockOfSource_WhileWorkersAreExecuting_WhenLifetimeIsNotSpecified(string family, int count)
    {
        var gate = new object();

        var processed = await ProcessAsync(family, Locked(), null, _ =>
        {
            if (!Monitor.TryEnter(gate, TimeSpan.FromSeconds(5))) { throw new TimeoutException("The source holds its lock."); } // fails, instead of a deadlock
            Monitor.Exit(gate);
        });

        Assert.Equal(Enumerable.Range(1, count), processed);

        IEnumerable<int> Locked()
        {
            Monitor.Enter(gate);
            try
            {
                for (var i = 1; i <= count; i++) { yield return i; }
            }
            finally
            {
                Monitor.Exit(gate); // throws when a partition is not read, and released, by one thread
            }
        }
    }

    [Theory] // the documented limitation; a semaphore is used, as it is not owned by a thread
    [InlineData("ForEach")]
    [InlineData("ForEachResult")]
    [InlineData("ForEachAsync")]
    [InlineData("ForEachResultAsync")]
    public async Task ForEach_ShouldHoldLockOfSource_WhileWorkersOfFullPartitionAreExecuting_UsingScoped(string family)
    {
        using (var gate = new SemaphoreSlim(1, 1))
        {
            var available = new ConcurrentBag<bool>();

            await ProcessAsync(family, Locked(), PartitionerLifetime.Scoped, _ =>
            {
                var isAvailable = gate.Wait(0);
                if (isAvailable) { gate.Release(); }
                available.Add(isAvailable);
            });

            Assert.Equal(new[] { false, false, false }, available);
            Assert.Equal(1, gate.CurrentCount);

            IEnumerable<int> Locked()
            {
                gate.Wait();
                try
                {
                    for (var i = 1; i <= 3; i++) { yield return i; }
                }
                finally
                {
                    gate.Release();
                }
            }
        }
    }

    [Theory]
    [InlineData("ForEach", PartitionerLifetime.Transient)]
    [InlineData("ForEach", PartitionerLifetime.Scoped)]
    [InlineData("ForEachResult", PartitionerLifetime.Transient)]
    [InlineData("ForEachResult", PartitionerLifetime.Scoped)]
    [InlineData("ForEachAsync", PartitionerLifetime.Transient)]
    [InlineData("ForEachAsync", PartitionerLifetime.Scoped)]
    [InlineData("ForEachResultAsync", PartitionerLifetime.Transient)]
    [InlineData("ForEachResultAsync", PartitionerLifetime.Scoped)]
    public async Task ForEach_ShouldProcessFullPartition_WhenSourceFailsRightAfterIt(string family, PartitionerLifetime lifetime)
    {
        var processed = new ConcurrentBag<int>();
        var source = new Source(9) { FailsAt = 4 };

        var actual = await Assert.ThrowsAsync<IOException>(() => ProcessAsync(family, source, lifetime, processed.Add));

        Assert.Same(source.Failure, actual);
        Assert.Equal(new[] { 1, 2, 3 }, processed.OrderBy(i => i));
        Assert.Equal(source.Opened, source.Released);
    }

    [Theory] // every worker adds an element until the limit of the test is reached; only a loop that ends by itself stops before
    [InlineData("ForEach", PartitionerLifetime.Transient, 2, 20)]
    [InlineData("ForEach", PartitionerLifetime.Transient, 3, 20)]
    [InlineData("ForEach", PartitionerLifetime.Scoped, 2, 20)]
    [InlineData("ForEach", PartitionerLifetime.Scoped, 3, 20)]
    [InlineData("ForEachResult", PartitionerLifetime.Transient, 2, 2)]
    [InlineData("ForEachResult", PartitionerLifetime.Transient, 3, 3)]
    [InlineData("ForEachResult", PartitionerLifetime.Transient, 4, 20)] // more than one partition
    [InlineData("ForEachResult", PartitionerLifetime.Scoped, 2, 20)]
    [InlineData("ForEachResult", PartitionerLifetime.Scoped, 3, 20)]
    public async Task ForEach_ShouldEndByLifetime_WhenWorkersKeepAddingElementsToList(string family, PartitionerLifetime lifetime, int count, int expected)
    {
        const int limit = 20;
        var source = Enumerable.Range(1, count).ToList();

        var processed = await ProcessAsync(family, source, lifetime, _ =>
        {
            lock (source)
            {
                if (source.Count < limit) { source.Add(source.Count + 1); }
            }
        });

        Assert.Equal(Enumerable.Range(1, expected), processed);
    }

    [Theory]
    [InlineData("ForEach", 6)] // ends with an empty partition, hence the elements added by the last one are found
    [InlineData("ForEachResult", 3)] // the end was found while the partition was read
    public async Task ForEach_ShouldRetainOutcome_WhenWorkersAddElementsToForwardOnlyCollection_WhenLifetimeIsNotSpecified(string family, int expected)
    {
        var source = new LinkedList<int>(new[] { 1, 2, 3 });

        var processed = await ProcessAsync(family, source, null, i =>
        {
            lock (source)
            {
                if (source.Count < 6) { source.AddLast(source.Count + 1); }
            }
        });

        Assert.Equal(Enumerable.Range(1, expected), processed);
    }

    [Theory]
    [InlineData("ForEach")]
    [InlineData("ForEachResult")]
    public async Task ForEach_ShouldSurfaceException_WhenWorkersAddElementsToForwardOnlyCollection_UsingScoped(string family)
    {
        var source = new LinkedList<int>(new[] { 1, 2, 3 });
        var processed = new ConcurrentBag<int>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => ProcessAsync(family, source, PartitionerLifetime.Scoped, i =>
        {
            processed.Add(i);
            lock (source)
            {
                if (source.Count < 6) { source.AddLast(source.Count + 1); }
            }
        }));

        Assert.Equal(new[] { 1, 2, 3 }, processed.OrderBy(i => i));
    }

    [Theory]
    [InlineData("ForEach")]
    [InlineData("ForEachResult")]
    [InlineData("ForEachAsync")]
    [InlineData("ForEachResultAsync")]
    public async Task ForEach_ShouldThrowInvalidEnumArgumentException_WhenLifetimeIsInvalid(string family)
    {
        var source = new Source(3);

        await Assert.ThrowsAsync<InvalidEnumArgumentException>(() => ProcessAsync(family, source, (PartitionerLifetime)2, _ => { }));

        Assert.Equal(0, source.Opened);
    }

    [Fact]
    public void PartitionLifetime_ShouldBeTransient_WhenOptionsAreNotConfigured()
    {
        Assert.Equal(PartitionerLifetime.Transient, new AsyncWorkloadOptions().PartitionLifetime);
        Assert.Equal(PartitionerLifetime.Transient, new AsyncTaskFactoryOptions().PartitionLifetime);
        Assert.Equal("value", Assert.Throws<InvalidEnumArgumentException>(() => new AsyncWorkloadOptions { PartitionLifetime = (PartitionerLifetime)(-1) }).ParamName);
    }

    private static async Task<IEnumerable<int>> ProcessAsync(string family, IEnumerable<int> source, PartitionerLifetime? lifetime, Action<int> worker)
    {
        var processed = new ConcurrentBag<int>();
        switch (family)
        {
            case "ForEach":
                ParallelFactory.ForEach(source, i => Work(i), Setup);
                break;
            case "ForEachResult":
                ParallelFactory.ForEachResult(source, Work, Setup);
                break;
            case "ForEachAsync":
                await ParallelFactory.ForEachAsync(source, (i, ct) => Task.Run(() => Work(i), ct), Setup);
                break;
            case "ForEachResultAsync":
                await ParallelFactory.ForEachResultAsync(source, (i, ct) => Task.Run(() => Work(i), ct), Setup);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(family));
        }
        return processed.OrderBy(i => i).ToList();

        int Work(int i)
        {
            worker(i);
            processed.Add(i);
            return i;
        }

        void Setup(AsyncWorkloadOptions o)
        {
            o.PartitionSize = 3;
            if (lifetime.HasValue) { o.PartitionLifetime = lifetime.Value; }
        }
    }

    private sealed class Source : IEnumerable<int>
    {
        private readonly int _count;

        public Source(int count)
        {
            _count = count;
        }

        public bool IsEnumerableOnce { get; set; }

        public int FailsAt { get; set; }

        public IOException Failure { get; } = new IOException("The source is no longer available.");

        public int Opened { get; private set; }

        public int Released { get; private set; }

        public int Reads { get; private set; }

        public IEnumerator<int> GetEnumerator()
        {
            if (IsEnumerableOnce && Opened > 0) { throw new InvalidOperationException("The sequence can only be enumerated once."); }
            Opened++;
            try
            {
                for (var i = 1; i <= _count; i++)
                {
                    if (i == FailsAt) { throw Failure; }
                    Reads++;
                    yield return i;
                }
            }
            finally
            {
                Released++;
            }
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
