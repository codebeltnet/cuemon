using System;
using System.Collections.Generic;
using System.Linq;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Collections.Generic;
/// <summary>
/// Tests for the <see cref="PartitionerCollection{T}"/> class.
/// </summary>
public class PartitionerCollectionTest : Test
{
    public PartitionerCollectionTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData(0, 3, 0)]
    [InlineData(1, 3, 1)]
    [InlineData(2, 3, 1)]
    [InlineData(3, 3, 1)]
    [InlineData(4, 3, 2)]
    [InlineData(6, 3, 2)]
    [InlineData(7, 3, 3)]
    [InlineData(10, 1, 10)]
    [InlineData(10, int.MaxValue, 1)]
    public void PartitionsCount_ShouldReturnNumberOfPartitionsRequiredToIterateEveryElement(int count, int partitionSize, int expected)
    {
        var sut = Create(CreateCollection(count, true), partitionSize, PartitionerLifetime.Transient);

        Assert.Equal(expected, sut.PartitionsCount);
        Assert.Equal(count, sut.Count);
        Assert.Equal(count, sut.Remaining);
        Assert.Equal(partitionSize, sut.PartitionSize);
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient, 6, false, new[] { 6, 3, 0 })]
    [InlineData(PartitionerLifetime.Scoped, 6, false, new[] { 6, 3, 0 })]
    [InlineData(PartitionerLifetime.Transient, 6, true, new[] { 6, 3, 0 })]
    [InlineData(PartitionerLifetime.Scoped, 6, true, new[] { 6, 3, 0 })]
    [InlineData(PartitionerLifetime.Transient, 7, false, new[] { 7, 4, 1, 0 })]
    [InlineData(PartitionerLifetime.Scoped, 7, false, new[] { 7, 4, 1, 0 })]
    [InlineData(PartitionerLifetime.Transient, 7, true, new[] { 7, 4, 1, 0 })]
    [InlineData(PartitionerLifetime.Scoped, 7, true, new[] { 7, 4, 1, 0 })]
    [InlineData(PartitionerLifetime.Transient, 2, false, new[] { 2, 0 })]
    [InlineData(PartitionerLifetime.Scoped, 2, false, new[] { 2, 0 })]
    [InlineData(PartitionerLifetime.Transient, 2, true, new[] { 2, 0 })]
    [InlineData(PartitionerLifetime.Scoped, 2, true, new[] { 2, 0 })]
    public void Remaining_ShouldReflectProgress_WhileHavingPartitions(PartitionerLifetime lifetime, int count, bool readByIndex, int[] expected)
    {
        var sut = Create(CreateCollection(count, readByIndex), 3, lifetime);
        var remaining = new List<int> { sut.Remaining };
        var delivered = new List<int>();

        while (sut.HasPartitions)
        {
            delivered.AddRange(sut.ToArray());
            remaining.Add(sut.Remaining);
            Assert.True(remaining.Count <= 25, "The partitioner does not make progress."); // a regression should fail, not hang
        }

        Assert.Equal(expected, remaining);
        Assert.Equal(Enumerable.Range(1, count), delivered);
        Assert.Equal(sut.PartitionsCount, remaining.Count - 1);
        Assert.Equal(count, sut.Count);
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient, false)]
    [InlineData(PartitionerLifetime.Scoped, false)]
    [InlineData(PartitionerLifetime.Transient, true)]
    [InlineData(PartitionerLifetime.Scoped, true)]
    public void Remaining_ShouldCountUndeliveredElements_WhenPartitionIsPartiallyConsumed(PartitionerLifetime lifetime, bool readByIndex)
    {
        var sut = Create(CreateCollection(7, readByIndex), 3, lifetime);

        foreach (var element in sut)
        {
            if (element == 2) { break; }
        }

        Assert.Equal(5, sut.Remaining);
        Assert.True(sut.HasPartitions);
        Assert.Equal(5, sut.Remaining); // asking for more partitions does not deliver an element
        Assert.Equal(new[] { 3, 4, 5 }, sut.ToArray());
        Assert.Equal(2, sut.Remaining);
        Assert.Equal(3, sut.PartitionsCount); // describes the collection as a whole and is not affected by progress
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient, false)]
    [InlineData(PartitionerLifetime.Scoped, false)]
    [InlineData(PartitionerLifetime.Transient, true)]
    [InlineData(PartitionerLifetime.Scoped, true)]
    public void HasPartitions_ShouldAgreeWithRemaining_WhenMovedBeyondEndOfPartition(PartitionerLifetime lifetime, bool readByIndex)
    {
        var sut = Create(CreateCollection(6, readByIndex), 3, lifetime);

        using (var partition = sut.GetEnumerator())
        {
            for (var i = 0; i < 3; i++) { Assert.True(partition.MoveNext()); }
            for (var i = 0; i < 4; i++) { Assert.False(partition.MoveNext()); } // one attempt more than there are elements remaining
        }

        Assert.Equal(3, sut.Remaining);
        Assert.True(sut.HasPartitions); // otherwise a loop on HasPartitions ends with elements remaining
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient, false)]
    [InlineData(PartitionerLifetime.Scoped, false)]
    [InlineData(PartitionerLifetime.Transient, true)]
    [InlineData(PartitionerLifetime.Scoped, true)]
    public void GetEnumerator_ShouldProvideOneEmptyPartition_WhenCollectionIsEmpty(PartitionerLifetime lifetime, bool readByIndex)
    {
        var sut = Create(CreateCollection(0, readByIndex), 3, lifetime);

        Assert.Equal(0, sut.PartitionsCount);
        Assert.True(sut.HasPartitions); // always true until the first iteration
        Assert.Empty(sut.ToArray());
        Assert.False(sut.HasPartitions);
        Assert.Equal(0, sut.Remaining);
    }

    [Fact]
    public void Ctor_ShouldUsePartitionSizeOf128_WhenNotSpecified()
    {
        var sut = new PartitionerCollection<int>(CreateCollection(129, true));

        Assert.Equal(128, sut.PartitionSize);
        Assert.Equal(2, sut.PartitionsCount);
    }

    [Theory]
    [InlineData(0, PartitionerLifetime.Transient)]
    [InlineData(-1, PartitionerLifetime.Transient)]
    [InlineData(3, (PartitionerLifetime)(-1))]
    [InlineData(3, (PartitionerLifetime)2)]
    public void Ctor_ShouldThrowArgumentException_WhenSetupIsInvalid(int partitionSize, PartitionerLifetime lifetime)
    {
        var ex = Assert.Throws<ArgumentException>(() => Create(CreateCollection(3, true), partitionSize, lifetime));

        Assert.Equal("setup", ex.ParamName);
        Assert.IsType<InvalidOperationException>(ex.InnerException);
    }

    [Fact]
    public void Ctor_ShouldThrowArgumentNullException_WhenSourceIsNull()
    {
        Assert.Equal("source", Assert.Throws<ArgumentNullException>(() => new PartitionerCollection<int>(null)).ParamName);
    }

    [Fact]
    public void Ctor_ShouldThrowArgumentNullException_WhenSourceIsNull_BeforeValidatingSetup()
    {
        var setupInvoked = false;
        var ex = Assert.Throws<ArgumentNullException>(() => new PartitionerCollection<int>(null, o =>
        {
            setupInvoked = true;
            o.PartitionSize = 0;
        }));

        Assert.Equal("source", ex.ParamName);
        Assert.False(setupInvoked);
    }

    [Fact]
    public void Ctor_ShouldInvokeSetupOnce_AndCaptureConfiguration()
    {
        var invocations = 0;
        PartitionerOptions captured = null;
        var sut = new PartitionerCollection<int>(CreateCollection(7, false), o =>
        {
            invocations++;
            o.PartitionSize = 3;
            o.PartitionLifetime = PartitionerLifetime.Scoped;
            captured = o;
        });

        captured.PartitionSize = 1;
        captured.PartitionLifetime = PartitionerLifetime.Transient;

        Assert.Equal(1, invocations);
        Assert.Equal(3, sut.PartitionSize);
        Assert.Equal(PartitionerLifetime.Scoped, sut.PartitionLifetime);
        Assert.Equal(3, sut.PartitionsCount);
    }

    [Fact]
    public void Ctor_ShouldUseTransient_WhenSetupIsOmittedOrNull()
    {
        AssertEnumeratedOncePerPartition(source => new PartitionerCollection<int>(source), 128);
        AssertEnumeratedOncePerPartition(source => new PartitionerCollection<int>(source, null), 128);
        AssertEnumeratedOncePerPartition(source => new PartitionerCollection<int>(source, o => o.PartitionSize = 2), 2);
    }

    // The constructor that accepts a size; it is obsolete, but existing callers rely on its contract.

#pragma warning disable CS0618 // Type or member is obsolete
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Ctor_ShouldThrowArgumentOutOfRangeException_WhenPartitionSizeIsInvalid_UsingObsoleteOverload(int partitionSize)
    {
        Assert.Equal("partitionSize", Assert.Throws<ArgumentOutOfRangeException>(() => new PartitionerCollection<int>(CreateCollection(3, true), partitionSize)).ParamName);
        Assert.Equal("partitionSize", Assert.Throws<ArgumentOutOfRangeException>(() => new PartitionerCollection<int>(null, partitionSize)).ParamName); // the size is validated first
    }

    [Fact]
    public void Ctor_ShouldUseTransient_UsingObsoleteOverload()
    {
        AssertEnumeratedOncePerPartition(source => new PartitionerCollection<int>(source, partitionSize: 2), 2);
    }
#pragma warning restore CS0618 // Type or member is obsolete

    [Theory]
    [InlineData(PartitionerLifetime.Transient)]
    [InlineData(PartitionerLifetime.Scoped)]
    public void CurrentPartition_ShouldEndAtPartitionsCount(PartitionerLifetime lifetime)
    {
        var sut = Create(CreateCollection(7, false), 3, lifetime);
        var progress = new List<string>();

        while (sut.HasPartitions)
        {
            sut.ToArray();
            progress.Add($"{sut.CurrentPartition}/{sut.PartitionsCount} {sut.IteratedCount}/{sut.Count} {sut.Remaining}");
            Assert.True(progress.Count <= 25, "The partitioner does not make progress.");
        }

        Assert.Equal(new[] { "1/3 3/7 4", "2/3 6/7 1", "3/3 7/7 0" }, progress);
        Assert.True(sut.IsCompleted);
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient)]
    [InlineData(PartitionerLifetime.Scoped)]
    public void PartitionsCount_ShouldNotReflectElementsAddedAfterConstruction(PartitionerLifetime lifetime)
    {
        var source = new List<int> { 1, 2, 3 };
        var sut = Create(source, 2, lifetime);
        Assert.Equal(new[] { 1, 2 }, sut.ToArray());
        source.AddRange(new[] { 4, 5 });

        Assert.Equal(new[] { 3, 4 }, sut.ToArray());
        Assert.Equal(new[] { 5 }, sut.ToArray());

        Assert.Equal(3, sut.Count);
        Assert.Equal(2, sut.PartitionsCount);
        Assert.Equal(3, sut.CurrentPartition); // follows the elements that were provided, hence beyond PartitionsCount
        Assert.True(sut.IsCompleted);
    }

    [Fact]
    public void Ctor_ShouldUseSpecifiedLifetime()
    {
        AssertEnumeratedOncePerPartition(source => Create(source, 2, PartitionerLifetime.Transient), 2);

        var source = new LinkedList<int>(new[] { 1, 2, 3 });
        using (var sut = Create(source, 2, PartitionerLifetime.Scoped))
        {
            Assert.Equal(new[] { 1, 2 }, sut.ToArray());
            source.AddLast(4);

            Assert.Throws<InvalidOperationException>(() => sut.ToArray()); // the shared enumerator is invalidated
        }
    }

    private static void AssertEnumeratedOncePerPartition(Func<ICollection<int>, PartitionerCollection<int>> create, int size)
    {
        var source = new LinkedList<int>(Enumerable.Range(1, size + 1));
        var sut = create(source);

        Assert.Equal(Enumerable.Range(1, size), sut.ToArray());
        source.AddLast(size + 2);

        Assert.Equal(new[] { size + 1, size + 2 }, sut.ToArray()); // a shared enumerator does not survive the modification
    }

    private static PartitionerCollection<int> Create(ICollection<int> source, int partitionSize, PartitionerLifetime lifetime)
    {
        return new PartitionerCollection<int>(source, o =>
        {
            o.PartitionSize = partitionSize;
            o.PartitionLifetime = lifetime;
        });
    }

    private static ICollection<int> CreateCollection(int count, bool readByIndex)
    {
        var elements = Enumerable.Range(1, count);
        return readByIndex ? elements.ToList() : new LinkedList<int>(elements); // a linked list is a collection without an index
    }
}
