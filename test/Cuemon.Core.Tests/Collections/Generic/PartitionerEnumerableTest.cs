using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Collections.Generic;
/// <summary>
/// Tests for the <see cref="PartitionerEnumerable{T}"/> class and, by means of <see cref="PartitionerEnumerable{T}.GetEnumerator"/>, the enumerator of a partition.
/// </summary>
public class PartitionerEnumerableTest : Test
{
    public PartitionerEnumerableTest(ITestOutputHelper output) : base(output)
    {
    }

    // The end of a partition: an enumerator must check its boundary before it advances the source, as an element that was read cannot be put back.

    [Fact]
    public void GetEnumerator_ShouldLeaveRemainingElementsInSource_WhenOnePartitionIsCompleted()
    {
        var queue = new Queue<int>(new[] { 1, 2, 3, 4, 5, 6 });
        var sut = new PartitionerEnumerable<int>(Drain(queue), 3);

        var delivered = sut.ToArray();

        Assert.Equal(new[] { 1, 2, 3 }, delivered);
        Assert.Equal(new[] { 4, 5, 6 }, queue); // the delivered elements alone cannot tell if one element too many was taken
    }

    [Fact]
    public void GetEnumerator_ShouldLeaveRemainingElementsInSource_WhenMovedBeyondEndOfPartition()
    {
        var queue = new Queue<int>(new[] { 1, 2, 3, 4, 5, 6 });
        var sut = new PartitionerEnumerable<int>(Drain(queue), 3);

        using (var partition = sut.GetEnumerator())
        {
            for (var i = 0; i < 3; i++) { Assert.True(partition.MoveNext()); }
            for (var i = 0; i < 3; i++) { Assert.False(partition.MoveNext()); } // the end of a partition is final, no matter how often it is asked for
        }

        Assert.Equal(new[] { 4, 5, 6 }, queue);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HasPartitions_ShouldBeTrue_WhenMovedBeyondEndOfPartitionWithElementsRemaining(bool readByIndex)
    {
        var sut = new PartitionerEnumerable<int>(CreateRepeatable(6, readByIndex), 3);

        using (var partition = sut.GetEnumerator())
        {
            for (var i = 0; i < 3; i++) { Assert.True(partition.MoveNext()); }
            for (var i = 0; i < 4; i++) { Assert.False(partition.MoveNext()); } // one attempt more than there are elements remaining
        }

        Assert.Equal(3, sut.IteratedCount);
        Assert.True(sut.HasPartitions);
        Assert.Equal(new[] { 4, 5, 6 }, sut.ToArray());
    }

    [Fact]
    public void GetEnumerator_ShouldReadNoFurtherThanItsPartition_WhenHasPartitionsIsNotUsed()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(1, 9));
        var sut = new PartitionerEnumerable<int>(source, 3);

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        Assert.Equal(3, source.ReadCount);
        Assert.Equal(new[] { 4, 5, 6 }, sut.ToArray());
        Assert.Equal(6, source.ReadCount);
    }

    [Fact]
    public void GetEnumerator_ShouldCompletePartition_WhenFailureBelongsToNextPartition()
    {
        var sut = new PartitionerEnumerable<int>(FailAfter(3), 3);
        var delivered = new List<int>();

        var failure = Record.Exception(() => delivered.AddRange(sut.ToArray()));

        Assert.Null(failure); // nothing is wrong with elements 1, 2 and 3
        Assert.Equal(new[] { 1, 2, 3 }, delivered);
    }

    // The progress between partitions: Skip does not resume a sequence; it reads, and discards, from the beginning of a new enumeration.
    // A repeatable source, e.g., a list, conceals this, since the discarded elements are the ones already delivered. Hence the sources below are not repeatable, or they count.

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void GetEnumerator_ShouldYieldEveryElementExactlyOnce_WhenSourceIsDestructive(int partitionSize)
    {
        var queue = new Queue<int>(new[] { 1, 2, 3, 4, 5, 6 });
        var sut = new PartitionerEnumerable<int>(Drain(queue), partitionSize);

        var delivered = ReadPartitions(sut).SelectMany(partition => partition).ToList();

        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, delivered);
        Assert.Equal(6, sut.IteratedCount);
        Assert.Empty(queue);
    }

    [Fact]
    public void GetEnumerator_ShouldNotEnumerateSourceAgain_WhenSourceCanOnlyBeEnumeratedOnce()
    {
        var enumerated = false;
        var sut = new PartitionerEnumerable<int>(EnumerateOnce(), 3);

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        Assert.Equal(new[] { 4, 5, 6 }, sut.ToArray());

        IEnumerable<int> EnumerateOnce()
        {
            if (enumerated) { throw new InvalidOperationException("The sequence can only be enumerated once."); }
            enumerated = true;
            for (var i = 1; i <= 6; i++) { yield return i; }
        }
    }

    [Fact]
    public void GetEnumerator_ShouldProduceEachElementOnce_WhenSourceIsLazy()
    {
        var produced = new List<int>();
        var sut = new PartitionerEnumerable<int>(Produce(), 3);

        var delivered = ReadPartitions(sut).SelectMany(partition => partition).ToList();

        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, delivered); // correct elements do not prove that they were produced once
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, produced);

        IEnumerable<int> Produce()
        {
            for (var i = 1; i <= 6; i++)
            {
                produced.Add(i); // stands in for work with a cost or an effect, e.g., a download
                yield return i;
            }
        }
    }

    [Theory]
    [InlineData(6)]
    [InlineData(12)]
    [InlineData(24)]
    public void GetEnumerator_ShouldReadEachElementOnce_WhenIteratingEveryPartition(int count)
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(1, count));
        var sut = new PartitionerEnumerable<int>(source, 3);

        var delivered = ReadPartitions(sut).SelectMany(partition => partition).ToList();

        Assert.Equal(Enumerable.Range(1, count), delivered);
        Assert.Equal(count, source.ReadCount); // twice the elements, twice the reads
        Assert.Equal(1, source.EnumeratorCount);
    }

    // Partitions that are left early never reach their boundary, hence only the progress between partitions is in play.

    [Fact]
    public void GetEnumerator_ShouldResumeAtNextElement_WhenIterationIsStoppedByBreak()
    {
        var queue = new Queue<int>(new[] { 1, 2, 3, 4, 5, 6 });
        var sut = new PartitionerEnumerable<int>(Drain(queue), 3);

        foreach (var element in sut)
        {
            if (element == 2) { break; }
        }

        Assert.Equal(new[] { 3, 4, 5, 6 }, queue);
        Assert.Equal(new[] { 3, 4, 5 }, sut.ToArray());
    }

    [Fact]
    public void GetEnumerator_ShouldResumeAtNextElement_WhenIterationIsStoppedByFirst()
    {
        var sut = new PartitionerEnumerable<int>(Drain(new Queue<int>(new[] { 1, 2, 3, 4, 5, 6 })), 3);

        Assert.Equal(1, sut.First());
        Assert.Equal(new[] { 2, 3, 4 }, sut.ToArray());
    }

    [Fact]
    public void GetEnumerator_ShouldResumeAtNextElement_WhenIterationIsStoppedByTake()
    {
        var sut = new PartitionerEnumerable<int>(Drain(new Queue<int>(new[] { 1, 2, 3, 4, 5, 6 })), 3);

        Assert.Equal(new[] { 1, 2 }, sut.Take(2).ToArray());
        Assert.Equal(new[] { 3, 4, 5 }, sut.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetEnumerator_ShouldResumeAtNextElement_WhenSourceIsRepeatable(bool readByIndex)
    {
        var sut = new PartitionerEnumerable<int>(CreateRepeatable(6, readByIndex), 3);

        foreach (var element in sut)
        {
            if (element == 2) { break; }
        }

        Assert.Equal(2, sut.IteratedCount);
        Assert.Equal(new[] { 3, 4, 5 }, sut.ToArray());
        Assert.True(sut.HasPartitions);
        Assert.Equal(new[] { 6 }, sut.ToArray());
        Assert.False(sut.HasPartitions);
    }

    [Fact]
    public void GetEnumerator_ShouldPreserveRemainingElements_WhenEnumeratorOfPartitionIsDisposed()
    {
        var source = new TrackingEnumerable<int>(Drain(new Queue<int>(new[] { 1, 2, 3, 4, 5, 6 })));
        var sut = new PartitionerEnumerable<int>(source, 3);
        var partition = sut.GetEnumerator();
        Assert.True(partition.MoveNext());

        partition.Dispose();
        partition.Dispose();

        Assert.False(partition.MoveNext());
        Assert.Equal(new[] { 2, 3, 4 }, sut.ToArray());
        Assert.Equal(0, source.DisposedCount); // foreach always disposes its enumerator; the source has to outlive it
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetEnumerator_ShouldYieldEachElementOnce_WhenTwoEnumeratorsAreOpen(bool readByIndex)
    {
        var sut = new PartitionerEnumerable<int>(CreateRepeatable(4, readByIndex), 2);
        var delivered = new List<int>();

        using (var x = sut.GetEnumerator())
        using (var y = sut.GetEnumerator())
        {
            for (var i = 0; i < 2; i++)
            {
                Assert.True(x.MoveNext());
                delivered.Add(x.Current);
                Assert.True(y.MoveNext());
                delivered.Add((int)((IEnumerator)y).Current);
            }
        }

        Assert.Equal(new[] { 1, 2, 3, 4 }, delivered); // the position belongs to the sequence, not to the enumerator
        Assert.Equal(4, sut.IteratedCount);
    }

    // The layout of partitions.

    [Theory]
    [InlineData(0, 3, new[] { 0 })]
    [InlineData(1, 3, new[] { 1 })]
    [InlineData(1, 1, new[] { 1 })]
    [InlineData(2, 3, new[] { 2 })]
    [InlineData(3, 3, new[] { 3 })]
    [InlineData(4, 3, new[] { 3, 1 })]
    [InlineData(9, 3, new[] { 3, 3, 3 })]
    [InlineData(10, 3, new[] { 3, 3, 3, 1 })]
    [InlineData(10, int.MaxValue, new[] { 10 })]
    public void GetEnumerator_ShouldHonorPartitionBoundaries(int count, int partitionSize, int[] expected)
    {
        foreach (var source in new[] { CreateRepeatable(count, false), CreateRepeatable(count, true), Enumerable.Range(1, count).ToArray(), new HashSet<int>(Enumerable.Range(1, count)) })
        {
            var sut = new PartitionerEnumerable<int>(source, partitionSize);

            var partitions = ReadPartitions(sut);

            Assert.Equal(expected, partitions.Select(partition => partition.Count));
            Assert.Equal(Enumerable.Range(1, count), partitions.SelectMany(partition => partition));
            Assert.Equal(count, sut.IteratedCount);
        }
    }

    [Fact]
    public void Ctor_ShouldUsePartitionSizeOf128_WhenNotSpecified()
    {
        var sut = new PartitionerEnumerable<int>(Enumerable.Range(1, 129));

        var partitions = ReadPartitions(sut);

        Assert.Equal(128, sut.PartitionSize);
        Assert.Equal(new[] { 128, 1 }, partitions.Select(partition => partition.Count));
    }

    [Fact]
    public void Ctor_ShouldTreatNullAsEmptySequence()
    {
        var sut = new PartitionerEnumerable<int>(null);

        Assert.True(sut.HasPartitions);
        Assert.Empty(sut);
        Assert.False(sut.HasPartitions);
        Assert.Equal(0, sut.IteratedCount);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Ctor_ShouldThrowArgumentOutOfRangeException_WhenPartitionSizeIsNegative(int partitionSize)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new PartitionerEnumerable<int>(new[] { 1, 2, 3 }, partitionSize));

        Assert.Equal("partitionSize", ex.ParamName);
    }

    [Fact]
    public void Ctor_ShouldThrowArgumentOutOfRangeException_WhenPartitionSizeIsZero()
    {
        // a partition without room for elements never makes progress, so a loop on HasPartitions would not end
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new PartitionerEnumerable<int>(new[] { 1, 2, 3 }, 0));

        Assert.Equal("partitionSize", ex.ParamName);
    }

    // When the source is read.

    [Fact]
    public void GetEnumerator_ShouldNotTouchSource_UntilFirstElementIsRequested()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(1, 6));
        var sut = new PartitionerEnumerable<int>(source, 3);

        Assert.True(sut.HasPartitions);
        using (var partition = sut.GetEnumerator())
        {
            Assert.Equal(0, source.ReadCount);
            Assert.True(partition.MoveNext());
            Assert.Equal(1, source.ReadCount);
        }
    }

    [Fact]
    public void HasPartitions_ShouldReadNoMoreThanOneElementAhead_WhenReadRepeatedly()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(1, 5));
        var sut = new PartitionerEnumerable<int>(source, 3);

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        for (var i = 0; i < 10; i++)
        {
            Assert.True(sut.HasPartitions);
            Assert.Equal(4, source.ReadCount);
            Assert.Equal(3, sut.IteratedCount); // the element that was read ahead has not been delivered
        }

        Assert.Equal(new[] { 4, 5 }, sut.ToArray());
        for (var i = 0; i < 10; i++) { Assert.False(sut.HasPartitions); }
        Assert.Equal(5, sut.IteratedCount);
        Assert.Equal(5, source.ReadCount);
        Assert.Equal(1, source.EnumeratorCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HasPartitions_ShouldBeFalse_WhenIterationWasStoppedAtLastElement(bool readByIndex)
    {
        var sut = new PartitionerEnumerable<int>(CreateRepeatable(3, readByIndex), 3);

        foreach (var element in sut)
        {
            if (element == 3) { break; }
        }

        Assert.Equal(3, sut.IteratedCount);
        Assert.False(sut.HasPartitions);
    }

    // Sources that change or fail.

    [Fact]
    public void GetEnumerator_ShouldIncludeElementsAddedBetweenPartitions_WhenSourceIsReadByIndex()
    {
        var source = new List<int> { 1, 2, 3 };
        var sut = new PartitionerEnumerable<int>(source, 2);

        Assert.Equal(new[] { 1, 2 }, sut.ToArray());
        source.Add(4);
        source.Add(5);

        Assert.Equal(new[] { 3, 4 }, sut.ToArray());
        Assert.Equal(new[] { 5 }, sut.ToArray());
        Assert.False(sut.HasPartitions);
    }

    [Fact]
    public void GetEnumerator_ShouldEndGracefully_WhenSourceIsReadByIndexAndHasShrunk()
    {
        var source = new List<int> { 1, 2, 3, 4, 5 };
        var sut = new PartitionerEnumerable<int>(source, 3);

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        source.RemoveRange(1, 4);

        Assert.Empty(sut);
        Assert.False(sut.HasPartitions);
    }

    [Fact]
    public void GetEnumerator_ShouldSurfaceException_WhenForwardOnlyCollectionIsModifiedBetweenPartitions()
    {
        var source = new HashSet<int> { 1, 2, 3 };
        var sut = new PartitionerEnumerable<int>(source, 2);

        Assert.Equal(2, sut.ToArray().Length);
        source.Add(4);

        Assert.Throws<InvalidOperationException>(() => sut.ToArray()); // as any enumeration in progress of a collection that is modified
    }

    [Fact]
    public void GetEnumerator_ShouldSurfaceExceptionAndReleaseSource_WhenSourceFails()
    {
        var source = new TrackingEnumerable<int>(FailAfter(4));
        var sut = new PartitionerEnumerable<int>(source, 3);
        var delivered = new List<int>();

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        Assert.Throws<IOException>(() => { foreach (var element in sut) { delivered.Add(element); } });

        Assert.Equal(new[] { 4 }, delivered);
        Assert.Equal(1, source.DisposedCount);
        Assert.False(sut.HasPartitions);
        Assert.Empty(sut);
        Assert.Equal(1, source.EnumeratorCount);
    }

    [Fact]
    public void GetEnumerator_ShouldSurfaceExceptionAndReleaseSource_WhenElementCannotBeRetrieved()
    {
        var source = new TrackingEnumerable<int>(Enumerate(6)) { UnavailableElement = 2 };
        var sut = new PartitionerEnumerable<int>(source, 3);
        var delivered = new List<int>();

        Assert.Throws<IOException>(() => { foreach (var element in sut) { delivered.Add(element); } });

        Assert.Equal(new[] { 1 }, delivered);
        Assert.Equal(1, sut.IteratedCount);
        Assert.Equal(1, source.DisposedCount);
        Assert.False(sut.HasPartitions);
        Assert.Empty(sut);
        Assert.Equal(1, source.EnumeratorCount);
    }

    [Fact]
    public void HasPartitions_ShouldSurfaceExceptionAndReleaseSource_WhenSourceFailsRightAfterFullPartition()
    {
        var source = new TrackingEnumerable<int>(FailAfter(3));
        var sut = new PartitionerEnumerable<int>(source, 3);

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        Assert.Equal(0, source.DisposedCount);
        Assert.Throws<IOException>(() => sut.HasPartitions);

        Assert.Equal(1, source.DisposedCount);
        Assert.False(sut.HasPartitions);
        Assert.Empty(sut);
        Assert.Equal(3, sut.IteratedCount);
    }

    [Fact]
    public void GetEnumerator_ShouldReleaseSourceOnce_WhenSequenceIsExhausted()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(1, 6));
        var sut = new PartitionerEnumerable<int>(source, 3);

        Assert.Equal(2, ReadPartitions(sut).Count);

        Assert.Equal(1, source.DisposedCount);
    }

    [Fact]
    public void Reset_ShouldThrowNotSupportedException()
    {
        using (var partition = new PartitionerEnumerable<int>(CreateRepeatable(3, false)).GetEnumerator())
        {
            Assert.Throws<NotSupportedException>(() => partition.Reset());
        }
    }

    // Disposal of the partitioner; the type is asserted as IDisposable, since that is the contract that a consumer relies on.

    [Fact]
    public void Dispose_ShouldReleaseSourceOnce_WhenRemainingPartitionsAreAbandoned()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(1, 9));
        var sut = new PartitionerEnumerable<int>(source, 3);
        var disposable = Assert.IsAssignableFrom<IDisposable>(sut);
        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        Assert.True(sut.HasPartitions);
        Assert.Equal(0, source.DisposedCount);

        disposable.Dispose();
        disposable.Dispose();

        Assert.Equal(1, source.DisposedCount);
        Assert.False(sut.HasPartitions);
        Assert.Equal(3, sut.IteratedCount);
        Assert.Throws<ObjectDisposedException>(() => sut.GetEnumerator());
    }

    [Fact]
    public void Dispose_ShouldNotReleaseSourceAgain_WhenSequenceIsExhausted()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(1, 6));
        var sut = new PartitionerEnumerable<int>(source, 3);
        var disposable = Assert.IsAssignableFrom<IDisposable>(sut);
        Assert.Equal(2, ReadPartitions(sut).Count);

        disposable.Dispose();

        Assert.Equal(1, source.DisposedCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dispose_ShouldEndPartitionInProgress(bool readByIndex)
    {
        var sut = new PartitionerEnumerable<int>(CreateRepeatable(6, readByIndex), 3);
        var disposable = Assert.IsAssignableFrom<IDisposable>(sut);
        var delivered = new List<int>();

        foreach (var element in sut)
        {
            delivered.Add(element);
            if (element == 2) { disposable.Dispose(); }
        }

        Assert.Equal(new[] { 1, 2 }, delivered);
        Assert.False(sut.HasPartitions);
    }

    private static List<List<int>> ReadPartitions(PartitionerEnumerable<int> sut)
    {
        var partitions = new List<List<int>>();
        while (sut.HasPartitions)
        {
            partitions.Add(new List<int>(sut));
            Assert.True(partitions.Count <= 25, "The partitioner does not make progress."); // a regression should fail, not hang
        }
        return partitions;
    }

    private static IEnumerable<int> CreateRepeatable(int count, bool readByIndex)
    {
        return readByIndex ? Enumerable.Range(1, count).ToList() : Enumerate(count);
    }

    private static IEnumerable<int> Enumerate(int count)
    {
        for (var i = 1; i <= count; i++) { yield return i; }
    }

    private static IEnumerable<int> Drain(Queue<int> queue)
    {
        while (queue.Count > 0) { yield return queue.Dequeue(); }
    }

    private static IEnumerable<int> FailAfter(int count)
    {
        for (var i = 1; i <= count; i++) { yield return i; }
        throw new IOException("The source is no longer available.");
    }

    private sealed class TrackingEnumerable<T> : IEnumerable<T>
    {
        private readonly IEnumerable<T> _source;

        public TrackingEnumerable(IEnumerable<T> source)
        {
            _source = source;
        }

        public int? UnavailableElement { get; set; }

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

            public T Current
            {
                get
                {
                    if (_owner.ReadCount == _owner.UnavailableElement) { throw new IOException("The element is not available."); }
                    return _enumerator.Current;
                }
            }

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
