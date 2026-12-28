using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Collections.Generic;
public class PartitionerEnumerableTest : Test
{
    public PartitionerEnumerableTest(ITestOutputHelper output) : base(output)
    {
    }

    public static IEnumerable<object[]> GetPartitionLayouts()
    {
        yield return new object[] { 0, 3, new[] { 0 } };
        yield return new object[] { 1, 3, new[] { 1 } };
        yield return new object[] { 1, 1, new[] { 1 } };
        yield return new object[] { 2, 3, new[] { 2 } };
        yield return new object[] { 3, 3, new[] { 3 } };
        yield return new object[] { 4, 3, new[] { 3, 1 } };
        yield return new object[] { 9, 3, new[] { 3, 3, 3 } };
        yield return new object[] { 10, 3, new[] { 3, 3, 3, 1 } };
        yield return new object[] { 10, int.MaxValue, new[] { 10 } };
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(10)]
    [InlineData(99)]
    [InlineData(100)]
    [InlineData(101)]
    public void GetEnumerator_ShouldYieldEveryElementExactlyOnce_WhenSourceIsDestructive(int partitionSize)
    {
        var source = new Queue<int>(Enumerable.Range(0, 100));
        var sut = new PartitionerEnumerable<int>(Drain(source), partitionSize);

        var actual = ReadPartitions(sut).SelectMany(partition => partition).ToList();

        Assert.Equal(Enumerable.Range(0, 100), actual);
        Assert.Equal(100, sut.IteratedCount);
        Assert.Empty(source);
    }

    [Theory]
    [MemberData(nameof(GetPartitionLayouts))]
    public void GetEnumerator_ShouldHonorPartitionBoundaries_WhenSourceIsForwardOnly(int count, int partitionSize, int[] expected)
    {
        AssertLayout(new PartitionerEnumerable<int>(Enumerate(count), partitionSize), count, expected);
        AssertLayout(new PartitionerEnumerable<int>(new HashSet<int>(Enumerable.Range(0, count)), partitionSize), count, expected);
    }

    [Theory]
    [MemberData(nameof(GetPartitionLayouts))]
    public void GetEnumerator_ShouldHonorPartitionBoundaries_WhenSourceHasRandomAccess(int count, int partitionSize, int[] expected)
    {
        AssertLayout(new PartitionerEnumerable<int>(Enumerable.Range(0, count).ToArray(), partitionSize), count, expected);
        AssertLayout(new PartitionerEnumerable<int>(Enumerable.Range(0, count).ToList(), partitionSize), count, expected);
    }

    [Fact]
    public void GetEnumerator_ShouldReadEachElementOnce_WhenIteratingEveryPartition()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(0, 1000));
        var sut = new PartitionerEnumerable<int>(source, 10);

        var actual = ReadPartitions(sut).SelectMany(partition => partition).ToList();

        Assert.Equal(Enumerable.Range(0, 1000), actual);
        Assert.Equal(1000, source.ReadCount);
        Assert.Equal(1, source.EnumeratorCount);
        Assert.Equal(1, source.DisposedCount);
    }

    [Fact]
    public void GetEnumerator_ShouldNotTouchSource_UntilFirstElementIsRequested()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(0, 10));
        var sut = new PartitionerEnumerable<int>(source, 3);

        using (var partition = sut.GetEnumerator())
        {
            Assert.Equal(0, source.EnumeratorCount);
            Assert.True(partition.MoveNext());
            Assert.Equal(1, source.ReadCount);
        }
    }

    [Fact]
    public void GetEnumerator_ShouldReadNoFurtherThanItsPartition_WhenSequenceIsUnbounded()
    {
        var source = new TrackingEnumerable<int>(EnumerateForever());
        var sut = new PartitionerEnumerable<int>(source, 4);

        Assert.Equal(new[] { 0, 1, 2, 3 }, sut.ToArray());
        Assert.Equal(4, source.ReadCount);
        Assert.Equal(new[] { 4, 5, 6, 7 }, sut.ToArray());
        Assert.Equal(8, source.ReadCount);
        Assert.Equal(8, sut.IteratedCount);
    }

    [Fact]
    public void GetEnumerator_ShouldReduceSourceByPartitionSizeOnly_WhenRemainingPartitionsAreAbandoned()
    {
        var source = new Queue<int>(Enumerable.Range(0, 10));
        var sut = new PartitionerEnumerable<int>(Drain(source), 3);

        Assert.Equal(new[] { 0, 1, 2 }, sut.ToArray());
        Assert.Equal(new[] { 3, 4, 5, 6, 7, 8, 9 }, source);
    }

    [Fact]
    public void HasPartitions_ShouldNotTouchSource_UntilFirstIteration()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(0, 10));
        var sut = new PartitionerEnumerable<int>(source, 3);

        Assert.True(sut.HasPartitions);
        Assert.Equal(0, source.EnumeratorCount);
    }

    [Fact]
    public void HasPartitions_ShouldReadNoMoreThanOneElementAhead_WhenReadRepeatedly()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(0, 5));
        var sut = new PartitionerEnumerable<int>(source, 3);

        Assert.Equal(new[] { 0, 1, 2 }, sut.ToArray());
        for (var i = 0; i < 10; i++)
        {
            Assert.True(sut.HasPartitions);
            Assert.Equal(4, source.ReadCount);
            Assert.Equal(3, sut.IteratedCount); // the element that was read ahead has not been delivered
        }

        Assert.Equal(new[] { 3, 4 }, sut.ToArray());
        for (var i = 0; i < 10; i++) { Assert.False(sut.HasPartitions); }
        Assert.Equal(5, sut.IteratedCount);
        Assert.Equal(5, source.ReadCount);
        Assert.Equal(1, source.EnumeratorCount);
    }

    [Fact]
    public void HasPartitions_ShouldBeFalse_WhenIterationWasStoppedAtLastElement()
    {
        foreach (var source in new IEnumerable<int>[] { Enumerate(3), Enumerable.Range(0, 3).ToList() })
        {
            var sut = new PartitionerEnumerable<int>(source, 3);

            foreach (var element in sut)
            {
                if (element == 2) { break; }
            }

            Assert.Equal(3, sut.IteratedCount);
            Assert.False(sut.HasPartitions);
        }
    }

    [Fact]
    public void HasPartitions_ShouldSurfaceException_WhenSourceFailsRightAfterFullPartition()
    {
        var source = new TrackingEnumerable<int>(Fail(3));
        var sut = new PartitionerEnumerable<int>(source, 3);

        Assert.Equal(new[] { 0, 1, 2 }, sut.ToArray()); // the failure does not belong to this partition
        Assert.Equal(0, source.DisposedCount);
        Assert.Throws<IOException>(() => sut.HasPartitions);

        Assert.Equal(1, source.DisposedCount);
        Assert.False(sut.HasPartitions);
        Assert.Empty(sut);
        Assert.Equal(3, sut.IteratedCount);
    }

    [Fact]
    public void GetEnumerator_ShouldResumeWhereIterationWasAbandoned()
    {
        foreach (var source in new IEnumerable<int>[] { Enumerate(6), Enumerable.Range(0, 6).ToList() })
        {
            var sut = new PartitionerEnumerable<int>(source, 3);

            foreach (var element in sut)
            {
                if (element == 1) { break; }
            }

            Assert.Equal(2, sut.IteratedCount);
            Assert.Equal(new[] { 2, 3, 4 }, sut.ToArray());
            Assert.True(sut.HasPartitions);
            Assert.Equal(new[] { 5 }, sut.ToArray());
            Assert.False(sut.HasPartitions);
        }
    }

    [Fact]
    public void GetEnumerator_ShouldNotConsumeSource_WhenMovedBeyondEndOfPartition()
    {
        foreach (var source in new IEnumerable<int>[] { Enumerate(10), Enumerable.Range(0, 10).ToList() })
        {
            var sut = new PartitionerEnumerable<int>(source, 3);

            using (var partition = sut.GetEnumerator())
            {
                while (partition.MoveNext()) { }
                for (var i = 0; i < 10; i++) { Assert.False(partition.MoveNext()); }
            }

            Assert.Equal(3, sut.IteratedCount);
            Assert.True(sut.HasPartitions);
            Assert.Equal(new[] { 3, 4, 5 }, sut.ToArray());
        }
    }

    [Fact]
    public void GetEnumerator_ShouldYieldEachElementOnce_WhenEnumeratorsAreInterleaved()
    {
        foreach (var source in new IEnumerable<int>[] { Enumerate(4), Enumerable.Range(0, 4).ToList() })
        {
            var sut = new PartitionerEnumerable<int>(source, 2);
            using (var x = sut.GetEnumerator())
            using (var y = sut.GetEnumerator())
            {
                Assert.True(x.MoveNext());
                Assert.True(y.MoveNext());
                Assert.Equal(0, x.Current);
                Assert.Equal(1, y.Current);
                Assert.True(x.MoveNext());
                Assert.True(y.MoveNext());
                Assert.Equal(2, x.Current);
                Assert.Equal(3, ((IEnumerator)y).Current);
            }
            Assert.Equal(4, sut.IteratedCount);
        }
    }

    [Fact]
    public void GetEnumerator_ShouldIncludeElementsAddedBetweenPartitions_WhenSourceHasRandomAccess()
    {
        var source = new List<int> { 0, 1, 2 };
        var sut = new PartitionerEnumerable<int>(source, 2);

        Assert.Equal(new[] { 0, 1 }, sut.ToArray());
        source.Add(3);
        source.Add(4);

        Assert.Equal(new[] { 2, 3 }, sut.ToArray());
        Assert.Equal(new[] { 4 }, sut.ToArray());
        Assert.False(sut.HasPartitions);
    }

    [Fact]
    public void GetEnumerator_ShouldEndGracefully_WhenSourceWithRandomAccessHasShrunk()
    {
        var source = new List<int> { 0, 1, 2, 3, 4 };
        var sut = new PartitionerEnumerable<int>(source, 3);

        Assert.Equal(new[] { 0, 1, 2 }, sut.ToArray());
        source.RemoveRange(1, 4);

        Assert.False(sut.HasPartitions);
        Assert.Empty(sut);
    }

    [Fact]
    public void GetEnumerator_ShouldSurfaceException_WhenForwardOnlyCollectionIsModifiedBetweenPartitions()
    {
        var source = new HashSet<int> { 0, 1, 2 };
        var sut = new PartitionerEnumerable<int>(source, 2);

        Assert.Equal(2, sut.ToArray().Length);
        source.Add(3);

        Assert.Throws<InvalidOperationException>(() => sut.ToArray());
    }

    [Fact]
    public void GetEnumerator_ShouldDisposeSourceAndSurfaceException_WhenSourceFails()
    {
        var source = new TrackingEnumerable<int>(Fail(4));
        var sut = new PartitionerEnumerable<int>(source, 3);

        Assert.Equal(new[] { 0, 1, 2 }, sut.ToArray());
        var actual = new List<int>();
        Assert.Throws<IOException>(() => { foreach (var element in sut) { actual.Add(element); } });

        Assert.Equal(new[] { 3 }, actual);
        Assert.Equal(1, source.DisposedCount);
        Assert.False(sut.HasPartitions);
        Assert.Empty(sut);
        Assert.Equal(1, source.EnumeratorCount);
    }

    [Fact]
    public void Dispose_ShouldNotReleaseSource_WhenInvokedOnEnumeratorOfPartition()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(0, 6));
        using (var sut = new PartitionerEnumerable<int>(source, 3))
        {
            var partition = sut.GetEnumerator();
            Assert.True(partition.MoveNext());
            partition.Dispose();
            partition.Dispose();

            Assert.False(partition.MoveNext());
            Assert.Equal(0, source.DisposedCount);
            Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        }
        Assert.Equal(1, source.DisposedCount);
    }

    [Fact]
    public void Dispose_ShouldNotDisposeSourceAgain_WhenSequenceIsExhausted()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(0, 6));
        var sut = new PartitionerEnumerable<int>(source, 3);

        Assert.Equal(2, ReadPartitions(sut).Count);
        Assert.Equal(1, source.DisposedCount);
        sut.Dispose();

        Assert.Equal(1, source.DisposedCount);
    }

    [Fact]
    public void Dispose_ShouldDisposeSource_WhenRemainingPartitionsAreAbandoned()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(0, 100));
        var sut = new PartitionerEnumerable<int>(source, 10);

        Assert.Equal(10, sut.ToArray().Length);
        Assert.True(sut.HasPartitions);
        Assert.Equal(0, source.DisposedCount);
        sut.Dispose();
        sut.Dispose();

        Assert.Equal(1, source.DisposedCount);
        Assert.False(sut.HasPartitions);
        Assert.Equal(10, sut.IteratedCount);
        Assert.Throws<ObjectDisposedException>(() => sut.GetEnumerator());
    }

    [Fact]
    public void Dispose_ShouldEndPartitionInProgress()
    {
        foreach (var source in new IEnumerable<int>[] { Enumerate(10), Enumerable.Range(0, 10).ToList() })
        {
            var sut = new PartitionerEnumerable<int>(source, 5);
            var actual = new List<int>();

            foreach (var element in sut)
            {
                actual.Add(element);
                if (element == 1) { sut.Dispose(); }
            }

            Assert.Equal(new[] { 0, 1 }, actual);
            Assert.False(sut.HasPartitions);
        }
    }

    [Fact]
    public void Reset_ShouldThrowNotSupportedException()
    {
        using (var partition = new PartitionerEnumerable<int>(Enumerate(3)).GetEnumerator())
        {
            Assert.Throws<NotSupportedException>(() => partition.Reset());
        }
    }

    [Fact]
    public void Ctor_ShouldTreatNullAsEmptySequence()
    {
        var sut = new PartitionerEnumerable<int>(null);

        Assert.Equal(128, sut.PartitionSize);
        Assert.True(sut.HasPartitions);
        Assert.Empty(sut);
        Assert.False(sut.HasPartitions);
        Assert.Equal(0, sut.IteratedCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Ctor_ShouldThrowArgumentOutOfRangeException_WhenPartitionSizeCannotMakeProgress(int partitionSize)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new PartitionerEnumerable<int>(Enumerable.Range(0, 5), partitionSize));

        Assert.Equal("partitionSize", ex.ParamName);
    }

    private static void AssertLayout(PartitionerEnumerable<int> sut, int count, int[] expected)
    {
        var actual = ReadPartitions(sut);

        Assert.Equal(expected, actual.Select(partition => partition.Count));
        Assert.Equal(Enumerable.Range(0, count), actual.SelectMany(partition => partition));
        Assert.Equal(count, sut.IteratedCount);
        Assert.False(sut.HasPartitions);
    }

    private static List<List<int>> ReadPartitions(PartitionerEnumerable<int> sut)
    {
        var partitions = new List<List<int>>();
        while (sut.HasPartitions)
        {
            partitions.Add(new List<int>(sut));
            Assert.True(partitions.Count <= 1000, "The partitioner does not make progress.");
        }
        return partitions;
    }

    private static IEnumerable<int> Drain(Queue<int> source)
    {
        while (source.Count > 0) { yield return source.Dequeue(); }
    }

    private static IEnumerable<int> Enumerate(int count)
    {
        for (var i = 0; i < count; i++) { yield return i; }
    }

    private static IEnumerable<int> EnumerateForever()
    {
        for (var i = 0; ; i++) { yield return i; }
    }

    private static IEnumerable<int> Fail(int count)
    {
        for (var i = 0; i < count; i++) { yield return i; }
        throw new IOException("The source is no longer available.");
    }

    private sealed class TrackingEnumerable<T> : IEnumerable<T>
    {
        private readonly IEnumerable<T> _source;

        public TrackingEnumerable(IEnumerable<T> source)
        {
            _source = source;
        }

        public int EnumeratorCount { get; private set; }

        public int ReadCount { get; private set; }

        public int DisposedCount { get; private set; }

        public IEnumerator<T> GetEnumerator()
        {
            EnumeratorCount++;
            return new TrackingEnumerator(this, _source.GetEnumerator());
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        private sealed class TrackingEnumerator : IEnumerator<T>
        {
            private readonly TrackingEnumerable<T> _owner;
            private readonly IEnumerator<T> _enumerator;

            public TrackingEnumerator(TrackingEnumerable<T> owner, IEnumerator<T> enumerator)
            {
                _owner = owner;
                _enumerator = enumerator;
            }

            public T Current => _enumerator.Current;

            object IEnumerator.Current => Current;

            public bool MoveNext()
            {
                if (!_enumerator.MoveNext()) { return false; }
                _owner.ReadCount++;
                return true;
            }

            public void Reset()
            {
                _enumerator.Reset();
            }

            public void Dispose()
            {
                _owner.DisposedCount++;
                _enumerator.Dispose();
            }
        }
    }
}
