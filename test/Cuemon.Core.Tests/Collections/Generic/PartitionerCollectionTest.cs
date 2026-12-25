using System;
using System.Collections.Generic;
using System.Linq;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Collections.Generic;
public class PartitionerCollectionTest : Test
{
    public PartitionerCollectionTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData(0, 128, 0)]
    [InlineData(1, 128, 1)]
    [InlineData(127, 128, 1)]
    [InlineData(128, 128, 1)]
    [InlineData(129, 128, 2)]
    [InlineData(50, 12, 5)]
    [InlineData(10, 1, 10)]
    [InlineData(10, int.MaxValue, 1)]
    public void PartitionsCount_ShouldReturnNumberOfPartitionsRequiredToIterateEveryElement(int count, int partitionSize, int expected)
    {
        var sut = new PartitionerCollection<int>(Enumerable.Range(0, count).ToList(), partitionSize);

        Assert.Equal(count, sut.Count);
        Assert.Equal(partitionSize, sut.PartitionSize);
        Assert.Equal(expected, sut.PartitionsCount);
    }

    [Fact]
    public void Remaining_ShouldReflectProgress_WhileHavingPartitions()
    {
        foreach (var source in new ICollection<int>[] { Enumerable.Range(0, 10).ToList(), new HashSet<int>(Enumerable.Range(0, 10)) })
        {
            var sut = new PartitionerCollection<int>(source, 4);
            var remaining = new List<int> { sut.Remaining };
            var actual = new List<int>();

            while (sut.HasPartitions)
            {
                actual.AddRange(sut.ToArray());
                remaining.Add(sut.Remaining);
            }

            Assert.Equal(new[] { 10, 6, 2, 0 }, remaining);
            Assert.Equal(sut.PartitionsCount, remaining.Count - 1);
            Assert.Equal(source.OrderBy(i => i), actual.OrderBy(i => i));
        }
    }

    [Fact]
    public void Ctor_ShouldThrowArgumentOutOfRangeException_WhenPartitionSizeIsZero()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new PartitionerCollection<int>(new List<int> { 1 }, 0));

        Assert.Equal("partitionSize", ex.ParamName);
    }
}
