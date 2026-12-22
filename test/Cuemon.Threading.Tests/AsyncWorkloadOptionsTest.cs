using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Cuemon.Threading.Assets;
using Xunit;

namespace Cuemon.Threading;
/// <summary>
/// Verifies that every parallel loop honors <see cref="AsyncWorkloadOptions"/> in the same way.
/// </summary>
[Trait("Category", "Threading")]
public class AsyncWorkloadOptionsTest : Test
{
    public AsyncWorkloadOptionsTest(ITestOutputHelper output) : base(output)
    {
    }

    public static IEnumerable<object[]> GetVariants()
    {
        return LoopRunner.Variants.Select(variant => new object[] { variant });
    }

    public static IEnumerable<object[]> GetAsynchronousVariants()
    {
        return LoopRunner.Variants.Where(LoopRunner.IsAsynchronous).Select(variant => new object[] { variant });
    }

    public static IEnumerable<object[]> GetSynchronousVariants()
    {
        return LoopRunner.Variants.Where(variant => !LoopRunner.IsAsynchronous(variant)).Select(variant => new object[] { variant });
    }

    public static IEnumerable<object[]> GetVariantsWithSource()
    {
        return LoopRunner.Variants.Where(LoopRunner.HasSource).Select(variant => new object[] { variant });
    }

    [Fact]
    public void Ctor_ShouldHaveDefaultValues()
    {
        var sut = new AsyncWorkloadOptions();

        Assert.Equal(2 * Environment.ProcessorCount, sut.PartitionSize);
        Assert.Equal(0, sut.MaximumConcurrency);
        Assert.Equal(CancellationToken.None, sut.CancellationToken);
        sut.ValidateOptions();
    }

    [Theory]
    [MemberData(nameof(GetVariants))]
    public async Task PartitionSize_ShouldProcessEveryElementExactlyOnce(LoopVariant variant)
    {
        foreach (var count in new[] { 0, 1, 7, 8, 9, 50 })
        {
            foreach (var partitionSize in new[] { 1, 8, 50, int.MaxValue })
            {
                var processed = new ConcurrentBag<int>();

                var result = await LoopRunner.RunAsync(variant, count, (i, ct) =>
                {
                    processed.Add(i);
                    return Task.FromResult(-i);
                }, o => o.PartitionSize = partitionSize);

                Assert.Equal(Enumerable.Range(0, count), processed.OrderBy(i => i));
                if (result != null) { Assert.Equal(Enumerable.Range(0, count).Select(i => -i), result); }
            }
        }
    }

    [Theory]
    [MemberData(nameof(GetVariants))]
    public async Task PartitionSize_ShouldRunOnePartitionAtATime(LoopVariant variant)
    {
        const int partitionSize = 4;
        const int count = 12;
        var gauge = new ConcurrencyGauge();
        var partitions = Enumerable.Range(0, count / partitionSize).Select(_ => new Rendezvous(partitionSize)).ToList();

        await LoopRunner.RunAsync(variant, count, async (i, ct) =>
        {
            using (gauge.Enter())
            {
                await partitions[i / partitionSize].ArriveAsync().ConfigureAwait(false);
                await Task.Delay(25, CancellationToken.None).ConfigureAwait(false); // linger, so that a loop exceeding the limit is caught in the act
                return i;
            }
        }, o => o.PartitionSize = partitionSize);

        Assert.Equal(count, gauge.Total);
        Assert.Equal(partitionSize, gauge.Maximum);
    }

    [Theory]
    [MemberData(nameof(GetVariants))]
    public async Task PartitionSize_ShouldThrowArgumentException_WhenItCannotMakeProgress(LoopVariant variant)
    {
        foreach (var partitionSize in new[] { 0, -1 })
        {
            var processed = 0;

            var ex = await Assert.ThrowsAsync<ArgumentException>(() => LoopRunner.RunAsync(variant, 5, (i, ct) => Task.FromResult(Interlocked.Increment(ref processed)), o => o.PartitionSize = partitionSize));

            Assert.Equal("setup", ex.ParamName);
            Assert.IsType<InvalidOperationException>(ex.InnerException);
            Assert.Contains(nameof(AsyncWorkloadOptions.PartitionSize), ex.InnerException.Message);
            Assert.Equal(0, processed);
        }
    }

    [Theory]
    [MemberData(nameof(GetVariantsWithSource))]
    public async Task PartitionSize_ShouldConsumeSourceOnce_AndNoFasterThanOnePartitionAtATime(LoopVariant variant)
    {
        var source = new TrackingSequence(100);
        var processed = new ConcurrentBag<int>();
        var ahead = new ConcurrentBag<int>();

        await LoopRunner.RunAsync(variant, source, (i, ct) =>
        {
            ahead.Add(source.Reads - (i / 10 * 10));
            processed.Add(i);
            return Task.FromResult(i);
        }, o => o.PartitionSize = 10);

        Assert.Equal(Enumerable.Range(0, 100), processed.OrderBy(i => i));
        Assert.Equal(100, source.Reads);
        Assert.Equal(1, source.Disposals);
        Assert.False(source.WasReadConcurrently);
        Assert.All(ahead, reads => Assert.InRange(reads, 1, 10));
    }

    [Theory]
    [MemberData(nameof(GetVariantsWithSource))]
    public async Task CancellationToken_ShouldStopConsumingSource(LoopVariant variant)
    {
        using (var cts = new CancellationTokenSource())
        {
            var source = new TrackingSequence(100000); // in effect unbounded; the limit prevents a defect from hanging the test
            var processed = 0;

            var ex = await Assert.ThrowsAnyAsync<Exception>(() => LoopRunner.RunAsync(variant, source, (i, ct) =>
            {
                Interlocked.Increment(ref processed);
                if (i == 25) { cts.Cancel(); }
                return Task.FromResult(i);
            }, o =>
            {
                o.CancellationToken = cts.Token;
                o.PartitionSize = 10;
            }));

            AssertCanceled(variant, ex, cts.Token);
            Assert.InRange(processed, 21, 30);
            Assert.InRange(source.Reads, 26, 30);
            Assert.Equal(1, source.Disposals);
        }
    }

    [Theory]
    [MemberData(nameof(GetVariants))]
    public async Task CancellationToken_ShouldWaitForRunningWorkers(LoopVariant variant)
    {
        using (var cts = new CancellationTokenSource())
        {
            var gauge = new ConcurrencyGauge();
            var partition = new Rendezvous(4);

            var ex = await Assert.ThrowsAnyAsync<Exception>(() => LoopRunner.RunAsync(variant, 100, async (i, ct) =>
            {
                using (gauge.Enter())
                {
                    await partition.ArriveAsync().ConfigureAwait(false);
                    cts.Cancel();
                    await Task.Delay(50, CancellationToken.None).ConfigureAwait(false); // simulates a worker that does not observe cancellation
                    return i;
                }
            }, o =>
            {
                o.CancellationToken = cts.Token;
                o.PartitionSize = 4;
            }));

            AssertCanceled(variant, ex, cts.Token);
            Assert.Equal(0, gauge.Active);
            Assert.Equal(4, gauge.Total);
        }
    }

    [Theory]
    [MemberData(nameof(GetVariants))]
    public async Task CancellationToken_ShouldNotStartAnyWorker_WhenAlreadyCanceled(LoopVariant variant)
    {
        using (var cts = new CancellationTokenSource())
        {
            cts.Cancel();
            var processed = 0;

            var ex = await Assert.ThrowsAnyAsync<Exception>(() => LoopRunner.RunAsync(variant, 100, (i, ct) => Task.FromResult(Interlocked.Increment(ref processed)), o => o.CancellationToken = cts.Token));

            AssertCanceled(variant, ex, cts.Token);
            Assert.Equal(0, processed);
        }
    }

    [Theory]
    [MemberData(nameof(GetAsynchronousVariants))]
    public async Task Failure_ShouldSurfaceAfterRunningWorkersHaveCompleted_WhenWorkerThrowsSynchronously(LoopVariant variant)
    {
        var gauge = new ConcurrencyGauge();
        var gate = new Rendezvous(1);

        var task = LoopRunner.RunAsync(variant, 100, (i, ct) =>
        {
            if (i == 3) { throw new InvalidOperationException("3"); }
            return WorkAsync();

            async Task<int> WorkAsync()
            {
                using (gauge.Enter())
                {
                    await gate.WaitAsync().ConfigureAwait(false);
                    return i;
                }
            }
        }, o => o.PartitionSize = 10);

        await Task.WhenAny(task, Task.Delay(50));
        Assert.False(task.IsCompleted, "The loop completed while workers were still running.");
        await gate.ArriveAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => task);
        Assert.Equal("3", ex.Message);
        Assert.Equal(0, gauge.Active);
        Assert.Equal(3, gauge.Total);
    }

    [Theory]
    [InlineData(LoopVariant.ForEachAsync)]
    [InlineData(LoopVariant.ForEachResultAsync)]
    [InlineData(LoopVariant.WhileAsync)]
    [InlineData(LoopVariant.WhileResultAsync)]
    public async Task Failure_ShouldSurfaceAfterRunningWorkersHaveCompleted_WhenSourceFails(LoopVariant variant)
    {
        var source = new TrackingSequence(3, new IOException("source"));
        var gauge = new ConcurrencyGauge();
        var gate = new Rendezvous(1);

        var task = LoopRunner.RunAsync(variant, source, async (i, ct) =>
        {
            using (gauge.Enter())
            {
                await gate.WaitAsync().ConfigureAwait(false);
                return i;
            }
        }, o => o.PartitionSize = 10);

        await Task.WhenAny(task, Task.Delay(50));
        Assert.False(task.IsCompleted, "The loop completed while workers were still running.");
        await gate.ArriveAsync();

        await Assert.ThrowsAsync<IOException>(() => task);
        Assert.Equal(0, gauge.Active);
        Assert.Equal(3, gauge.Total);
        Assert.Equal(1, source.Disposals);
    }

    [Theory]
    [MemberData(nameof(GetAsynchronousVariants))]
    public async Task Failure_ShouldSurfaceOneFailure_AndNotStartAnotherPartition(LoopVariant variant)
    {
        var processed = 0;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => LoopRunner.RunAsync(variant, 100, async (i, ct) =>
        {
            Interlocked.Increment(ref processed);
            await Task.Delay(i == 1 ? 25 : 1, ct).ConfigureAwait(false);
            if (i == 1 || i == 3) { throw new InvalidOperationException(i.ToString()); }
            return i;
        }, o => o.PartitionSize = 5));

        Assert.Contains(ex.Message, new[] { "1", "3" });
        Assert.Equal(5, processed);
    }

    [Theory]
    [MemberData(nameof(GetAsynchronousVariants))]
    public async Task Failure_ShouldSurface_WhenWorkerReturnsNull(LoopVariant variant)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => LoopRunner.RunAsync(variant, 5, (i, ct) => null, o => o.PartitionSize = 2));
    }

    [Theory]
    [MemberData(nameof(GetSynchronousVariants))]
    public async Task Failure_ShouldAggregateEveryFailure_AndProcessRemainingElements(LoopVariant variant)
    {
        var processed = 0;

        var ex = await Assert.ThrowsAsync<AggregateException>(() => LoopRunner.RunAsync(variant, 30, (i, ct) =>
        {
            Interlocked.Increment(ref processed);
            if (i % 10 == 0) { throw new InvalidOperationException(i.ToString()); }
            return Task.FromResult(i);
        }, o => o.PartitionSize = 4));

        Assert.Equal(new[] { "0", "10", "20" }, ex.InnerExceptions.Select(inner => Assert.IsType<InvalidOperationException>(inner).Message).OrderBy(int.Parse));
        Assert.Equal(30, processed);
    }

    [Theory]
    [InlineData(LoopVariant.ForEach)]
    [InlineData(LoopVariant.ForEachResult)]
    [InlineData(LoopVariant.While)]
    [InlineData(LoopVariant.WhileResult)]
    public async Task Failure_ShouldNotLoseWorkerFailures_WhenSourceFails(LoopVariant variant)
    {
        var source = new TrackingSequence(5, new IOException("source"));
        await Assert.ThrowsAsync<IOException>(() => LoopRunner.RunAsync(variant, source, (i, ct) => Task.FromResult(i), o => o.PartitionSize = 2));
        Assert.Equal(1, source.Disposals);

        source = new TrackingSequence(5, new IOException("source"));
        var ex = await Assert.ThrowsAsync<AggregateException>(() => LoopRunner.RunAsync(variant, source, (i, ct) => throw new InvalidOperationException(i.ToString()), o => o.PartitionSize = 2));
        Assert.Single(ex.InnerExceptions.OfType<IOException>());
        Assert.NotEmpty(ex.InnerExceptions.OfType<InvalidOperationException>());
        Assert.Equal(1, source.Disposals);
    }

    [Theory]
    [MemberData(nameof(GetVariants))]
    public async Task MaximumConcurrency_ShouldProcessEveryElementExactlyOnce(LoopVariant variant)
    {
        foreach (var count in new[] { 0, 1, 7, 8, 9, 100 })
        {
            foreach (var maximumConcurrency in new[] { 1, 2, 8, 100, int.MaxValue })
            {
                var processed = new ConcurrentBag<int>();

                var result = await LoopRunner.RunAsync(variant, count, (i, ct) =>
                {
                    processed.Add(i);
                    return Task.FromResult(-i);
                }, o => o.MaximumConcurrency = maximumConcurrency);

                Assert.Equal(Enumerable.Range(0, count), processed.OrderBy(i => i));
                if (result != null) { Assert.Equal(Enumerable.Range(0, count).Select(i => -i), result); }
            }
        }
    }

    [Theory]
    [MemberData(nameof(GetVariants))]
    public async Task MaximumConcurrency_ShouldReachButNeverExceedLimit(LoopVariant variant)
    {
        const int maximumConcurrency = 4;
        var gauge = new ConcurrencyGauge();
        var full = new Rendezvous(maximumConcurrency);

        await LoopRunner.RunAsync(variant, 40, async (i, ct) =>
        {
            using (gauge.Enter())
            {
                await full.ArriveAsync().ConfigureAwait(false);
                await Task.Delay(i % 3 * 5, CancellationToken.None).ConfigureAwait(false);
                return i;
            }
        }, o => o.MaximumConcurrency = maximumConcurrency);

        Assert.Equal(40, gauge.Total);
        Assert.Equal(maximumConcurrency, gauge.Maximum);
    }

    [Theory]
    [MemberData(nameof(GetVariants))]
    public async Task MaximumConcurrency_ShouldNotLetSlowWorkerHoldBackRemainingElements(LoopVariant variant)
    {
        const int count = 50;
        var others = new Rendezvous(count - 1);

        var result = await LoopRunner.RunAsync(variant, count, async (i, ct) =>
        {
            if (i == 0) // completes last; a partition would wait forever for this element
            {
                await others.WaitAsync().ConfigureAwait(false);
            }
            else
            {
                await Task.Yield();
                _ = others.ArriveAsync();
            }
            return i;
        }, o => o.MaximumConcurrency = 2);

        Assert.True(others.IsComplete);
        if (result != null) { Assert.Equal(Enumerable.Range(0, count), result); }
    }

    [Theory]
    [MemberData(nameof(GetVariantsWithSource))]
    public async Task MaximumConcurrency_ShouldConsumeSourceOnce_AsWorkersBecomeAvailable(LoopVariant variant)
    {
        const int maximumConcurrency = 3;
        var source = new TrackingSequence(100);
        var gauge = new ConcurrencyGauge();
        var ahead = new ConcurrentBag<int>();

        await LoopRunner.RunAsync(variant, source, async (i, ct) =>
        {
            using (gauge.Enter())
            {
                ahead.Add(source.Reads - gauge.Total); // the total is read last; hence this never exceeds the actual number
                await Task.Yield();
                return i;
            }
        }, o => o.MaximumConcurrency = maximumConcurrency);

        Assert.Equal(100, source.Reads);
        Assert.Equal(1, source.Disposals);
        Assert.False(source.WasReadConcurrently);
        Assert.Equal(100, gauge.Total);
        Assert.True(ahead.Max() <= maximumConcurrency, "The source was read faster than the workers became available.");
    }

    [Theory]
    [MemberData(nameof(GetVariants))]
    public async Task MaximumConcurrency_ShouldProcessElementsInSequence_WhenLimitIsOne(LoopVariant variant)
    {
        var processed = new ConcurrentQueue<int>();

        await LoopRunner.RunAsync(variant, 20, async (i, ct) =>
        {
            await Task.Yield();
            processed.Enqueue(i);
            return i;
        }, o => o.MaximumConcurrency = 1);

        Assert.Equal(Enumerable.Range(0, 20), processed);
    }

    [Theory]
    [MemberData(nameof(GetVariants))]
    public async Task MaximumConcurrency_ShouldThrowArgumentException_WhenNegative(LoopVariant variant)
    {
        var processed = 0;

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => LoopRunner.RunAsync(variant, 5, (i, ct) => Task.FromResult(Interlocked.Increment(ref processed)), o => o.MaximumConcurrency = -1));

        Assert.Equal("setup", ex.ParamName);
        Assert.Contains(nameof(AsyncWorkloadOptions.MaximumConcurrency), Assert.IsType<InvalidOperationException>(ex.InnerException).Message);
        Assert.Equal(0, processed);
    }

    [Theory]
    [MemberData(nameof(GetVariantsWithSource))]
    public async Task MaximumConcurrency_ShouldStopConsumingSource_AndWaitForRunningWorkers_WhenCanceled(LoopVariant variant)
    {
        using (var cts = new CancellationTokenSource())
        {
            var source = new TrackingSequence(100000); // in effect unbounded; the limit prevents a defect from hanging the test
            var gauge = new ConcurrencyGauge();
            var full = new Rendezvous(4);

            var ex = await Assert.ThrowsAnyAsync<Exception>(() => LoopRunner.RunAsync(variant, source, async (i, ct) =>
            {
                using (gauge.Enter())
                {
                    await full.ArriveAsync().ConfigureAwait(false);
                    cts.Cancel();
                    await Task.Delay(50, CancellationToken.None).ConfigureAwait(false); // simulates a worker that does not observe cancellation
                    return i;
                }
            }, o =>
            {
                o.CancellationToken = cts.Token;
                o.MaximumConcurrency = 4;
            }));

            AssertCanceled(variant, ex, cts.Token);
            Assert.Equal(0, gauge.Active);
            Assert.Equal(4, gauge.Total);
            Assert.InRange(source.Reads, 4, 8);
            Assert.Equal(1, source.Disposals);
        }
    }

    [Theory]
    [MemberData(nameof(GetVariants))]
    public async Task MaximumConcurrency_ShouldNotStartAnyWorker_WhenAlreadyCanceled(LoopVariant variant)
    {
        using (var cts = new CancellationTokenSource())
        {
            cts.Cancel();
            var processed = 0;

            var ex = await Assert.ThrowsAnyAsync<Exception>(() => LoopRunner.RunAsync(variant, 100, (i, ct) => Task.FromResult(Interlocked.Increment(ref processed)), o =>
            {
                o.CancellationToken = cts.Token;
                o.MaximumConcurrency = 4;
            }));

            AssertCanceled(variant, ex, cts.Token);
            Assert.Equal(0, processed);
        }
    }

    [Theory]
    [MemberData(nameof(GetAsynchronousVariants))]
    public async Task MaximumConcurrency_ShouldSurfaceFailureAfterRunningWorkersHaveCompleted_AndStopSchedulingWork(LoopVariant variant)
    {
        var gauge = new ConcurrencyGauge();
        var full = new Rendezvous(4);
        var gate = new Rendezvous(1);

        var task = LoopRunner.RunAsync(variant, 100, async (i, ct) =>
        {
            using (gauge.Enter())
            {
                await full.ArriveAsync().ConfigureAwait(false);
                if (i == 1) { throw new InvalidOperationException("1"); }
                await gate.WaitAsync().ConfigureAwait(false);
                return i;
            }
        }, o => o.MaximumConcurrency = 4);

        await full.WaitAsync();
        await Task.WhenAny(task, Task.Delay(50));
        Assert.False(task.IsCompleted, "The loop completed while workers were still running.");
        await gate.ArriveAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => task);
        Assert.Equal("1", ex.Message);
        Assert.Equal(0, gauge.Active);
        Assert.Equal(4, gauge.Total);
    }

    [Theory]
    [MemberData(nameof(GetAsynchronousVariants))]
    public async Task MaximumConcurrency_ShouldPreferFailureOverCancellationItCaused(LoopVariant variant)
    {
        using (var cts = new CancellationTokenSource())
        {
            var full = new Rendezvous(4);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => LoopRunner.RunAsync(variant, 100, async (i, ct) =>
            {
                await full.ArriveAsync().ConfigureAwait(false);
                if (i != 2) { await Task.Delay(Timeout.Infinite, ct).ConfigureAwait(false); }
                cts.Cancel();
                await Task.Delay(25, CancellationToken.None).ConfigureAwait(false);
                throw new InvalidOperationException("root cause");
            }, o =>
            {
                o.CancellationToken = cts.Token;
                o.MaximumConcurrency = 4;
            }));

            Assert.Equal("root cause", ex.Message);
        }
    }

    [Theory]
    [MemberData(nameof(GetSynchronousVariants))]
    public async Task MaximumConcurrency_ShouldAggregateEveryFailure_AndProcessRemainingElements(LoopVariant variant)
    {
        var processed = 0;

        var ex = await Assert.ThrowsAsync<AggregateException>(() => LoopRunner.RunAsync(variant, 30, (i, ct) =>
        {
            Interlocked.Increment(ref processed);
            if (i % 10 == 0) { throw new InvalidOperationException(i.ToString()); }
            return Task.FromResult(i);
        }, o => o.MaximumConcurrency = 4));

        Assert.Equal(new[] { "0", "10", "20" }, ex.InnerExceptions.Select(inner => Assert.IsType<InvalidOperationException>(inner).Message).OrderBy(int.Parse));
        Assert.Equal(30, processed);
    }

    [Theory]
    [MemberData(nameof(GetVariantsWithSource))]
    public async Task MaximumConcurrency_ShouldSurfaceExceptionOfSource(LoopVariant variant)
    {
        var source = new TrackingSequence(5, new IOException("source"));
        var gauge = new ConcurrencyGauge();

        await Assert.ThrowsAsync<IOException>(() => LoopRunner.RunAsync(variant, source, async (i, ct) =>
        {
            using (gauge.Enter())
            {
                await Task.Delay(10, CancellationToken.None).ConfigureAwait(false);
                return i;
            }
        }, o => o.MaximumConcurrency = 3));

        Assert.Equal(0, gauge.Active);
        Assert.Equal(5, gauge.Total);
        Assert.Equal(1, source.Disposals);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Scheduler_ShouldSurfaceFailure_WhenWorkerCannotBeStarted(int maximumConcurrency)
    {
        var source = new TrackingSequence(1000);

        var ex = Assert.Throws<AggregateException>(() => ParallelFactory.ForEach(source, i => { }, o =>
        {
            o.MaximumConcurrency = maximumConcurrency;
            o.Scheduler = null;
        }));

        Assert.IsType<ArgumentNullException>(Assert.Single(ex.InnerExceptions));
        Assert.InRange(source.Reads, 0, new AsyncWorkloadOptions().PartitionSize);
        Assert.Equal(1, source.Disposals);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Scheduler_ShouldNotDeadlock_WhenItRunsWorkersOnCallingThreadOnly(int maximumConcurrency)
    {
        var processed = new ConcurrentBag<int>();
        var threads = new ConcurrentBag<int>();

        ParallelFactory.ForEach(Enumerable.Range(0, 20), i =>
        {
            processed.Add(i);
            threads.Add(Environment.CurrentManagedThreadId);
        }, o =>
        {
            o.PartitionSize = 5;
            o.MaximumConcurrency = maximumConcurrency;
            o.CreationOptions = TaskCreationOptions.None;
            o.Scheduler = new InlineOnlyTaskScheduler();
        });

        Assert.Equal(Enumerable.Range(0, 20), processed.OrderBy(i => i));
        Assert.Equal(Environment.CurrentManagedThreadId, Assert.Single(threads.Distinct()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(int.MaxValue)]
    public void Scheduler_ShouldHonorItsOwnConcurrencyLevel_WhenItRunsWorkersAsTheyAreQueued(int maximumConcurrency)
    {
        var processed = new List<int>();

        ParallelFactory.ForEach(Enumerable.Range(0, 50000), i => processed.Add(i), o =>
        {
            o.MaximumConcurrency = maximumConcurrency;
            o.CreationOptions = TaskCreationOptions.None;
            o.Scheduler = new CurrentThreadTaskScheduler();
        });

        Assert.Equal(Enumerable.Range(0, 50000), processed);
    }

    private sealed class CurrentThreadTaskScheduler : TaskScheduler
    {
        public override int MaximumConcurrencyLevel => 1;

        protected override IEnumerable<Task> GetScheduledTasks()
        {
            return Enumerable.Empty<Task>();
        }

        protected override void QueueTask(Task task)
        {
            TryExecuteTask(task);
        }

        protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
        {
            return TryExecuteTask(task);
        }
    }

    private sealed class InlineOnlyTaskScheduler : TaskScheduler // comparable to the scheduler of a UI thread that is occupied by the loop
    {
        protected override IEnumerable<Task> GetScheduledTasks()
        {
            return Enumerable.Empty<Task>();
        }

        protected override void QueueTask(Task task)
        {
        }

        protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
        {
            return TryExecuteTask(task);
        }
    }

    private static void AssertCanceled(LoopVariant variant, Exception exception, CancellationToken expected)
    {
        var actual = LoopRunner.IsAsynchronous(variant) ? exception : Assert.Single(Assert.IsType<AggregateException>(exception).InnerExceptions);
        Assert.Equal(expected, Assert.IsAssignableFrom<OperationCanceledException>(actual).CancellationToken);
    }
}
