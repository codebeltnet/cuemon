using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Codebelt.Extensions.Xunit;
using Cuemon.Collections.Generic;
using Xunit;

namespace Cuemon.Extensions.Collections.Generic;
[Collection(nameof(PartitionerDefaultsCollection))]
public class CollectionExtensionsTest : Test
{
    public CollectionExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void ToPartitioner_ShouldIterateOneHundredTwentyEightItems_WhileHavingPartitions()
    {
        var sut1 = Enumerable.Range(0, 1024).ToList().ToPartitioner();
        var sut2 = new List<int> { sut1.IteratedCount };

        while (sut1.HasPartitions)
        {
            foreach (var item in sut1)
            {

            }
            sut2.Add(sut1.IteratedCount);
        }

        Assert.False(sut1.HasPartitions);
        Assert.Equal(128, sut1.PartitionSize);
        Assert.Collection(sut2,
            i => Assert.Equal(0, i),
            i => Assert.Equal(128, i),
            i => Assert.Equal(256, i),
            i => Assert.Equal(384, i),
            i => Assert.Equal(512, i),
            i => Assert.Equal(640, i),
            i => Assert.Equal(768, i),
            i => Assert.Equal(896, i),
            i => Assert.Equal(1024, i));
    }

    [Fact]
    public void ToPartitioner_ShouldIterateTwoHundredFiftySixItems_WhileHavingPartitions()
    {
        var sut1 = Enumerable.Range(0, 1024).ToList().ToPartitioner(o => o.PartitionSize = 256);
        var sut2 = new List<int> { sut1.IteratedCount };

        while (sut1.HasPartitions)
        {
            foreach (var item in sut1)
            {

            }
            sut2.Add(sut1.IteratedCount);
        }

        Assert.False(sut1.HasPartitions);
        Assert.Equal(256, sut1.PartitionSize);
        Assert.Collection(sut2,
            i => Assert.Equal(0, i),
            i => Assert.Equal(256, i),
            i => Assert.Equal(512, i),
            i => Assert.Equal(768, i),
            i => Assert.Equal(1024, i));
    }

    [Fact]
    public void AddRange_ShouldAddNineItems_ByParamsArray_UsingGenericList()
    {
        var sut1 = new List<int>();
        sut1.AddRange(1, 2, 3, 4, 5, 6, 7, 8, 9);

        Assert.Collection(sut1,
            i => Assert.Equal(1, i),
            i => Assert.Equal(2, i),
            i => Assert.Equal(3, i),
            i => Assert.Equal(4, i),
            i => Assert.Equal(5, i),
            i => Assert.Equal(6, i),
            i => Assert.Equal(7, i),
            i => Assert.Equal(8, i),
            i => Assert.Equal(9, i));
    }

    [Fact]
    public void AddRange_ShouldAddNineItems_ByParamsArray_UsingGenericCollection()
    {
        var sut1 = new Collection<int>();
        sut1.AddRange(1, 2, 3, 4, 5, 6, 7, 8, 9);

        Assert.Collection(sut1,
            i => Assert.Equal(1, i),
            i => Assert.Equal(2, i),
            i => Assert.Equal(3, i),
            i => Assert.Equal(4, i),
            i => Assert.Equal(5, i),
            i => Assert.Equal(6, i),
            i => Assert.Equal(7, i),
            i => Assert.Equal(8, i),
            i => Assert.Equal(9, i));
    }

    [Fact]
    public void ToPartitioner_ShouldThrowArgumentNullException_WhenCollectionIsNull()
    {
        ICollection<int> sut = null;

        Assert.Equal("collection", Assert.Throws<ArgumentNullException>(() => sut.ToPartitioner()).ParamName);
        Assert.Equal("collection", Assert.Throws<ArgumentNullException>(() => sut.ToPartitioner(o => o.PartitionSize = 0)).ParamName); // the collection is validated first
    }

    [Theory]
    [InlineData(0, PartitionerLifetime.Transient)]
    [InlineData(-1, PartitionerLifetime.Transient)]
    [InlineData(3, (PartitionerLifetime)2)]
    public void ToPartitioner_ShouldThrowArgumentException_WhenSetupIsInvalid(int partitionSize, PartitionerLifetime lifetime)
    {
        var ex = Assert.Throws<ArgumentException>(() => new HashSet<int> { 1, 2, 3 }.ToPartitioner(Configure(partitionSize, lifetime)));

        Assert.Equal("setup", ex.ParamName);
        Assert.IsType<InvalidOperationException>(ex.InnerException);
    }

    [Theory]
    [InlineData(PartitionerLifetime.Transient)]
    [InlineData(PartitionerLifetime.Scoped)]
    public void ToPartitioner_ShouldProvideCollectionInPartitions(PartitionerLifetime lifetime)
    {
        var sut = new HashSet<int> { 1, 2, 3 }.ToPartitioner(Configure(2, lifetime));

        Assert.IsType<PartitionerCollection<int>>(sut);
        Assert.Equal(lifetime, sut.PartitionLifetime);
        Assert.Equal(2, sut.PartitionsCount);
        Assert.Equal(new[] { 1, 2 }, sut.ToList());
        Assert.Equal(new[] { 3 }, sut.ToList());
        Assert.False(sut.HasPartitions);
        Assert.True(sut.IsCompleted);
    }

    [Fact]
    public void ToPartitioner_ShouldUseTransient_WhenLifetimeIsNotSpecified()
    {
        AssertEnumeratedOncePerPartition(source => source.ToPartitioner());
        AssertEnumeratedOncePerPartition(source => source.ToPartitioner(null));
        AssertEnumeratedOncePerPartition(source => source.ToPartitioner(o => o.PartitionSize = 128));
    }

    [Fact]
    public void ToPartitioner_ShouldUseSpecifiedLifetime()
    {
        AssertEnumeratedOncePerPartition(source => source.ToPartitioner(Configure(128, PartitionerLifetime.Transient)));

        ICollection<int> source = new LinkedList<int>(Enumerable.Range(1, 129));
        using (var sut = source.ToPartitioner(Configure(128, PartitionerLifetime.Scoped)))
        {
            Assert.Equal(Enumerable.Range(1, 128), sut.ToList());
            source.Add(130);
            Assert.Throws<InvalidOperationException>(() => sut.ToList()); // the shared enumerator is invalidated
        }
    }

    [Fact]
    public void ToPartitioner_ShouldUseApplicationWideDefaults_UnlessConfiguredOrObsolete()
    {
        var defaultPartitionSize = PartitionerOptions.DefaultPartitionSize;
        var defaultPartitionLifetime = PartitionerOptions.DefaultPartitionLifetime;
        try
        {
            PartitionerOptions.DefaultPartitionSize = 2;
            PartitionerOptions.DefaultPartitionLifetime = PartitionerLifetime.Scoped;
            ICollection<int> source = new LinkedList<int>(Enumerable.Range(1, 5));

            var unconfigured = source.ToPartitioner();
            Assert.Equal(2, unconfigured.PartitionSize);
            Assert.Equal(3, unconfigured.PartitionsCount);
            Assert.Equal(PartitionerLifetime.Scoped, unconfigured.PartitionLifetime);

            var configured = source.ToPartitioner(o => o.PartitionLifetime = PartitionerLifetime.Transient);
            Assert.Equal(2, configured.PartitionSize);
            Assert.Equal(PartitionerLifetime.Transient, configured.PartitionLifetime);

#pragma warning disable CS0618 // Type or member is obsolete
            var obsolete = source.ToPartitioner(3);
#pragma warning restore CS0618 // Type or member is obsolete
            Assert.Equal(3, obsolete.PartitionSize);
            Assert.Equal(PartitionerLifetime.Transient, obsolete.PartitionLifetime);
        }
        finally
        {
            PartitionerOptions.DefaultPartitionSize = defaultPartitionSize;
            PartitionerOptions.DefaultPartitionLifetime = defaultPartitionLifetime;
        }
    }

#pragma warning disable CS0618 // Type or member is obsolete
    [Fact]
    public void ToPartitioner_ShouldUseTransient_UsingObsoleteOverload()
    {
        AssertEnumeratedOncePerPartition(source => source.ToPartitioner(partitionSize: 128));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ToPartitioner_ShouldValidateArguments_UsingObsoleteOverload(int partitionSize)
    {
        ICollection<int> unspecified = null;

        Assert.Equal("partitionSize", Assert.Throws<ArgumentOutOfRangeException>(() => new HashSet<int> { 1, 2, 3 }.ToPartitioner(partitionSize)).ParamName);
        Assert.Equal("collection", Assert.Throws<ArgumentNullException>(() => unspecified.ToPartitioner(partitionSize)).ParamName); // the collection is validated first
    }
#pragma warning restore CS0618 // Type or member is obsolete

    private static void AssertEnumeratedOncePerPartition(Func<ICollection<int>, PartitionerCollection<int>> create)
    {
        var source = new LinkedList<int>(Enumerable.Range(1, 129));
        var sut = create(source);
        Assert.Equal(Enumerable.Range(1, 128), sut.ToList());
        source.AddLast(130);
        Assert.Equal(new[] { 129, 130 }, sut.ToList()); // enumerated again, hence not affected by the modification
    }

    private static Action<PartitionerOptions> Configure(int partitionSize, PartitionerLifetime lifetime)
    {
        return o =>
        {
            o.PartitionSize = partitionSize;
            o.PartitionLifetime = lifetime;
        };
    }

    [Fact]
    public void AddRange_ShouldThrowArgumentNullException_WhenCollectionIsNull()
    {
        ICollection<int> sut = null;

        Assert.Throws<ArgumentNullException>(() => sut.AddRange(1, 2, 3));
    }

    [Fact]
    public void AddRange_ShouldThrowArgumentNullException_WhenSourceArrayIsNull()
    {
        var sut = new List<int>();
        int[] source = null;

        Assert.Throws<ArgumentNullException>(() => sut.AddRange(source));
    }

    [Fact]
    public void AddRange_ShouldThrowArgumentNullException_WhenSourceSequenceIsNull()
    {
        var sut = new Collection<int>();
        IEnumerable<int> source = null;

        Assert.Throws<ArgumentNullException>(() => sut.AddRange(source));
    }
}
