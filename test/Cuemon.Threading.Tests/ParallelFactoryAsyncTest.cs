using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Cuemon.Extensions.Collections.Generic;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Threading;
[Trait("Category", "Threading")]
public class ParallelFactoryAsyncTest : Test
{
    private static readonly bool IsLinux = RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
    private readonly TimeSpan _maxAllowedTestTime = TimeSpan.FromMinutes(1);
    private readonly TimeSpan _longRunningTaskWaitTime = RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ? TimeSpan.FromMilliseconds(1) : TimeSpan.FromMilliseconds(10);

    public ParallelFactoryAsyncTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task ForAsync_ShouldRunConcurrent()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 1000;
        var expected = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        await ParallelFactory.ForAsync(0, count, async (i, ct) =>
        {
            await Task.Delay(50, ct);
            cb.Add(i);
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.PartitionSize = 64;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(expected.SequenceEqual(cb.OrderBy(i => i)), "expected.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public async Task ForAsync_ShouldRunConcurrent_IgniteCancellation()
    {
        var count = 1000;
        var cb = new ConcurrentBag<int>();
        var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await ParallelFactory.ForAsync(0, count, async (i, ct) =>
            {
                if (i > 450) { cts.Cancel(); }
                await Task.Delay(Generate.RandomNumber(25, 75), ct);
                cb.Add(i);
            }, o => o.CancellationToken = cts.Token);
        });

        TestOutput.WriteLine($"Threads processed: {cb.Count}.");

        Assert.InRange(cb.Count, 200, 500); // most threads should have executed before cancellation
    }

    [Fact]
    public async Task ForAsync_ShouldRunConcurrent_LongRunning_SystemPartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = sbyte.MaxValue;
        var expected = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        await ParallelFactory.ForAsync(0, count, async (i, ct) =>
        {
            await Task.Delay(_longRunningTaskWaitTime, ct);
            cb.Add(i);
        }, o => o.CancellationToken = cts.Token);

        Assert.Equal(count, cb.Count);
        Assert.True(expected.SequenceEqual(cb.OrderBy(i => i)), "expected.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public async Task ForAsync_ShouldRunConcurrent_LongRunning_ExtremePartition()
    {
        var count = 8192;
        var expected = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        await ParallelFactory.ForAsync(0, count, async (i, ct) =>
        {
            await Task.Delay(5, ct);
            cb.Add(i);
        }, o => o.PartitionSize = MaxThreadCount);

        Assert.Equal(count, cb.Count);
        Assert.True(expected.SequenceEqual(cb.OrderBy(i => i)), "expected.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public async Task ForResultAsync_ShouldRunConcurrent()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 1000;
        var cb = new ConcurrentBag<int>();

        var result = await ParallelFactory.ForResultAsync(0, count, async (i, ct) =>
        {
            await Task.Delay(50, ct);
            cb.Add(i);
            return i;
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.PartitionSize = 64;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(result.SequenceEqual(cb.OrderBy(i => i)), "result.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public async Task ForResultAsync_ShouldRunConcurrent_IgniteCancellation()
    {
        var count = 1000;
        var cb = new ConcurrentBag<int>();
        var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await ParallelFactory.ForResultAsync(0, count, async (i, ct) =>
            {
                if (i > 450) { cts.Cancel(); }
                await Task.Delay(Generate.RandomNumber(25, 75), ct);
                cb.Add(i);
                return i;
            }, o => o.CancellationToken = cts.Token);
        });

        TestOutput.WriteLine($"Threads processed: {cb.Count}.");

        Assert.InRange(cb.Count, 200, 500); // most threads should have executed before cancellation
    }

    [Fact]
    public async Task ForResultAsync_ShouldRunConcurrent_LongRunning_SystemPartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = sbyte.MaxValue;
        var cb = new ConcurrentBag<int>();

        var result = await ParallelFactory.ForResultAsync(0, count, async (i, ct) =>
        {
            await Task.Delay(_longRunningTaskWaitTime, ct);
            cb.Add(i);
            return i;
        }, o => o.CancellationToken = cts.Token);

        Assert.Equal(count, cb.Count);
        Assert.True(result.SequenceEqual(cb.OrderBy(i => i)), "result.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public async Task ForResultAsync_ShouldRunConcurrent_LongRunning_ExtremePartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 8192;
        var cb = new ConcurrentBag<int>();

        var result = await ParallelFactory.ForResultAsync(0, count, async (i, ct) =>
        {
            await Task.Delay(5, ct);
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
    public async Task ForEachAsync_ShouldRunConcurrent()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 1000;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        await ParallelFactory.ForEachAsync(ic, async (i, ct) =>
        {
            await Task.Delay(50, ct);
            cb.Add(i);
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.PartitionSize = 64;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(ic.SequenceEqual(cb.OrderBy(i => i)), "ic.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public async Task ForEachAsync_ShouldRunConcurrent_IgniteCancellation()
    {
        var count = 1000;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();
        var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await ParallelFactory.ForEachAsync(ic, async (i, ct) =>
            {
                if (i > 450) { cts.Cancel(); }
                await Task.Delay(Generate.RandomNumber(25, 75), ct);
                cb.Add(i);
            }, o => o.CancellationToken = cts.Token);
        });

        TestOutput.WriteLine($"Threads processed: {cb.Count}.");

        Assert.InRange(cb.Count, 200, 500); // most threads should have executed before cancellation
    }

    [Fact]
    public async Task ForEachAsync_ShouldRunConcurrent_LongRunning_SystemPartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = sbyte.MaxValue;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        await ParallelFactory.ForEachAsync(ic, async (i, ct) =>
        {
            await Task.Delay(_longRunningTaskWaitTime, ct);
            cb.Add(i);
        }, o => o.CancellationToken = cts.Token);

        Assert.Equal(count, cb.Count);
        Assert.True(ic.SequenceEqual(cb.OrderBy(i => i)), "ic.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public async Task ForEachAsync_ShouldRunConcurrent_LongRunning_ExtremePartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 8192;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        await ParallelFactory.ForEachAsync(ic, async (i, ct) =>
        {
            await Task.Delay(5, ct);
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
    public async Task ForEachResultAsync_ShouldRunConcurrent()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 1000;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        var result = await ParallelFactory.ForEachResultAsync(ic, async (i, ct) =>
        {
            await Task.Delay(50, ct);
            cb.Add(i);
            return i;
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.PartitionSize = 64;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(result.SequenceEqual(cb.OrderBy(i => i)), "result.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public async Task ForEachResultAsync_ShouldRunConcurrent_IgniteCancellation()
    {
        var count = 1000;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();
        var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await ParallelFactory.ForEachResultAsync(ic, async (i, ct) =>
            {
                if (i > 450) { cts.Cancel(); }
                await Task.Delay(Generate.RandomNumber(25, 75), ct);
                cb.Add(i);
                return i;
            }, o => o.CancellationToken = cts.Token);
        });

        TestOutput.WriteLine($"Threads processed: {cb.Count}.");

        Assert.InRange(cb.Count, 200, 500); // most threads should have executed before cancellation
    }

    [Fact]
    public async Task ForEachResultAsync_ShouldRunConcurrent_LongRunning_SystemPartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = sbyte.MaxValue;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        var result = await ParallelFactory.ForEachResultAsync(ic, async (i, ct) =>
        {
            await Task.Delay(_longRunningTaskWaitTime, ct);
            cb.Add(i);
            return i;
        }, o => o.CancellationToken = cts.Token);

        Assert.Equal(count, cb.Count);
        Assert.True(result.SequenceEqual(cb.OrderBy(i => i)), "result.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public async Task ForEachResultAsync_ShouldRunConcurrent_LongRunning_ExtremePartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 8192;
        var ic = Generate.RangeOf(count, i => i);
        var cb = new ConcurrentBag<int>();

        var result = await ParallelFactory.ForEachResultAsync(ic, async (i, ct) =>
        {
            await Task.Delay(5, ct);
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
    public async Task WhileAsync_ShouldRunConcurrent()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 1000;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();

        await AdvancedParallelFactory.WhileAsync(ic, () => Task.FromResult(ic.Count > 0), intProvider => intProvider.Dequeue(), async (i, ct) =>
        {
            await Task.Delay(50, ct);
            cb.Add(i);
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.PartitionSize = 64;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(expected.SequenceEqual(cb.OrderBy(i => i)), "expected.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public async Task WhileAsync_ShouldRunConcurrent_IgniteCancellation()
    {
        var count = 1000;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();
        var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await AdvancedParallelFactory.WhileAsync(ic, () => Task.FromResult(ic.Count > 0), intProvider => intProvider.Dequeue(), async (i, ct) =>
            {
                if (i > 450) { cts.Cancel(); }
                await Task.Delay(Generate.RandomNumber(25, 75), ct);
                cb.Add(i);
            }, o => o.CancellationToken = cts.Token);
        });

        TestOutput.WriteLine($"Threads processed: {cb.Count}.");

        Assert.InRange(cb.Count, 200, 500); // most threads should have executed before cancellation
    }

    [Fact]
    public async Task WhileAsync_ShouldRunConcurrent_LongRunning_SystemPartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = sbyte.MaxValue;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();

        await AdvancedParallelFactory.WhileAsync(ic, () => Task.FromResult(ic.Count > 0), intProvider => intProvider.Dequeue(), async (i, ct) =>
        {
            await Task.Delay(_longRunningTaskWaitTime, ct);
            cb.Add(i);
        }, o => o.CancellationToken = cts.Token);

        Assert.Equal(count, cb.Count);
        Assert.True(expected.SequenceEqual(cb.OrderBy(i => i)), "expected.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public async Task WhileAsync_ShouldRunConcurrent_LongRunning_ExtremePartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 8192;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();

        await AdvancedParallelFactory.WhileAsync(ic, () => Task.FromResult(ic.Count > 0), intProvider => intProvider.Dequeue(), async (i, ct) =>
        {
            await Task.Delay(5, ct);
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
    public async Task WhileResultAsync_ShouldRunConcurrent()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 1000;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();

        var result = await AdvancedParallelFactory.WhileResultAsync(ic, () => Task.FromResult(ic.Count > 0), intProvider => intProvider.Dequeue(), async (i, ct) =>
        {
            await Task.Delay(50, ct);
            cb.Add(i);
            return i;
        }, o =>
        {
            o.CancellationToken = cts.Token;
            o.PartitionSize = 64;
        });

        Assert.Equal(count, cb.Count);
        Assert.True(result.SequenceEqual(cb.OrderBy(i => i)), "result.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public async Task WhileResultAsync_ShouldRunConcurrent_IgniteCancellation()
    {
        var count = 1000;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();
        var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await AdvancedParallelFactory.WhileResultAsync(ic, () => Task.FromResult(ic.Count > 0), intProvider => intProvider.Dequeue(), async (i, ct) =>
            {
                if (i > 450) { cts.Cancel(); }
                await Task.Delay(Generate.RandomNumber(25, 75), ct);
                cb.Add(i);
                return i;
            }, o => o.CancellationToken = cts.Token);
        });

        TestOutput.WriteLine($"Threads processed: {cb.Count}.");

        Assert.InRange(cb.Count, 200, 500); // most threads should have executed before cancellation
    }

    [Fact]
    public async Task WhileResultAsync_ShouldRunConcurrent_LongRunning_SystemPartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = sbyte.MaxValue;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();

        var result = await AdvancedParallelFactory.WhileResultAsync(ic, () => Task.FromResult(ic.Count > 0), intProvider => intProvider.Dequeue(), async (i, ct) =>
        {
            await Task.Delay(_longRunningTaskWaitTime, ct);
            cb.Add(i);
            return i;
        }, o => o.CancellationToken = cts.Token);

        Assert.Equal(count, cb.Count);
        Assert.True(result.SequenceEqual(cb.OrderBy(i => i)), "result.SequenceEqual(cb.OrderBy(i => i))");
    }

    [Fact]
    public async Task WhileResultAsync_ShouldRunConcurrent_LongRunning_ExtremePartition()
    {
        var cts = new CancellationTokenSource(_maxAllowedTestTime);
        var count = 8192;
        var expected = Generate.RangeOf(count, i => i);
        var ic = new Queue<int>(expected);
        var cb = new ConcurrentBag<int>();

        var result = await AdvancedParallelFactory.WhileResultAsync(ic, () => Task.FromResult(ic.Count > 0), intProvider => intProvider.Dequeue(), async (i, ct) =>
        {
            await Task.Delay(5, ct);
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ForEachAsync_ShouldReleaseSourceOnce_WhenWorkerFails(bool synchronously)
    {
        var source = new TrackingEnumerable(10);
        var expected = new FormatException();

        var actual = await Assert.ThrowsAsync<FormatException>(() => ParallelFactory.ForEachAsync(source, (i, ct) => synchronously ? throw expected : Task.FromException(expected), o => o.PartitionSize = 3));

        Assert.Same(expected, actual);
        Assert.Equal(1, source.EnumeratorCount);
        Assert.Equal(1, source.DisposedCount);
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 1)]
    public async Task ForEachAsync_ShouldNotReadFurther_WhenWorkerFails(bool synchronously, int expectedReadCount)
    {
        var source = new TrackingEnumerable(10);
        var expected = new FormatException();

        await Assert.ThrowsAsync<FormatException>(() => ParallelFactory.ForEachAsync(source, (i, ct) => synchronously ? throw expected : Task.FromException(expected), o => o.PartitionSize = 3));

        Assert.Equal(expectedReadCount, source.ReadCount);
    }

    [Fact]
    public async Task ForEachAsync_ShouldReleaseSourceOnce_WhenCanceled()
    {
        using (var cts = new CancellationTokenSource())
        {
            var source = new TrackingEnumerable(10);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ParallelFactory.ForEachAsync(source, (i, ct) =>
            {
                cts.Cancel();
                return Task.FromCanceled(ct);
            }, o =>
            {
                o.CancellationToken = cts.Token;
                o.PartitionSize = 3;
            }));

            Assert.Equal(1, source.EnumeratorCount);
            Assert.Equal(1, source.DisposedCount);
        }
    }

    [Fact]
    public async Task ForEachAsync_ShouldKeepSourceUntilWorkersHaveCompleted_AndReleaseItOnce()
    {
        var source = new TrackingEnumerable(5);
        var gate = new TaskCompletionSource<bool>();

        var sut = ParallelFactory.ForEachAsync(source, (i, ct) => gate.Task, o => o.PartitionSize = 3);

        Assert.False(sut.IsCompleted);
        Assert.Equal(3, source.ReadCount);
        Assert.Equal(0, source.DisposedCount);

        gate.SetResult(true);
        await sut;

        Assert.Equal(5, source.ReadCount);
        Assert.Equal(1, source.EnumeratorCount);
        Assert.Equal(1, source.DisposedCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ForEachResultAsync_ShouldReleaseSourceOnce_WhenWorkerFails(bool synchronously)
    {
        var source = new TrackingEnumerable(10);
        var expected = new FormatException();

        var actual = await Assert.ThrowsAsync<FormatException>(() => ParallelFactory.ForEachResultAsync<int, int>(source, (i, ct) => synchronously ? throw expected : Task.FromException<int>(expected), o => o.PartitionSize = 3));

        Assert.Same(expected, actual);
        Assert.Equal(1, source.EnumeratorCount);
        Assert.Equal(1, source.DisposedCount);
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 1)]
    public async Task ForEachResultAsync_ShouldNotReadFurther_WhenWorkerFails(bool synchronously, int expectedReadCount)
    {
        var source = new TrackingEnumerable(10);
        var expected = new FormatException();

        await Assert.ThrowsAsync<FormatException>(() => ParallelFactory.ForEachResultAsync<int, int>(source, (i, ct) => synchronously ? throw expected : Task.FromException<int>(expected), o => o.PartitionSize = 3));

        Assert.Equal(expectedReadCount, source.ReadCount);
    }

    [Fact]
    public async Task ForEachResultAsync_ShouldReleaseSourceOnce_WhenCanceled()
    {
        using (var cts = new CancellationTokenSource())
        {
            var source = new TrackingEnumerable(10);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ParallelFactory.ForEachResultAsync<int, int>(source, (i, ct) =>
            {
                cts.Cancel();
                return Task.FromCanceled<int>(ct);
            }, o =>
            {
                o.CancellationToken = cts.Token;
                o.PartitionSize = 3;
            }));

            Assert.Equal(1, source.EnumeratorCount);
            Assert.Equal(1, source.DisposedCount);
        }
    }

    [Fact]
    public async Task ForEachResultAsync_ShouldKeepSourceUntilWorkersHaveCompleted_AndReleaseItOnce()
    {
        var source = new TrackingEnumerable(5);
        var gate = new TaskCompletionSource<int>();

        var sut = ParallelFactory.ForEachResultAsync<int, int>(source, (i, ct) => gate.Task, o => o.PartitionSize = 3);

        Assert.False(sut.IsCompleted);
        Assert.Equal(3, source.ReadCount);
        Assert.Equal(0, source.DisposedCount);

        gate.SetResult(0);
        await sut;

        Assert.Equal(5, source.ReadCount);
        Assert.Equal(1, source.EnumeratorCount);
        Assert.Equal(1, source.DisposedCount);
    }

    private sealed class TrackingEnumerable : IEnumerable<int>
    {
        private readonly int _count;

        public TrackingEnumerable(int count)
        {
            _count = count;
        }

        public int EnumeratorCount { get; private set; }

        public int ReadCount { get; private set; }

        public int DisposedCount { get; private set; }

        public IEnumerator<int> GetEnumerator()
        {
            EnumeratorCount++;
            return new TrackingEnumerator(this);
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        private sealed class TrackingEnumerator : IEnumerator<int>
        {
            private readonly TrackingEnumerable _owner;

            public TrackingEnumerator(TrackingEnumerable owner)
            {
                _owner = owner;
            }

            public int Current { get; private set; } = -1;

            object IEnumerator.Current => Current;

            public bool MoveNext()
            {
                if (Current + 1 >= _owner._count) { return false; }
                Current++;
                _owner.ReadCount++;
                return true;
            }

            public void Reset()
            {
                throw new NotSupportedException();
            }

            public void Dispose()
            {
                _owner.DisposedCount++;
            }
        }
    }
}
