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
        var sut = new PartitionerCollection<int>(CreateCollection(count, true), partitionSize);

        Assert.Equal(expected, sut.PartitionsCount);
        Assert.Equal(count, sut.Count);
        Assert.Equal(count, sut.Remaining);
        Assert.Equal(partitionSize, sut.PartitionSize);
    }

    [Theory]
    [InlineData(6, false, new[] { 6, 3, 0 })]
    [InlineData(6, true, new[] { 6, 3, 0 })]
    [InlineData(7, false, new[] { 7, 4, 1, 0 })]
    [InlineData(7, true, new[] { 7, 4, 1, 0 })]
    [InlineData(2, false, new[] { 2, 0 })]
    [InlineData(2, true, new[] { 2, 0 })]
    public void Remaining_ShouldReflectProgress_WhileHavingPartitions(int count, bool readByIndex, int[] expected)
    {
        var sut = new PartitionerCollection<int>(CreateCollection(count, readByIndex), 3);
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
    [InlineData(false)]
    [InlineData(true)]
    public void Remaining_ShouldCountUndeliveredElements_WhenPartitionIsPartiallyConsumed(bool readByIndex)
    {
        var sut = new PartitionerCollection<int>(CreateCollection(7, readByIndex), 3);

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
    [InlineData(false)]
    [InlineData(true)]
    public void HasPartitions_ShouldAgreeWithRemaining_WhenMovedBeyondEndOfPartition(bool readByIndex)
    {
        var sut = new PartitionerCollection<int>(CreateCollection(6, readByIndex), 3);

        using (var partition = sut.GetEnumerator())
        {
            for (var i = 0; i < 3; i++) { Assert.True(partition.MoveNext()); }
            for (var i = 0; i < 4; i++) { Assert.False(partition.MoveNext()); } // one attempt more than there are elements remaining
        }

        Assert.Equal(3, sut.Remaining);
        Assert.True(sut.HasPartitions); // otherwise a loop on HasPartitions ends with elements remaining
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetEnumerator_ShouldProvideOneEmptyPartition_WhenCollectionIsEmpty(bool readByIndex)
    {
        var sut = new PartitionerCollection<int>(CreateCollection(0, readByIndex), 3);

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

    [Fact]
    public void Ctor_ShouldThrowArgumentOutOfRangeException_WhenPartitionSizeIsNegative()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new PartitionerCollection<int>(CreateCollection(3, true), -1));

        Assert.Equal("partitionSize", ex.ParamName);
    }

    [Fact]
    public void Ctor_ShouldThrowArgumentOutOfRangeException_WhenPartitionSizeIsZero()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new PartitionerCollection<int>(CreateCollection(3, true), 0));

        Assert.Equal("partitionSize", ex.ParamName);
    }

    private static ICollection<int> CreateCollection(int count, bool readByIndex)
    {
        var elements = Enumerable.Range(1, count);
        return readByIndex ? elements.ToList() : new LinkedList<int>(elements); // a linked list is a collection without an index
    }
}
