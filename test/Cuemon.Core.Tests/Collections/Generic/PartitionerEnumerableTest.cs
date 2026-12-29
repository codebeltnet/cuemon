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
/// <remarks>
/// A test that takes a <see cref="PartitionerLifetime"/> asserts a guarantee that both lifetimes give. A test with the suffix <c>UsingTransient</c> or <c>UsingScoped</c> asserts what only that lifetime promises.
/// </remarks>
public class PartitionerEnumerableTest : Test
{
    private static readonly PartitionerLifetime[] Lifetimes = { PartitionerLifetime.Transient, PartitionerLifetime.Scoped };

    public PartitionerEnumerableTest(ITestOutputHelper output) : base(output)
    {
    }

    // The end of a partition: an enumerator must check its boundary before it advances the source, as an element that was read cannot be put back.

    [Fact]
    public void GetEnumerator_ShouldLeaveRemainingElementsInSource_WhenOnePartitionIsCompleted_UsingScoped()
    {
        var queue = new Queue<int>(new[] { 1, 2, 3, 4, 5, 6 });
        var sut = Create(Drain(queue), 3, PartitionerLifetime.Scoped);

        var delivered = sut.ToArray();

        Assert.Equal(new[] { 1, 2, 3 }, delivered);
        Assert.Equal(new[] { 4, 5, 6 }, queue); // the delivered elements alone cannot tell if one element too many was taken
    }

    [Fact]
    public void GetEnumerator_ShouldLeaveRemainingElementsInSource_WhenMovedBeyondEndOfPartition_UsingScoped()
    {
        var queue = new Queue<int>(new[] { 1, 2, 3, 4, 5, 6 });
        var sut = Create(Drain(queue), 3, PartitionerLifetime.Scoped);

        using (var partition = sut.GetEnumerator())
        {
            for (var i = 0; i < 3; i++) { Assert.True(partition.MoveNext()); }
            for (var i = 0; i < 3; i++) { Assert.False(partition.MoveNext()); } // the end of a partition is final, no matter how often it is asked for
        }

        Assert.Equal(new[] { 4, 5, 6 }, queue);
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient, false)]
    [InlineData(PartitionerLifetime.Scoped, false)]
    [InlineData(PartitionerLifetime.Transient, true)]
    [InlineData(PartitionerLifetime.Scoped, true)]
    public void HasPartitions_ShouldBeTrue_WhenMovedBeyondEndOfPartitionWithElementsRemaining(PartitionerLifetime lifetime, bool readByIndex)
    {
        var sut = Create(CreateRepeatable(6, readByIndex), 3, lifetime);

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
    public void GetEnumerator_ShouldReadNoFurtherThanItsPartition_WhenHasPartitionsIsNotUsed_UsingScoped()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(1, 9));
        var sut = Create(source, 3, PartitionerLifetime.Scoped);

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        Assert.Equal(3, source.ReadCount);
        Assert.Equal(new[] { 4, 5, 6 }, sut.ToArray());
        Assert.Equal(6, source.ReadCount);
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient)]
    [InlineData(PartitionerLifetime.Scoped)]
    public void GetEnumerator_ShouldCompletePartition_WhenFailureBelongsToNextPartition(PartitionerLifetime lifetime)
    {
        var sut = Create(FailAfter(3), 3, lifetime);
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
    public void GetEnumerator_ShouldYieldEveryElementExactlyOnce_WhenSourceIsDestructive_UsingScoped(int partitionSize)
    {
        var queue = new Queue<int>(new[] { 1, 2, 3, 4, 5, 6 });
        var sut = Create(Drain(queue), partitionSize, PartitionerLifetime.Scoped);

        var delivered = ReadPartitions(sut).SelectMany(partition => partition).ToList();

        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, delivered);
        Assert.Equal(6, sut.IteratedCount);
        Assert.Empty(queue);
    }

    [Fact]
    public void GetEnumerator_ShouldNotEnumerateSourceAgain_WhenSourceCanOnlyBeEnumeratedOnce_UsingScoped()
    {
        var enumerated = false;
        var sut = Create(EnumerateOnce(), 3, PartitionerLifetime.Scoped);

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
    public void GetEnumerator_ShouldProduceEachElementOnce_WhenSourceIsLazy_UsingScoped()
    {
        var produced = new List<int>();
        var sut = Create(Produce(), 3, PartitionerLifetime.Scoped);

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
    public void GetEnumerator_ShouldReadEachElementOnce_WhenIteratingEveryPartition_UsingScoped(int count)
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(1, count));
        var sut = Create(source, 3, PartitionerLifetime.Scoped);

        var delivered = ReadPartitions(sut).SelectMany(partition => partition).ToList();

        Assert.Equal(Enumerable.Range(1, count), delivered);
        Assert.Equal(count, source.ReadCount); // twice the elements, twice the reads
        Assert.Equal(1, source.EnumeratorCount);
    }

    // Partitions that are left early never reach their boundary, hence only the progress between partitions is in play.

    [Fact]
    public void GetEnumerator_ShouldResumeAtNextElement_WhenIterationIsStoppedByBreak_UsingScoped()
    {
        var queue = new Queue<int>(new[] { 1, 2, 3, 4, 5, 6 });
        var sut = Create(Drain(queue), 3, PartitionerLifetime.Scoped);

        foreach (var element in sut)
        {
            if (element == 2) { break; }
        }

        Assert.Equal(new[] { 3, 4, 5, 6 }, queue);
        Assert.Equal(new[] { 3, 4, 5 }, sut.ToArray());
    }

    [Fact]
    public void GetEnumerator_ShouldResumeAtNextElement_WhenIterationIsStoppedByFirst_UsingScoped()
    {
        var sut = Create(Drain(new Queue<int>(new[] { 1, 2, 3, 4, 5, 6 })), 3, PartitionerLifetime.Scoped);

        Assert.Equal(1, sut.First());
        Assert.Equal(new[] { 2, 3, 4 }, sut.ToArray());
    }

    [Fact]
    public void GetEnumerator_ShouldResumeAtNextElement_WhenIterationIsStoppedByTake_UsingScoped()
    {
        var sut = Create(Drain(new Queue<int>(new[] { 1, 2, 3, 4, 5, 6 })), 3, PartitionerLifetime.Scoped);

        Assert.Equal(new[] { 1, 2 }, sut.Take(2).ToArray());
        Assert.Equal(new[] { 3, 4, 5 }, sut.ToArray());
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient, false)]
    [InlineData(PartitionerLifetime.Scoped, false)]
    [InlineData(PartitionerLifetime.Transient, true)]
    [InlineData(PartitionerLifetime.Scoped, true)]
    public void GetEnumerator_ShouldResumeAtNextElement_WhenSourceIsRepeatable(PartitionerLifetime lifetime, bool readByIndex)
    {
        var sut = Create(CreateRepeatable(6, readByIndex), 3, lifetime);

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
    public void GetEnumerator_ShouldPreserveRemainingElements_WhenEnumeratorOfPartitionIsDisposed_UsingScoped()
    {
        var source = new TrackingEnumerable<int>(Drain(new Queue<int>(new[] { 1, 2, 3, 4, 5, 6 })));
        var sut = Create(source, 3, PartitionerLifetime.Scoped);
        var partition = sut.GetEnumerator();
        Assert.True(partition.MoveNext());

        partition.Dispose();
        partition.Dispose();

        Assert.False(partition.MoveNext());
        Assert.Equal(new[] { 2, 3, 4 }, sut.ToArray());
        Assert.Equal(0, source.DisposedCount); // foreach always disposes its enumerator; the source has to outlive it
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient, false)]
    [InlineData(PartitionerLifetime.Scoped, false)]
    [InlineData(PartitionerLifetime.Transient, true)]
    [InlineData(PartitionerLifetime.Scoped, true)]
    public void GetEnumerator_ShouldYieldEachElementOnce_WhenTwoEnumeratorsAreOpen(PartitionerLifetime lifetime, bool readByIndex)
    {
        var sut = Create(CreateRepeatable(4, readByIndex), 2, lifetime);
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
    [InlineData(6, 3, new[] { 3, 3 })]
    [InlineData(7, 3, new[] { 3, 3, 1 })]
    [InlineData(9, 3, new[] { 3, 3, 3 })]
    [InlineData(10, 3, new[] { 3, 3, 3, 1 })]
    [InlineData(10, int.MaxValue, new[] { 10 })]
    public void GetEnumerator_ShouldHonorPartitionBoundaries(int count, int partitionSize, int[] expected)
    {
        foreach (var source in new[] { CreateRepeatable(count, false), CreateRepeatable(count, true), Enumerable.Range(1, count).ToArray(), new HashSet<int>(Enumerable.Range(1, count)) })
        {
            foreach (var lifetime in Lifetimes)
            {
                var sut = Create(source, partitionSize, lifetime);

                var partitions = ReadPartitions(sut);

                Assert.Equal(expected, partitions.Select(partition => partition.Count));
                Assert.Equal(Enumerable.Range(1, count), partitions.SelectMany(partition => partition));
                Assert.Equal(count, sut.IteratedCount);
            }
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
    [InlineData(0, PartitionerLifetime.Transient)] // a partition without room for elements never makes progress, so a loop on HasPartitions would not end
    [InlineData(-1, PartitionerLifetime.Transient)]
    [InlineData(int.MinValue, PartitionerLifetime.Transient)]
    [InlineData(3, (PartitionerLifetime)(-1))]
    [InlineData(3, (PartitionerLifetime)2)]
    public void Ctor_ShouldThrowArgumentException_WhenSetupIsInvalid(int partitionSize, PartitionerLifetime lifetime)
    {
        var source = new TrackingEnumerable<int>(Enumerate(3));

        var ex = Assert.Throws<ArgumentException>(() => Create(source, partitionSize, lifetime));

        Assert.Equal("setup", ex.ParamName);
        Assert.IsType<InvalidOperationException>(ex.InnerException);
        Assert.Equal(0, source.EnumeratorCount);
    }

    [Theory]
    [InlineData(1, PartitionerLifetime.Transient)]
    [InlineData(2, PartitionerLifetime.Scoped)]
    [InlineData(int.MaxValue, PartitionerLifetime.Scoped)]
    public void Ctor_ShouldReflectConfiguration(int partitionSize, PartitionerLifetime lifetime)
    {
        var sut = Create(Enumerate(3), partitionSize, lifetime);

        Assert.Equal(partitionSize, sut.PartitionSize);
        Assert.Equal(lifetime, sut.PartitionLifetime);
    }

    [Fact]
    public void Ctor_ShouldInvokeSetupOnce_WithoutTouchingSource()
    {
        var invocations = 0;
        var source = new TrackingEnumerable<int>(Enumerate(3));

        var sut = new PartitionerEnumerable<int>(source, _ => invocations++);
        Assert.Equal(1, invocations);
        Assert.Equal(0, source.EnumeratorCount);

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        Assert.False(sut.HasPartitions);
        Assert.Equal(1, invocations);
    }

    [Fact]
    public void Ctor_ShouldCaptureConfiguration_WhenOptionsAreChangedAfterwards()
    {
        PartitionerOptions captured = null;
        var source = new TrackingEnumerable<int>(Enumerate(4));
        var sut = new PartitionerEnumerable<int>(source, o =>
        {
            o.PartitionSize = 3;
            o.PartitionLifetime = PartitionerLifetime.Scoped;
            captured = o;
        });

        captured.PartitionSize = 1;
        captured.PartitionLifetime = PartitionerLifetime.Transient;

        Assert.Equal(3, sut.PartitionSize);
        Assert.Equal(PartitionerLifetime.Scoped, sut.PartitionLifetime);
        Assert.Equal(new[] { 3, 1 }, ReadPartitions(sut).Select(partition => partition.Count));
        Assert.Equal(1, source.EnumeratorCount);
    }

    [Fact]
    public void Ctor_ShouldSupportSetupThatIsReused()
    {
        Action<PartitionerOptions> setup = o => o.PartitionSize = 2;
        var x = new PartitionerEnumerable<int>(Enumerate(3), setup);
        var y = new PartitionerEnumerable<int>(Enumerate(3), setup);

        Assert.Equal(new[] { 1, 2 }, x.ToArray());
        Assert.Equal(new[] { 1, 2 }, y.ToArray()); // the configuration is shared, the progress is not
        Assert.Equal(new[] { 3 }, x.ToArray());
    }

    // The constructor that accepts a size; it is obsolete, but existing callers rely on its contract.

#pragma warning disable CS0618 // Type or member is obsolete
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Ctor_ShouldThrowArgumentOutOfRangeException_WhenPartitionSizeIsInvalid_UsingObsoleteOverload(int partitionSize)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new PartitionerEnumerable<int>(new[] { 1, 2, 3 }, partitionSize));

        Assert.Equal("partitionSize", ex.ParamName);
    }

    [Fact]
    public void Ctor_ShouldUseTransient_UsingObsoleteOverload()
    {
        var source = new TrackingEnumerable<int>(Enumerate(4));
        var sut = new PartitionerEnumerable<int>(source, partitionSize: 3);

        Assert.Equal(3, sut.PartitionSize);
        Assert.Equal(PartitionerLifetime.Transient, sut.PartitionLifetime);
        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        Assert.Equal(1, source.DisposedCount); // released although an element remains
        Assert.Equal(new[] { 4 }, sut.ToArray());
        Assert.Equal(2, source.EnumeratorCount);
    }

    [Fact]
    public void Ctor_ShouldTreatNullAsEmptySequence_UsingObsoleteOverload()
    {
        Assert.Empty(new PartitionerEnumerable<int>(null, 3));
    }
#pragma warning restore CS0618 // Type or member is obsolete

    // When the source is read.

    [Theory]
    [InlineData(PartitionerLifetime.Transient)]
    [InlineData(PartitionerLifetime.Scoped)]
    public void GetEnumerator_ShouldNotTouchSource_UntilFirstElementIsRequested(PartitionerLifetime lifetime)
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(1, 6));
        var sut = Create(source, 3, lifetime);

        Assert.True(sut.HasPartitions);
        using (var partition = sut.GetEnumerator())
        {
            Assert.Equal(0, source.ReadCount);
            Assert.True(partition.MoveNext());
            Assert.Equal(1, source.ReadCount);
        }
    }

    [Fact]
    public void HasPartitions_ShouldReadNoMoreThanOneElementAhead_WhenReadRepeatedly_UsingScoped()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(1, 5));
        var sut = Create(source, 3, PartitionerLifetime.Scoped);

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
    public void HasPartitions_ShouldBeFalse_WhenIterationWasStoppedAtLastElement_UsingScoped(bool readByIndex)
    {
        var sut = Create(CreateRepeatable(3, readByIndex), 3, PartitionerLifetime.Scoped);

        foreach (var element in sut)
        {
            if (element == 3) { break; }
        }

        Assert.Equal(3, sut.IteratedCount);
        Assert.False(sut.HasPartitions);
    }

    // Sources that change or fail.

    [Theory]
    [InlineData(PartitionerLifetime.Transient)]
    [InlineData(PartitionerLifetime.Scoped)]
    public void GetEnumerator_ShouldIncludeElementsAddedBetweenPartitions_WhenSourceIsReadByIndex(PartitionerLifetime lifetime)
    {
        var source = new List<int> { 1, 2, 3 };
        var sut = Create(source, 2, lifetime);

        Assert.Equal(new[] { 1, 2 }, sut.ToArray());
        source.Add(4);
        source.Add(5);

        Assert.Equal(new[] { 3, 4 }, sut.ToArray());
        Assert.Equal(new[] { 5 }, sut.ToArray());
        Assert.False(sut.HasPartitions);
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient)]
    [InlineData(PartitionerLifetime.Scoped)]
    public void GetEnumerator_ShouldEndGracefully_WhenSourceIsReadByIndexAndHasShrunk(PartitionerLifetime lifetime)
    {
        var source = new List<int> { 1, 2, 3, 4, 5 };
        var sut = Create(source, 3, lifetime);

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        source.RemoveRange(1, 4);

        Assert.Empty(sut);
        Assert.False(sut.HasPartitions);
    }

    [Fact]
    public void GetEnumerator_ShouldSurfaceException_WhenForwardOnlyCollectionIsModifiedBetweenPartitions_UsingScoped()
    {
        var source = new HashSet<int> { 1, 2, 3 };
        var sut = Create(source, 2, PartitionerLifetime.Scoped);

        Assert.Equal(2, sut.ToArray().Length);
        source.Add(4);

        Assert.Throws<InvalidOperationException>(() => sut.ToArray()); // as any enumeration in progress of a collection that is modified
    }

    [Fact]
    public void GetEnumerator_ShouldSurfaceExceptionAndReleaseSource_WhenSourceFails_UsingScoped()
    {
        var source = new TrackingEnumerable<int>(FailAfter(4));
        var sut = Create(source, 3, PartitionerLifetime.Scoped);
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
    public void GetEnumerator_ShouldSurfaceExceptionAndReleaseSource_WhenElementCannotBeRetrieved_UsingScoped()
    {
        var source = new TrackingEnumerable<int>(Enumerate(6)) { UnavailableElement = 2 };
        var sut = Create(source, 3, PartitionerLifetime.Scoped);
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
    public void HasPartitions_ShouldSurfaceExceptionAndReleaseSource_WhenSourceFailsRightAfterFullPartition_UsingScoped()
    {
        var source = new TrackingEnumerable<int>(FailAfter(3));
        var sut = Create(source, 3, PartitionerLifetime.Scoped);

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        Assert.Equal(0, source.DisposedCount);
        Assert.Throws<IOException>(() => sut.HasPartitions);

        Assert.Equal(1, source.DisposedCount);
        Assert.False(sut.HasPartitions);
        Assert.Empty(sut);
        Assert.Equal(3, sut.IteratedCount);
    }

    [Fact]
    public void HasPartitions_ShouldSurfaceExceptionAndReleaseSource_WhenElementRightAfterFullPartitionCannotBeRetrieved_UsingScoped()
    {
        var source = new TrackingEnumerable<int>(Enumerate(6)) { UnavailableElement = 4 };
        var sut = Create(source, 3, PartitionerLifetime.Scoped);

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray()); // the source announces element 4, but fails when it is retrieved; the first partition is not affected
        Assert.Equal(0, source.DisposedCount);
        Assert.Same(source.Failure, Assert.Throws<IOException>(() => sut.HasPartitions));

        for (var i = 0; i < 3; i++)
        {
            Assert.False(sut.HasPartitions);
            Assert.Empty(sut);
        }
        Assert.Equal(3, sut.IteratedCount);
        Assert.Equal(4, source.ReadCount); // the failure is final; element 4 is not requested again
        Assert.Equal(1, source.EnumeratorCount);
        Assert.Equal(1, source.DisposedCount);
    }

    [Fact]
    public void GetEnumerator_ShouldReleaseSourceOnce_WhenSequenceIsExhausted_UsingScoped()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(1, 6));
        var sut = Create(source, 3, PartitionerLifetime.Scoped);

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
    public void Dispose_ShouldReleaseSourceOnce_WhenRemainingPartitionsAreAbandoned_UsingScoped()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(1, 9));
        var sut = Create(source, 3, PartitionerLifetime.Scoped);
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

    [Theory]
    [InlineData(PartitionerLifetime.Transient)]
    [InlineData(PartitionerLifetime.Scoped)]
    public void Dispose_ShouldNotTouchSource_WhenNothingWasRead(PartitionerLifetime lifetime)
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(1, 6));
        var sut = Create(source, 3, lifetime);
        var disposable = Assert.IsAssignableFrom<IDisposable>(sut);
        var partition = sut.GetEnumerator();

        disposable.Dispose();

        Assert.False(partition.MoveNext());
        Assert.False(sut.HasPartitions);
        Assert.Equal(0, source.EnumeratorCount); // a source that was never opened must not be opened by its release
    }

    [Fact]
    public void Dispose_ShouldNotReleaseSourceAgain_WhenSequenceIsExhausted_UsingScoped()
    {
        var source = new TrackingEnumerable<int>(Enumerable.Range(1, 6));
        var sut = Create(source, 3, PartitionerLifetime.Scoped);
        var disposable = Assert.IsAssignableFrom<IDisposable>(sut);
        Assert.Equal(2, ReadPartitions(sut).Count);

        disposable.Dispose();

        Assert.Equal(1, source.DisposedCount);
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient, false)]
    [InlineData(PartitionerLifetime.Scoped, false)]
    [InlineData(PartitionerLifetime.Transient, true)]
    [InlineData(PartitionerLifetime.Scoped, true)]
    public void Dispose_ShouldEndPartitionInProgress(PartitionerLifetime lifetime, bool readByIndex)
    {
        var sut = Create(CreateRepeatable(6, readByIndex), 3, lifetime);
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

    // The historical lifetime: a partition owns its enumeration, thus nothing is held between partitions. The price is that the sequence has to be repeatable.

    [Fact]
    public void Ctor_ShouldUseTransient_WhenSetupIsOmittedOrNull()
    {
        foreach (var create in new Func<IEnumerable<int>, PartitionerEnumerable<int>>[] { source => new PartitionerEnumerable<int>(source), source => new PartitionerEnumerable<int>(source, null), source => new PartitionerEnumerable<int>(source, setup: null) })
        {
            var source = new TrackingEnumerable<int>(Enumerable.Range(1, 129));
            var sut = create(source);

            Assert.Equal(PartitionerLifetime.Transient, sut.PartitionLifetime);
            Assert.Equal(128, sut.ToArray().Length);
            Assert.Equal(1, source.DisposedCount); // released although an element remains
            Assert.Equal(new[] { 129 }, sut.ToArray());
            Assert.Equal(2, source.EnumeratorCount);
        }
    }

    [Theory] // N = 3; an exact multiple must not cost an empty partition, nor an enumeration to find the end
    [InlineData(0, 1, 0)]
    [InlineData(1, 1, 1)]
    [InlineData(2, 1, 2)]
    [InlineData(3, 1, 3)]
    [InlineData(4, 2, 8)]
    [InlineData(6, 2, 10)]
    [InlineData(7, 3, 18)]
    public void GetEnumerator_ShouldEnumerateSourceOncePerPartition_UsingTransient(int count, int expectedEnumeratorCount, int expectedReadCount)
    {
        var source = new TrackingEnumerable<int>(Enumerate(count));
        var sut = Create(source, 3, PartitionerLifetime.Transient);

        var partitions = ReadPartitions(sut);

        Assert.Equal(expectedEnumeratorCount, partitions.Count);
        Assert.Equal(expectedEnumeratorCount, source.EnumeratorCount);
        Assert.Equal(expectedEnumeratorCount, source.DisposedCount);
        Assert.Equal(expectedReadCount, source.ReadCount); // skipped elements and the element read ahead included
    }

    [Fact]
    public void GetEnumerator_ShouldReleaseSource_WhenPartitionEnds_UsingTransient()
    {
        var source = new TrackingEnumerable<int>(Enumerate(6));
        var sut = Create(source, 3, PartitionerLifetime.Transient);

        foreach (var element in sut)
        {
            Assert.Equal(0, source.DisposedCount);
            if (element == 2) { break; }
        }

        Assert.Equal(1, source.DisposedCount);
        Assert.Equal(new[] { 3, 4, 5 }, sut.ToArray());
        Assert.Equal(2, source.DisposedCount);
        for (var i = 0; i < 10; i++) { Assert.True(sut.HasPartitions); }
        Assert.Equal(2, source.EnumeratorCount); // asking for more partitions does not touch the source
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient, true)]
    [InlineData(PartitionerLifetime.Scoped, false)]
    public void GetEnumerator_ShouldDetermineLifetimeOfFile_ByLifetime(PartitionerLifetime lifetime, bool expected)
    {
        var path = Path.Combine(AppContext.BaseDirectory, $"{Guid.NewGuid():N}.txt");
        File.WriteAllLines(path, new[] { "a", "b", "c", "d", "e" });
        try
        {
            var sut = Create(ReadLines(path), 2, lifetime);

            Assert.Equal(new[] { "a", "b" }, sut.ToArray());
            Assert.Equal(expected, CanOpenExclusively(path));

            sut.Dispose();
            Assert.True(CanOpenExclusively(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory] // the elements of a partition are all provided, but the iteration never got to look beyond the last one
    [InlineData(false)]
    [InlineData(true)]
    public void HasPartitions_ShouldGiveOneEmptyPartition_WhenIterationWasStoppedAtLastElement_UsingTransient(bool readByIndex)
    {
        foreach (var stop in new Func<PartitionerEnumerable<int>, List<int>>[] { sut => sut.Take(3).ToList(), StopAtThirdElement })
        {
            var sut = Create(CreateRepeatable(3, readByIndex), 3, PartitionerLifetime.Transient);

            Assert.Equal(new[] { 1, 2, 3 }, stop(sut));

            Assert.True(sut.HasPartitions);
            Assert.Empty(Assert.Single(ReadPartitions(sut))); // one, thus a loop on HasPartitions ends
            Assert.Equal(3, sut.IteratedCount);
        }

        List<int> StopAtThirdElement(PartitionerEnumerable<int> sut)
        {
            var delivered = new List<int>();
            foreach (var element in sut)
            {
                delivered.Add(element);
                if (delivered.Count == 3) { break; }
            }
            return delivered;
        }
    }

    [Fact]
    public void GetEnumerator_ShouldProvideRemainingElements_WhenIterationWasStoppedAtLastElementOfPartition_UsingTransient()
    {
        var sut = Create(Enumerate(4), 3, PartitionerLifetime.Transient);

        Assert.Equal(new[] { 1, 2, 3 }, sut.Take(3).ToArray());

        Assert.Equal(new[] { 4 }, Assert.Single(ReadPartitions(sut)));
    }

    [Fact] // not a guarantee, but the documented reason to choose Scoped
    public void GetEnumerator_ShouldLoseElements_WhenSourceIsDestructive_UsingTransient()
    {
        var queue = new Queue<int>(new[] { 1, 2, 3, 4, 5, 6, 7 });
        var sut = Create(Drain(queue), 3, PartitionerLifetime.Transient);

        var delivered = ReadPartitions(sut).SelectMany(partition => partition).ToList();

        Assert.Equal(new[] { 1, 2, 3 }, delivered); // 4 was read ahead; 5, 6 and 7 were skipped in place of 1, 2 and 3
        Assert.Empty(queue);
    }

    [Fact]
    public void GetEnumerator_ShouldRepeatSideEffects_WhenSourceIsLazy_UsingTransient()
    {
        var produced = new List<int>();
        var sut = Create(Produce(), 3, PartitionerLifetime.Transient);

        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, ReadPartitions(sut).SelectMany(partition => partition));
        Assert.Equal(new[] { 1, 2, 3, 4, 1, 2, 3, 4, 5, 6 }, produced);

        IEnumerable<int> Produce()
        {
            for (var i = 1; i <= 6; i++)
            {
                produced.Add(i);
                yield return i;
            }
        }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void GetEnumerator_ShouldEnumerateSourceOnce_WhenElementsFitInOnePartition_UsingTransient(int count)
    {
        var source = new TrackingEnumerable<int>(Enumerate(count));
        var sut = Create(source, 3, PartitionerLifetime.Transient);

        Assert.Single(ReadPartitions(sut));

        Assert.Equal(1, source.EnumeratorCount); // a source that can only be enumerated once works up to this size
    }

    [Fact]
    public void GetEnumerator_ShouldReflectChanges_WhenForwardOnlyCollectionIsModifiedBetweenPartitions_UsingTransient()
    {
        var source = new LinkedList<int>(new[] { 1, 2, 3 });
        var sut = Create(source, 2, PartitionerLifetime.Transient);

        Assert.Equal(new[] { 1, 2 }, sut.ToArray());
        source.AddLast(4);

        Assert.Equal(new[] { 3, 4 }, sut.ToArray());
        Assert.False(sut.HasPartitions);
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient, false)]
    [InlineData(PartitionerLifetime.Scoped, true)]
    public void HasPartitions_ShouldDependOnLifetime_WhenListGrowsAfterItsLastElementWasRead(PartitionerLifetime lifetime, bool expected)
    {
        var source = new List<int> { 1, 2, 3 };
        var sut = Create(source, 3, lifetime);

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        source.Add(4);

        Assert.Equal(expected, sut.HasPartitions); // Transient found the end while it read the partition; a loop that adds an element per element would otherwise not end
        Assert.Equal(new[] { 4 }, sut.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetEnumerator_ShouldSurfaceFailureOnceInNextPartition_WhenItOccursRightAfterFullPartition_UsingTransient(bool askForPartitions)
    {
        var failure = new IOException();
        var isAvailable = false;
        var sut = Create(Unstable(), 3, PartitionerLifetime.Transient);

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray()); // the failure was met while looking ahead; the partition is not affected
        if (askForPartitions) { Assert.True(sut.HasPartitions); } // a loop that handles failures in its body relies on this not to throw
        Assert.Same(failure, Assert.Throws<IOException>(() => sut.ToArray()));

        isAvailable = true;
        Assert.True(sut.HasPartitions);
        Assert.Equal(new[] { 4, 5 }, sut.ToArray()); // released and repeatable, thus another attempt is possible
        Assert.False(sut.HasPartitions);

        IEnumerable<int> Unstable()
        {
            for (var i = 1; i <= 5; i++)
            {
                if (i == 4 && !isAvailable) { throw failure; }
                yield return i;
            }
        }
    }

    [Fact]
    public void GetEnumerator_ShouldResumeAtFailedElement_WhenElementCouldNotBeRetrieved_UsingTransient()
    {
        var source = new TrackingEnumerable<int>(Enumerate(3)) { UnavailableElement = 2 };
        var sut = Create(source, 3, PartitionerLifetime.Transient);
        var delivered = new List<int>();

        Assert.Same(source.Failure, Assert.Throws<IOException>(() => { foreach (var element in sut) { delivered.Add(element); } }));
        Assert.Equal(1, sut.IteratedCount); // an element that was not provided does not count
        Assert.Equal(1, source.DisposedCount);

        source.UnavailableElement = null;
        delivered.AddRange(sut);

        Assert.Equal(new[] { 1, 2, 3 }, delivered);
    }

    [Fact]
    public void HasPartitions_ShouldRemainFalse_WhenAnotherEnumeratorHasFoundTheEnd_UsingTransient()
    {
        var sut = Create(Enumerate(2), 1, PartitionerLifetime.Transient);

        using (var x = sut.GetEnumerator())
        using (var y = sut.GetEnumerator())
        {
            Assert.True(x.MoveNext());
            Assert.True(y.MoveNext());
            Assert.False(y.MoveNext()); // finds the end
            Assert.False(x.MoveNext()); // meets element 2, which is already provided
        }

        Assert.False(sut.HasPartitions);
    }

    // More than one enumerator of a partition: what one of them finds out replaces what another found out earlier.

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetEnumerator_ShouldNotSurfaceObsoleteFailure_WhenAnotherEnumeratorHasReadFurther_UsingTransient(bool isPersistent)
    {
        var failure = new IOException();
        var isAvailable = false;
        var sut = Create(Unstable(), 2, PartitionerLifetime.Transient);
        var delivered = new List<int>();

        using (var x = sut.GetEnumerator())
        using (var y = sut.GetEnumerator())
        {
            Assert.True(x.MoveNext());
            delivered.Add(x.Current);
            Assert.True(y.MoveNext());
            delivered.Add(y.Current);
            Assert.True(x.MoveNext());
            delivered.Add(x.Current);
            Assert.False(x.MoveNext()); // meets the failure of element 4 while looking ahead

            isAvailable = !isPersistent;
            if (isPersistent)
            {
                Assert.Same(failure, Assert.Throws<IOException>(() => y.MoveNext())); // reported here, thus not once more
            }
            else
            {
                Assert.True(y.MoveNext());
                delivered.Add(y.Current);
            }
        }

        isAvailable = true;
        delivered.AddRange(ReadPartitions(sut).SelectMany(partition => partition));

        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, delivered);
        Assert.True(sut.IsCompleted);

        IEnumerable<int> Unstable()
        {
            for (var i = 1; i <= 6; i++)
            {
                if (i == 4 && !isAvailable) { throw failure; }
                yield return i;
            }
        }
    }

    [Fact]
    public void GetEnumerator_ShouldNotReadAhead_WhenAnotherEnumeratorHasReadFurther_UsingTransient()
    {
        var source = new TrackingEnumerable<int>(Enumerate(4));
        var sut = Create(source, 1, PartitionerLifetime.Transient);

        using (var x = sut.GetEnumerator())
        using (var y = sut.GetEnumerator())
        {
            Assert.True(x.MoveNext());
            Assert.True(y.MoveNext());
            var reads = source.ReadCount;

            Assert.False(x.MoveNext());

            Assert.Equal(reads, source.ReadCount); // the next element of x is the one that y has provided
            Assert.Equal(1, source.DisposedCount);
        }
    }

    [Fact]
    public void GetEnumerator_ShouldNotConcludeEndOfSequence_WhenAnotherEnumeratorHasReadFurther_UsingTransient()
    {
        var elements = new List<int> { 1, 2, 3 };
        var sut = Create(Snapshot(), 4, PartitionerLifetime.Transient);

        using (var x = sut.GetEnumerator())
        using (var y = sut.GetEnumerator())
        {
            Assert.True(x.MoveNext());
            elements.AddRange(new[] { 4, 5 });
            for (var i = 2; i <= 4; i++)
            {
                Assert.True(y.MoveNext());
                Assert.Equal(i, y.Current);
            }
            Assert.False(x.MoveNext()); // the end of an enumeration that began before 4 and 5 were added
        }

        Assert.False(sut.IsCompleted);
        Assert.True(sut.HasPartitions);
        Assert.Equal(new[] { 5 }, sut.ToArray());
        Assert.True(sut.IsCompleted);

        IEnumerable<int> Snapshot()
        {
            foreach (var element in elements.ToArray()) { yield return element; }
        }
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient)]
    [InlineData(PartitionerLifetime.Scoped)]
    public void Dispose_ShouldPreventSourceFromBeingRead_WhenLastElementOfPartitionWasProvided(PartitionerLifetime lifetime)
    {
        var source = new TrackingEnumerable<int>(Enumerate(9));
        var sut = Create(source, 3, lifetime);

        using (var partition = sut.GetEnumerator())
        {
            for (var i = 0; i < 3; i++) { Assert.True(partition.MoveNext()); }
            sut.Dispose();

            for (var i = 0; i < 3; i++) { Assert.False(partition.MoveNext()); }

            Assert.Equal(3, source.ReadCount); // no reading ahead on behalf of a partitioner that is disposed
            Assert.Equal(1, source.DisposedCount);
        }

        Assert.Equal(1, source.DisposedCount);
        Assert.False(sut.IsCompleted);
        Assert.False(sut.HasPartitions);
    }

    // The progress as seen from the outside. IteratedCount and CurrentPartition describe the elements that were provided, not the ones that were read.

    [Theory]
    [InlineData(1, 1, new[] { 1 })]
    [InlineData(3, 1, new[] { 1, 2, 3 })]
    [InlineData(2, 3, new[] { 1, 1 })]
    [InlineData(3, 3, new[] { 1, 1, 1 })]
    [InlineData(4, 3, new[] { 1, 1, 1, 2 })]
    [InlineData(6, 3, new[] { 1, 1, 1, 2, 2, 2 })]
    [InlineData(7, 3, new[] { 1, 1, 1, 2, 2, 2, 3 })]
    [InlineData(3, int.MaxValue, new[] { 1, 1, 1 })]
    public void CurrentPartition_ShouldFollowProvidedElements(int count, int partitionSize, int[] expected)
    {
        ForEachLifetimeAndKindOfSource(count, partitionSize, sut =>
        {
            var partitions = new List<int>();
            Assert.Equal(0, sut.CurrentPartition);

            while (sut.HasPartitions)
            {
                foreach (var element in sut)
                {
                    Assert.Equal(element, sut.IteratedCount); // the elements are numbered from 1
                    partitions.Add(sut.CurrentPartition);
                }
                Assert.True(partitions.Count <= count, "The partitioner provides too many elements.");
            }

            Assert.Equal(expected, partitions);
            Assert.Equal(expected.Last(), sut.CurrentPartition); // finding the end is not progress
        });
    }

    [Fact]
    public void CurrentPartition_ShouldBeZero_UntilFirstElementIsProvided()
    {
        ForEachLifetimeAndKindOfSource(3, 3, sut =>
        {
            using (sut.GetEnumerator())
            using (sut.GetEnumerator())
            {
                Assert.True(sut.HasPartitions);
                Assert.Equal(0, sut.CurrentPartition); // obtaining enumerators is not progress
                Assert.Equal(0, sut.IteratedCount);
            }
        });
        ForEachLifetimeAndKindOfSource(0, 3, sut =>
        {
            Assert.Empty(sut);
            Assert.False(sut.HasPartitions);
            Assert.Equal(0, sut.CurrentPartition);
            Assert.Equal(0, sut.IteratedCount);
        });
    }

    [Fact]
    public void CurrentPartition_ShouldNotIncludeElementThatIsReadAhead()
    {
        ForEachLifetimeAndKindOfSource(4, 3, sut =>
        {
            Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
            Assert.True(sut.HasPartitions);

            Assert.Equal(1, sut.CurrentPartition);
            Assert.Equal(3, sut.IteratedCount);
        });
    }

    [Fact]
    public void CurrentPartition_ShouldBeIndependentOfHowIterationsAreStopped()
    {
        ForEachLifetimeAndKindOfSource(7, 3, sut =>
        {
            Assert.Equal(1, sut.First());
            Assert.Equal(1, sut.CurrentPartition);
            foreach (var element in sut) { break; }
            Assert.Equal(1, sut.CurrentPartition);
            Assert.Equal(new[] { 3, 4 }, sut.Take(2).ToArray()); // the third iteration, yet the second partition
            Assert.Equal(2, sut.CurrentPartition);
            Assert.Equal(4, sut.IteratedCount);
        });
    }

    [Fact]
    public void CurrentPartition_ShouldBeShared_WhenTwoEnumeratorsAreOpen()
    {
        ForEachLifetimeAndKindOfSource(4, 2, sut =>
        {
            var partitions = new List<int>();
            using (var x = sut.GetEnumerator())
            using (var y = sut.GetEnumerator())
            {
                for (var i = 0; i < 2; i++)
                {
                    Assert.True(x.MoveNext());
                    partitions.Add(sut.CurrentPartition);
                    Assert.True(y.MoveNext());
                    partitions.Add(sut.CurrentPartition);
                }
            }
            Assert.Equal(new[] { 1, 1, 2, 2 }, partitions);
        });
    }

    [Fact]
    public void CurrentPartition_ShouldNotChange_WhenMovedBeyondEndOrDisposed()
    {
        ForEachLifetimeAndKindOfSource(4, 3, sut =>
        {
            ReadPartitions(sut);
            using (var partition = sut.GetEnumerator())
            {
                for (var i = 0; i < 3; i++) { Assert.False(partition.MoveNext()); }
            }
            sut.Dispose();

            Assert.Equal(2, sut.CurrentPartition);
            Assert.Equal(4, sut.IteratedCount);
        });
        ForEachLifetimeAndKindOfSource(4, 3, sut =>
        {
            sut.Dispose();

            Assert.Equal(0, sut.CurrentPartition);
            Assert.Equal(0, sut.IteratedCount);
        });
        ForEachLifetimeAndKindOfSource(7, 3, sut =>
        {
            Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
            Assert.Equal(4, sut.First());
            sut.Dispose();

            Assert.Equal(2, sut.CurrentPartition);
            Assert.Equal(4, sut.IteratedCount);
        });
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient)]
    [InlineData(PartitionerLifetime.Scoped)]
    public void CurrentPartition_ShouldNotIncludeElement_WhenItCouldNotBeRead(PartitionerLifetime lifetime)
    {
        var failsToMove = Create(FailAfter(4), 2, lifetime);
        Assert.Equal(new[] { 1, 2 }, failsToMove.ToArray());
        Assert.Equal(new[] { 3, 4 }, failsToMove.ToArray());
        Assert.Throws<IOException>(() => failsToMove.ToArray());
        Assert.Equal(2, failsToMove.CurrentPartition);
        Assert.Equal(4, failsToMove.IteratedCount);

        var failsToRetrieve = Create(new TrackingEnumerable<int>(Enumerate(6)) { UnavailableElement = 1 }, 2, lifetime);
        Assert.Throws<IOException>(() => failsToRetrieve.ToArray());
        Assert.Equal(0, failsToRetrieve.CurrentPartition);
        Assert.Equal(0, failsToRetrieve.IteratedCount);
    }

    // The outcome as seen from the outside. IsCompleted reports what was found; HasPartitions controls a loop, and is the one that may look.

    [Fact]
    public void IsCompleted_ShouldBeFalse_UntilEndOfEmptySequenceIsFound()
    {
        ForEachLifetimeAndKindOfSource(0, 3, sut =>
        {
            Assert.False(sut.IsCompleted);
            Assert.True(sut.HasPartitions);
            Assert.False(sut.IsCompleted); // HasPartitions does not look before the first iteration

            Assert.Empty(sut);

            Assert.True(sut.IsCompleted);
            Assert.False(sut.HasPartitions);
        });
    }

    [Fact]
    public void IsCompleted_ShouldBeTrue_WhenLastPartitionIsPartial()
    {
        ForEachLifetimeAndKindOfSource(4, 3, sut =>
        {
            Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
            Assert.False(sut.IsCompleted);
            Assert.Equal(new[] { 4 }, sut.ToArray());

            Assert.True(sut.IsCompleted);
            Assert.False(sut.HasPartitions);
        });
    }

    [Fact]
    public void IsCompleted_ShouldBeTrue_WhenLastPartitionIsFullAndEndIsFound()
    {
        ForEachLifetimeAndKindOfSource(6, 3, sut =>
        {
            Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
            Assert.Equal(new[] { 4, 5, 6 }, sut.ToArray());

            Assert.Equal(sut.PartitionLifetime == PartitionerLifetime.Transient, sut.IsCompleted); // Transient reads ahead as part of the iteration
            Assert.False(sut.HasPartitions);
            Assert.True(sut.IsCompleted);
        });
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient)]
    [InlineData(PartitionerLifetime.Scoped)]
    public void IsCompleted_ShouldNeverTouchSource(PartitionerLifetime lifetime)
    {
        var source = new TrackingEnumerable<int>(Enumerate(6));
        var sut = Create(source, 3, lifetime);

        AssertUntouched(false);
        foreach (var element in sut) { AssertUntouched(false); }
        AssertUntouched(false);
        Assert.Equal(new[] { 4, 5, 6 }, sut.ToArray());
        AssertUntouched(sut.IsCompleted);
        Assert.False(sut.HasPartitions);
        AssertUntouched(true);
        sut.Dispose();
        AssertUntouched(true);

        void AssertUntouched(bool expected)
        {
            var before = new[] { source.EnumeratorCount, source.ReadCount, source.DisposedCount };
            for (var i = 0; i < 10; i++) { Assert.Equal(expected, sut.IsCompleted); }
            Assert.Equal(before, new[] { source.EnumeratorCount, source.ReadCount, source.DisposedCount });
        }
    }

    [Fact]
    public void IsCompleted_ShouldBeFalse_WhenDisposedBeforeEndIsFound()
    {
        ForEachLifetimeAndKindOfSource(3, 3, sut =>
        {
            sut.Dispose();
            Assert.False(sut.IsCompleted);
        });
        ForEachLifetimeAndKindOfSource(6, 3, sut =>
        {
            Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
            sut.Dispose();
            Assert.False(sut.IsCompleted);
            Assert.False(sut.HasPartitions); // the same answer as for a completed iteration, hence IsCompleted
        });
        ForEachLifetimeAndKindOfSource(2, 3, sut =>
        {
            using (var partition = sut.GetEnumerator())
            {
                Assert.True(partition.MoveNext());
                sut.Dispose();
                Assert.False(partition.MoveNext());
            }
            Assert.False(sut.IsCompleted); // the partition ended, the sequence did not
        });
    }

    [Fact]
    public void IsCompleted_ShouldRemainTrue_WhenDisposedAfterEndIsFound()
    {
        ForEachLifetimeAndKindOfSource(4, 3, sut =>
        {
            ReadPartitions(sut);
            sut.Dispose();

            Assert.True(sut.IsCompleted);
            Assert.True(sut.Disposed);
        });
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient)]
    [InlineData(PartitionerLifetime.Scoped)]
    public void IsCompleted_ShouldBeFalse_WhenSourceFails(PartitionerLifetime lifetime)
    {
        var failsToMove = Create(FailAfter(1), 3, lifetime);
        Assert.Throws<IOException>(() => failsToMove.ToArray());
        Assert.False(failsToMove.IsCompleted);
        Assert.Equal(lifetime == PartitionerLifetime.Transient, failsToMove.HasPartitions); // Transient can try again
        if (lifetime == PartitionerLifetime.Scoped) { Assert.Empty(failsToMove); }
        Assert.False(failsToMove.IsCompleted); // nor is it the end when there is nothing more to get

        var failsToRetrieve = Create(new TrackingEnumerable<int>(Enumerate(3)) { UnavailableElement = 3 }, 3, lifetime);
        Assert.Throws<IOException>(() => failsToRetrieve.ToArray());
        Assert.False(failsToRetrieve.IsCompleted);
    }

    [Fact]
    public void IsCompleted_ShouldNotSurfaceFailure_WhenItOccurredRightAfterFullPartition_UsingTransient()
    {
        var isAvailable = false;
        var sut = Create(Unstable(), 3, PartitionerLifetime.Transient);

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        for (var i = 0; i < 3; i++) { Assert.False(sut.IsCompleted); }
        Assert.Throws<IOException>(() => sut.ToArray());
        Assert.False(sut.IsCompleted);

        isAvailable = true;
        Assert.Equal(new[] { 4 }, sut.ToArray());
        Assert.True(sut.IsCompleted);

        IEnumerable<int> Unstable()
        {
            for (var i = 1; i <= 4; i++)
            {
                if (i == 4 && !isAvailable) { throw new IOException(); }
                yield return i;
            }
        }
    }

    [Fact]
    public void IsCompleted_ShouldBeFalse_WhenSourceFailsRightAfterFullPartition_UsingScoped()
    {
        var sut = Create(FailAfter(3), 3, PartitionerLifetime.Scoped);

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToArray());
        Assert.False(sut.IsCompleted);
        Assert.Throws<IOException>(() => sut.HasPartitions);

        Assert.False(sut.HasPartitions);
        Assert.False(sut.IsCompleted); // a loop on HasPartitions ends here, but not because of the end
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient)]
    [InlineData(PartitionerLifetime.Scoped)]
    public void IsCompleted_ShouldFollowIteration_WhenListGrowsAfterEndWasFound(PartitionerLifetime lifetime)
    {
        var source = new List<int> { 1, 2 };
        var sut = Create(source, 3, lifetime);
        Assert.Equal(new[] { 1, 2 }, sut.ToArray());
        Assert.True(sut.IsCompleted);

        source.AddRange(new[] { 3, 4 });
        Assert.True(sut.IsCompleted); // reports what was found, and nobody has looked since

        Assert.Equal(3, sut.First());
        Assert.False(sut.IsCompleted);
        Assert.True(sut.HasPartitions);

        Assert.Equal(new[] { 4 }, sut.ToArray());
        Assert.True(sut.IsCompleted);
        Assert.False(sut.HasPartitions);
        Assert.Equal(4, sut.IteratedCount);
    }

    [Fact]
    public void IsCompleted_ShouldBeFalse_WhenIterationIsResumedAndFails_UsingTransient()
    {
        var isExtended = false;
        var sut = Create(Extendable(), 3, PartitionerLifetime.Transient);
        Assert.Equal(new[] { 1, 2 }, sut.ToArray());
        Assert.True(sut.IsCompleted);

        isExtended = true;
        Assert.Throws<IOException>(() => sut.ToArray());

        Assert.False(sut.IsCompleted);
        Assert.True(sut.HasPartitions);

        IEnumerable<int> Extendable()
        {
            yield return 1;
            yield return 2;
            if (isExtended) { throw new IOException(); }
        }
    }

    private static void ForEachLifetimeAndKindOfSource(int count, int partitionSize, Action<PartitionerEnumerable<int>> assert)
    {
        foreach (var lifetime in Lifetimes)
        {
            foreach (var readByIndex in new[] { false, true }) { assert(Create(CreateRepeatable(count, readByIndex), partitionSize, lifetime)); }
        }
    }

    private static PartitionerEnumerable<T> Create<T>(IEnumerable<T> source, int partitionSize, PartitionerLifetime lifetime)
    {
        return new PartitionerEnumerable<T>(source, o =>
        {
            o.PartitionSize = partitionSize;
            o.PartitionLifetime = lifetime;
        });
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

    private static IEnumerable<string> ReadLines(string path)
    {
        using (var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None)))
        {
            for (var line = reader.ReadLine(); line != null; line = reader.ReadLine()) { yield return line; }
        }
    }

    private static bool CanOpenExclusively(string path)
    {
        try
        {
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { return true; }
        }
        catch (IOException)
        {
            return false;
        }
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

        public IOException Failure { get; } = new IOException("The element is not available.");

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
                    if (_owner.ReadCount == _owner.UnavailableElement) { throw _owner.Failure; }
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
