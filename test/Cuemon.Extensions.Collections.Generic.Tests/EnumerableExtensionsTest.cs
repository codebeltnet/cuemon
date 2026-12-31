using System;
using System.Collections.Generic;
using System.Linq;
using Codebelt.Extensions.Xunit;
using Cuemon.Collections.Generic;
using Xunit;

namespace Cuemon.Extensions.Collections.Generic;
[Collection(nameof(PartitionerDefaultsCollection))]
public class EnumerableExtensionsTest : Test
{
    public EnumerableExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void ToPartitioner_ShouldYieldEveryElementExactlyOnce_WhenSourceIsDestructive_UsingScoped()
    {
        var source = new Queue<int>(Enumerable.Range(0, 100));
        var sut = Drain(source).ToPartitioner(Configure(10, PartitionerLifetime.Scoped));
        var actual = new List<int>();
        var partitions = 0;

        while (sut.HasPartitions)
        {
            actual.AddRange(sut);
            partitions++;
        }

        Assert.Equal(Enumerable.Range(0, 100), actual);
        Assert.Equal(10, partitions);
        Assert.Equal(100, sut.IteratedCount);
    }

    [Fact]
    public void ToPartitioner_ShouldReduceSourceByNumberOfReturnedElements_UsingScoped()
    {
        var source = new Queue<int>(Enumerable.Range(0, 25));

        Assert.Equal(Enumerable.Range(0, 10), Drain(source).ToPartitioner(Configure(10, PartitionerLifetime.Scoped)).ToList());
        Assert.Equal(Enumerable.Range(10, 15), source);
    }

    [Fact]
    public void ToPartitioner_ShouldUseTransient_WhenOnlySourceIsSpecified()
    {
        foreach (var create in new Func<IEnumerable<int>, PartitionerEnumerable<int>>[] { source => source.ToPartitioner(), source => source.ToPartitioner(setup: null) })
        {
            var opened = 0;
            var sut = create(Source());
            Assert.Equal(128, sut.ToList().Count);
            Assert.Equal(new[] { 129 }, sut.ToList());
            Assert.Equal(2, opened);

            IEnumerable<int> Source()
            {
                opened++;
                for (var i = 1; i <= 129; i++) { yield return i; }
            }
        }
    }

    [Theory]
    [InlineData(null, 2, true)]
    [InlineData(PartitionerLifetime.Transient, 2, true)]
    [InlineData(PartitionerLifetime.Scoped, 1, false)]
    public void ToPartitioner_ShouldEnumerateSourceAsSpecified(PartitionerLifetime? lifetime, int expectedOpened, bool expectedReleased)
    {
        var opened = 0;
        var released = 0;
        Action<PartitionerOptions> setup = o =>
        {
            o.PartitionSize = 3;
            if (lifetime.HasValue) { o.PartitionLifetime = lifetime.Value; }
        };
        using (var sut = Source().ToPartitioner(setup))
        {
            Assert.Equal(3, sut.PartitionSize);
            Assert.Equal(lifetime ?? PartitionerLifetime.Transient, sut.PartitionLifetime);
            Assert.Equal(0, opened); // not before the first element is requested
            Assert.Equal(new[] { 1, 2, 3 }, sut.ToList());
            Assert.Equal(expectedReleased, released == 1); // e.g., a file is closed after one full partition
            Assert.True(sut.HasPartitions);
            Assert.Equal(new[] { 4 }, sut.ToList());
            Assert.False(sut.HasPartitions);
            Assert.True(sut.IsCompleted);
        }
        Assert.Equal(expectedOpened, opened);
        Assert.Equal(expectedOpened, released);

        IEnumerable<int> Source()
        {
            opened++;
            try
            {
                for (var i = 1; i <= 4; i++) { yield return i; }
            }
            finally
            {
                released++;
            }
        }
    }

    [Fact]
    public void ToPartitioner_ShouldInvokeSetupOnce_AndCaptureConfiguration()
    {
        var invocations = 0;
        PartitionerOptions captured = null;
        var sut = Enumerable.Range(1, 4).ToPartitioner(o =>
        {
            invocations++;
            o.PartitionSize = 3;
            captured = o;
        });

        captured.PartitionSize = 1;

        Assert.Equal(new[] { 1, 2, 3 }, sut.ToList());
        Assert.Equal(1, invocations);
    }

    [Theory]
    [InlineData(0, PartitionerLifetime.Transient)]
    [InlineData(-1, PartitionerLifetime.Transient)]
    [InlineData(3, (PartitionerLifetime)2)]
    public void ToPartitioner_ShouldThrowArgumentException_WhenSetupIsInvalid(int partitionSize, PartitionerLifetime lifetime)
    {
        var setup = Configure(partitionSize, lifetime);

        var ex = Assert.Throws<ArgumentException>(() => Enumerable.Range(0, 5).ToPartitioner(setup));
        Assert.Equal("setup", ex.ParamName);
        Assert.IsType<InvalidOperationException>(ex.InnerException);
    }

    [Fact]
    public void ToPartitioner_ShouldTreatNullAsEmptySequence()
    {
        IEnumerable<int> sut = null;

        Assert.Empty(sut.ToPartitioner()); // unlike Chunk
#pragma warning disable CS0618 // Type or member is obsolete
        Assert.Empty(sut.ToPartitioner(3));
#pragma warning restore CS0618 // Type or member is obsolete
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
            var source = Enumerable.Range(1, 5);

            AssertConfiguration(source.ToPartitioner(), 2, PartitionerLifetime.Scoped);
            AssertConfiguration(source.ToPartitioner(o => o.PartitionSize = 3), 3, PartitionerLifetime.Scoped);
            AssertConfiguration(source.ToPartitioner(o => o.PartitionLifetime = PartitionerLifetime.Transient), 2, PartitionerLifetime.Transient);
#pragma warning disable CS0618 // Type or member is obsolete
            AssertConfiguration(source.Chunk(), 128, PartitionerLifetime.Transient);
            AssertConfiguration(source.Chunk(3), 3, PartitionerLifetime.Transient);
            AssertConfiguration(source.ToPartitioner(3), 3, PartitionerLifetime.Transient);
#pragma warning restore CS0618 // Type or member is obsolete
        }
        finally
        {
            PartitionerOptions.DefaultPartitionSize = defaultPartitionSize;
            PartitionerOptions.DefaultPartitionLifetime = defaultPartitionLifetime;
        }

        void AssertConfiguration(PartitionerEnumerable<int> sut, int partitionSize, PartitionerLifetime lifetime)
        {
            Assert.Equal(partitionSize, sut.PartitionSize);
            Assert.Equal(lifetime, sut.PartitionLifetime);
        }
    }

    // The overloads that accept a size; they are obsolete, but existing callers rely on their contract.

    [Fact]
    public void Chunk_ShouldExposeOnlyObsoleteIntOverloadWithDefaultSize128()
    {
        var chunkMethods = typeof(EnumerableExtensions)
            .GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(m => m.Name == nameof(EnumerableExtensions.Chunk))
            .ToArray();

        var method = Assert.Single(chunkMethods);
        var parameters = method.GetParameters();
        Assert.Equal(2, parameters.Length);
        Assert.Equal("source", parameters[0].Name);
        Assert.Equal("size", parameters[1].Name);
        Assert.Equal(typeof(int), parameters[1].ParameterType);
        Assert.True(parameters[1].IsOptional);
        Assert.True(parameters[1].HasDefaultValue);
        Assert.Equal(128, parameters[1].DefaultValue);

        var obsolete = Assert.Single(method.GetCustomAttributes(typeof(ObsoleteAttribute), false).Cast<ObsoleteAttribute>());
        Assert.False(obsolete.IsError);
        Assert.Contains("ToPartitioner", obsolete.Message, StringComparison.Ordinal);
        Assert.Contains("System.Linq.Enumerable.Chunk", obsolete.Message, StringComparison.Ordinal);
    }

#pragma warning disable CS0618 // Type or member is obsolete
    [Fact]
    public void Chunk_ShouldIterateOneHundredTwentyEightItems_WhileHavingPartitions()
    {
        var sut1 = Enumerable.Range(0, 1024).Chunk();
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
        Assert.Equal(PartitionerLifetime.Transient, sut1.PartitionLifetime);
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
    public void Chunk_ShouldIterateTwoHundredFiftySixItems_WhileHavingPartitions()
    {
        var sut1 = EnumerableExtensions.Chunk(Enumerable.Range(0, 1024), 256);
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
        Assert.Equal(PartitionerLifetime.Transient, sut1.PartitionLifetime);
        Assert.Collection(sut2,
            i => Assert.Equal(0, i),
            i => Assert.Equal(256, i),
            i => Assert.Equal(512, i),
            i => Assert.Equal(768, i),
            i => Assert.Equal(1024, i));
    }

    [Fact]
    public void Chunk_ShouldUseTransient_AndDefaultSize128_WhenCalledWithoutSize()
    {
        var opened = 0;
        var sut = Source().Chunk();

        Assert.Equal(128, sut.PartitionSize);
        Assert.Equal(PartitionerLifetime.Transient, sut.PartitionLifetime);
        Assert.Equal(128, sut.ToList().Count);
        Assert.Equal(new[] { 129 }, sut.ToList());
        Assert.Equal(2, opened);

        IEnumerable<int> Source()
        {
            opened++;
            for (var i = 1; i <= 129; i++) { yield return i; }
        }
    }

    [Fact]
    public void ChunkAndToPartitioner_ShouldUseTransient_UsingObsoleteOverloads()
    {
        foreach (var create in new Func<IEnumerable<int>, PartitionerEnumerable<int>>[] { source => source.Chunk(size: 3), source => EnumerableExtensions.Chunk(source, 3), source => source.ToPartitioner(partitionSize: 3) })
        {
            var opened = 0;
            var sut = create(Source());

            Assert.Equal(3, sut.PartitionSize);
            Assert.Equal(PartitionerLifetime.Transient, sut.PartitionLifetime);
            Assert.Equal(new[] { 1, 2, 3 }, sut.ToList());
            Assert.Equal(new[] { 4 }, sut.ToList());
            Assert.Equal(2, opened);

            IEnumerable<int> Source()
            {
                opened++;
                for (var i = 1; i <= 4; i++) { yield return i; }
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ChunkAndToPartitioner_ShouldThrowArgumentOutOfRangeException_WhenSizeIsInvalid_UsingObsoleteOverloads(int size)
    {
        IEnumerable<int> unspecified = null;

        Assert.Equal("size", Assert.Throws<ArgumentOutOfRangeException>(() => Enumerable.Range(0, 5).Chunk(size)).ParamName);
        Assert.Equal("source", Assert.Throws<ArgumentNullException>(() => unspecified.Chunk(size)).ParamName); // the source is validated first
        Assert.Equal("partitionSize", Assert.Throws<ArgumentOutOfRangeException>(() => Enumerable.Range(0, 5).ToPartitioner(size)).ParamName);
    }
#pragma warning restore CS0618 // Type or member is obsolete

    private static Action<PartitionerOptions> Configure(int partitionSize, PartitionerLifetime lifetime)
    {
        return o =>
        {
            o.PartitionSize = partitionSize;
            o.PartitionLifetime = lifetime;
        };
    }

    [Fact]
    public void Shuffle_ShouldShuffleCollection()
    {
        var sut1 = Enumerable.Range(0, 1024).ToList();
        var sut2 = sut1.Shuffle().ToList();
        var sut3 = sut2.ToPartitioner(o => o.PartitionSize = 16);

        while (sut3.HasPartitions)
        {
            TestOutput.WriteLine(DelimitedString.Create(sut3));
        }


        Assert.Equal(sut1.Count, sut2.Count);
        Assert.NotEqual(sut1, sut2);
        Assert.False(sut1.Except(sut2).Any(), "sut1.Except(sut2).Any()");
        Assert.False(sut2.Except(sut1).Any(), "sut2.Except(sut1).Any()");
    }

    [Fact]
    public void OrderAscending_ShouldOrderShuffledItems()
    {
        var sut1 = Enumerable.Range(0, 1024).ToList();
        var sut2 = sut1.Shuffle().ToList();
        var sut3 = sut2.OrderAscending().ToList();

        Assert.Equal(sut2.Count, sut3.Count);
        Assert.Equal(sut1, sut3);
        Assert.NotEqual(sut2, sut3);
        Assert.False(sut3.Except(sut2).Any(), "sut3.Except(sut2).Any()");
        Assert.False(sut2.Except(sut3).Any(), "sut2.Except(sut3).Any()");
    }

    [Fact]
    public void OrderDescending_ShouldOrderShuffledItems()
    {
        var sut1 = Enumerable.Range(0, 1024).ToList();
        var sut2 = sut1.Shuffle().ToList();
        var sut3 = sut2.OrderDescending().ToList();

        Assert.Equal(sut2.Count, sut3.Count);
        Assert.NotEqual(sut1, sut3);
        Assert.NotEqual(sut2, sut3);
        Assert.Equal(1023, sut3[0]);
        Assert.Equal(0, sut3[1023]);
        Assert.Equal(sut1.OrderDescending(), sut3);
        Assert.False(sut3.Except(sut2).Any(), "sut3.Except(sut2).Any()");
        Assert.False(sut2.Except(sut3).Any(), "sut2.Except(sut3).Any()");
    }

    [Fact]
    public void RandomOrDefault_ShouldRandomlyPickNumberFromList()
    {
        var sut1 = Enumerable.Range(0, 1024).ToList();
        var sut2 = new List<int>();

        for (var i = 0; i < sut1.Count; i++)
        {
            sut2.Add(sut1.RandomOrDefault());
        }

        TestOutput.WriteLine(DelimitedString.Create(sut2));

        Assert.Equal(sut1.Count, sut2.Count);
        Assert.NotEqual(sut1, sut2);
        Assert.NotEqual(sut1, sut2.OrderAscending());
    }

    [Fact]
    public void Yield_ShouldCreateEnumerableWithOneElement()
    {
        var sut1 = 42;
        var sut2 = sut1.Yield();


        Assert.Equal(sut1, sut2.Single());
        Assert.Collection(sut2, i => Assert.Equal(i, sut1));
        Assert.IsAssignableFrom<IEnumerable<int>>(sut2);
    }

    [Fact]
    public void ToDictionary_ShouldCreateDictionaryFromEnumerableKeyValuePair()
    {
        var sut1 = new KeyValuePair<int, string>(42, "This is the way!");
        var sut2 = sut1.Yield();
        var sut3 = sut2.ToDictionary();


        Assert.Equal(sut1, sut2.Single());
        Assert.Equal(sut2.Single(), sut3.Single());
        Assert.Collection(sut3, kvp => Assert.Equal(kvp, sut1));
        Assert.IsAssignableFrom<IDictionary<int, string>>(sut3);
    }

    [Fact]
    public void ToPartitioner_ShouldIterateOneHundredTwentyEightItems_WhileHavingPartitions()
    {
        var sut1 = Enumerable.Range(0, 1024).ToPartitioner();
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
        var sut1 = Enumerable.Range(0, 1024).ToPartitioner(o => o.PartitionSize = 256);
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
    public void ToPagination_ShouldProvideSubsetOfSequenceWithPageSizeOfTwentyFive()
    {
        var sut1 = Enumerable.Range(0, 1024).ToPagination(() => 1024);
        var sut2 = new PaginationOptions();


        Assert.Equal(41, sut1.PageCount);
        Assert.Equal(1024, sut1.TotalElementCount);
        Assert.True(sut1.FirstPage);
        Assert.False(sut1.LastPage);
        Assert.False(sut1.HasPreviousPage);
        Assert.True(sut1.HasNextPage);
        Assert.Equal(sut2.PageSize, sut1.Count());
    }

    [Fact]
    public void ToPagination_ShouldProvideSubsetOfSequenceWithPageSizeOfTwentyFive_FromPageFortyOne()
    {
        var sut1 = Enumerable.Range(0, 1024).ToPagination(() => 1024, o => o.PageNumber = 41);

        Assert.Equal(41, sut1.PageCount);
        Assert.Equal(1024, sut1.TotalElementCount);
        Assert.False(sut1.FirstPage);
        Assert.True(sut1.LastPage);
        Assert.True(sut1.HasPreviousPage);
        Assert.False(sut1.HasNextPage);
        Assert.Equal(24, sut1.Count());
    }

    [Fact]
    public void ToPaginationList_ShouldProvideSubsetOfSequenceWithPageSizeOfTen()
    {
        var sut1 = Enumerable.Range(0, 1024).ToPaginationList(() => 1024, o => o.PageSize = 10);

        Assert.Equal(0, sut1[0]);
        Assert.Equal(4, sut1[4]);
        Assert.Equal(9, sut1[9]);
        Assert.Equal(10, sut1.Count);
        Assert.Equal(103, sut1.PageCount);
        Assert.Equal(1024, sut1.TotalElementCount);
        Assert.True(sut1.FirstPage);
        Assert.False(sut1.LastPage);
        Assert.False(sut1.HasPreviousPage);
        Assert.True(sut1.HasNextPage);
        Assert.Collection(sut1,
            i => Assert.Equal(0, i),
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
    public void ToPaginationList_ShouldProvideSubsetOfSequenceWithPageSizeOfTen_FromPageOneHundredThree()
    {
        var sut1 = Enumerable.Range(0, 1024).ToPaginationList(() => 1024, o =>
        {
            o.PageSize = 10;
            o.PageNumber = 103;
        });

        Assert.Equal(1020, sut1[0]);
        Assert.Equal(1023, sut1[3]);
        Assert.Equal(4, sut1.Count);
        Assert.Equal(103, sut1.PageCount);
        Assert.Equal(1024, sut1.TotalElementCount);
        Assert.False(sut1.FirstPage);
        Assert.True(sut1.LastPage);
        Assert.True(sut1.HasPreviousPage);
        Assert.False(sut1.HasNextPage);
        Assert.Collection(sut1,
            i => Assert.Equal(1020, i),
            i => Assert.Equal(1021, i),
            i => Assert.Equal(1022, i),
            i => Assert.Equal(1023, i));
    }
#pragma warning disable CS0618 // Type or member is obsolete
    [Fact]
    public void Chunk_ShouldThrowArgumentNullException_WhenSourceIsNull()
    {
        IEnumerable<int> sut = null;

        var ex = Assert.Throws<ArgumentNullException>(() => sut.Chunk());
        Assert.Equal("source", ex.ParamName);
    }
#pragma warning restore CS0618 // Type or member is obsolete

    [Fact]
    public void Shuffle_ShouldThrowArgumentNullException_WhenSourceIsNull()
    {
        IEnumerable<int> sut = null;

        Assert.Throws<ArgumentNullException>(() => sut.Shuffle().ToList());
    }

    [Fact]
    public void Shuffle_ShouldThrowArgumentNullException_WhenRandomizerIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => Enumerable.Range(0, 8).Shuffle(null).ToList());
    }

    [Fact]
    public void OrderAscending_ShouldThrowArgumentNullException_WhenSourceIsNull()
    {
        IEnumerable<int> sut = null;

        Assert.Throws<ArgumentNullException>(() => sut.OrderAscending().ToList());
    }

    [Fact]
    public void OrderAscending_ShouldThrowArgumentNullException_WhenComparerIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => Enumerable.Range(0, 8).OrderAscending(null).ToList());
    }

    [Fact]
    public void OrderDescending_ShouldThrowArgumentNullException_WhenSourceIsNull()
    {
        IEnumerable<int> sut = null;

        Assert.Throws<ArgumentNullException>(() => sut.OrderDescending().ToList());
    }

    [Fact]
    public void OrderDescending_ShouldThrowArgumentNullException_WhenComparerIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => Enumerable.Range(0, 8).OrderDescending(null).ToList());
    }

    [Fact]
    public void RandomOrDefault_ShouldReturnDefault_WhenSourceIsEmpty()
    {
        var sut = Array.Empty<int>();

        Assert.Equal(default, sut.RandomOrDefault());
    }

    [Fact]
    public void RandomOrDefault_ShouldThrowArgumentNullException_WhenSourceIsNull()
    {
        IEnumerable<int> sut = null;

        Assert.Throws<ArgumentNullException>(() => sut.RandomOrDefault());
    }

    [Fact]
    public void ToDictionary_ShouldThrowArgumentNullException_WhenSourceIsNull()
    {
        IEnumerable<KeyValuePair<string, int>> sut = null;

        Assert.Throws<ArgumentNullException>(() => sut.ToDictionary());
    }

    [Fact]
    public void ToDictionary_ShouldThrowArgumentNullException_WhenComparerIsNull()
    {
        var sut = new[]
        {
            new KeyValuePair<string, int>("a", 1)
        };

        Assert.Throws<ArgumentNullException>(() => sut.ToDictionary(null));
    }

    [Theory]
    [InlineData(1073741825, 4)] // the offset is 2^32
    [InlineData(536870913, 5)]
    [InlineData(3, int.MaxValue)]
    [InlineData(int.MaxValue, int.MaxValue)]
    [InlineData(4, 3)]
    public void ToPagination_ShouldBeEmpty_WhenPageIsBeyondSequence(int pageNumber, int pageSize)
    {
        var sut = Enumerable.Range(1, 9).ToPagination(() => 9, o =>
        {
            o.PageNumber = pageNumber;
            o.PageSize = pageSize;
        });

        Assert.Empty(sut);
        Assert.False(sut.FirstPage);
        Assert.False(sut.LastPage);
        Assert.False(sut.HasPreviousPage);
        Assert.False(sut.HasNextPage);
    }

    [Fact]
    public void ToPagination_ShouldHaveNoPages_WhenPageSizeIsZero()
    {
        var enumerated = false;
        IEnumerable<int> Tracked()
        {
            enumerated = true;
            yield return 1;
        }

        var sut = Tracked().ToPagination(() => 9, o => o.PageSize = 0);

        Assert.Empty(sut);
        Assert.False(enumerated);
        Assert.Equal(0, sut.PageCount);
        Assert.True(sut.FirstPage);
        Assert.False(sut.LastPage);
        Assert.False(sut.HasPreviousPage);
        Assert.False(sut.HasNextPage);
    }

    [Fact]
    public void ToPagination_ShouldHandleEmptyAndSingleElementSequences()
    {
        var empty = Array.Empty<int>().ToPagination(() => 0);
        Assert.Empty(empty);
        Assert.Equal(0, empty.PageCount);
        Assert.Equal(0, empty.TotalElementCount);
        Assert.True(empty.FirstPage);
        Assert.False(empty.LastPage);
        Assert.False(empty.HasPreviousPage);
        Assert.False(empty.HasNextPage);

        var singlePageOne = new[] { 42 }.ToPagination(() => 1, o => o.PageSize = 1);
        Assert.Equal(new[] { 42 }, singlePageOne);
        Assert.Equal(1, singlePageOne.PageCount);
        Assert.True(singlePageOne.FirstPage);
        Assert.True(singlePageOne.LastPage);
        Assert.False(singlePageOne.HasPreviousPage);
        Assert.False(singlePageOne.HasNextPage);

        var singlePageTwo = new[] { 42 }.ToPagination(() => 1, o =>
        {
            o.PageSize = 1;
            o.PageNumber = 2;
        });
        Assert.Empty(singlePageTwo);
        Assert.Equal(1, singlePageTwo.PageCount);
        Assert.False(singlePageTwo.FirstPage);
        Assert.False(singlePageTwo.LastPage);
        Assert.False(singlePageTwo.HasPreviousPage);
        Assert.False(singlePageTwo.HasNextPage);
    }

    [Fact]
    public void ToPagination_ShouldHandleExactMultipleAndPartiallyPopulatedFinalPages()
    {
        var exactMiddle = Enumerable.Range(1, 9).ToPagination(() => 9, o =>
        {
            o.PageSize = 3;
            o.PageNumber = 2;
        });
        Assert.Equal(3, exactMiddle.PageCount);
        Assert.Equal(new[] { 4, 5, 6 }, exactMiddle);
        Assert.False(exactMiddle.FirstPage);
        Assert.False(exactMiddle.LastPage);
        Assert.True(exactMiddle.HasPreviousPage);
        Assert.True(exactMiddle.HasNextPage);

        var exactLast = Enumerable.Range(1, 9).ToPagination(() => 9, o =>
        {
            o.PageSize = 3;
            o.PageNumber = 3;
        });
        Assert.Equal(new[] { 7, 8, 9 }, exactLast);
        Assert.False(exactLast.FirstPage);
        Assert.True(exactLast.LastPage);
        Assert.True(exactLast.HasPreviousPage);
        Assert.False(exactLast.HasNextPage);

        var partialLast = Enumerable.Range(1, 10).ToPagination(() => 10, o =>
        {
            o.PageSize = 3;
            o.PageNumber = 4;
        });
        Assert.Equal(4, partialLast.PageCount);
        Assert.Equal(new[] { 10 }, partialLast);
        Assert.False(partialLast.FirstPage);
        Assert.True(partialLast.LastPage);
        Assert.True(partialLast.HasPreviousPage);
        Assert.False(partialLast.HasNextPage);
    }

    [Theory]
    [InlineData(0, -1)]
    [InlineData(-1, int.MinValue)]
    [InlineData(int.MinValue, 0)]
    public void ToPagination_ShouldClampInvalidPageArguments_AccordingToOptionsContract(int pageNumber, int pageSize)
    {
        var sut = Enumerable.Range(1, 5).ToPagination(() => 5, o =>
        {
            o.PageNumber = pageNumber;
            o.PageSize = pageSize;
        });

        Assert.Empty(sut);
        Assert.Equal(0, sut.PageCount);
        Assert.True(sut.FirstPage);
        Assert.False(sut.LastPage);
        Assert.False(sut.HasPreviousPage);
        Assert.False(sut.HasNextPage);
    }

    [Fact]
    public void ToPagination_ShouldClampNegativePageNumberToFirstPage_WhenPageSizeIsPositive()
    {
        var sut = Enumerable.Range(1, 5).ToPagination(() => 5, o =>
        {
            o.PageNumber = -3;
            o.PageSize = 2;
        });

        Assert.Equal(3, sut.PageCount);
        Assert.Equal(new[] { 1, 2 }, sut);
        Assert.True(sut.FirstPage);
        Assert.False(sut.LastPage);
        Assert.False(sut.HasPreviousPage);
        Assert.True(sut.HasNextPage);
    }

    [Fact]
    public void ToPagination_ShouldReturnZeroPages_WhenTotalElementCountIsNegative()
    {
        var sut = Enumerable.Range(1, 5).ToPagination(() => -5, o => o.PageSize = 2);

        Assert.Equal(0, sut.PageCount);
        Assert.False(sut.HasNextPage);
        Assert.False(sut.HasPreviousPage);
        Assert.False(sut.LastPage);
    }

    [Fact]
    public void ToPagination_ShouldDeferAndAvoidEnumeratingSource_WhenOffsetOverflowsInt32()
    {
        var yieldCount = 0;
        IEnumerable<int> SinglePass()
        {
            for (var i = 1; i <= 9; i++)
            {
                yieldCount++;
                yield return i;
            }
        }

        var overflow = SinglePass().ToPagination(() => 9, o =>
        {
            o.PageNumber = 1073741825;
            o.PageSize = 4;
        });

        Assert.Empty(overflow);
        Assert.Equal(0, yieldCount);

        var firstPage = SinglePass().ToPagination(() => 9, o =>
        {
            o.PageNumber = 1;
            o.PageSize = 3;
        });

        Assert.Equal(0, yieldCount);
        Assert.Equal(new[] { 1, 2, 3 }, firstPage);
        Assert.Equal(3, yieldCount);
    }

    [Fact]
    public void ToPagination_ShouldValidateArgumentsAndHandleNullSource()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => Enumerable.Range(1, 3).ToPagination(null));
        Assert.Equal("totalElementCounter", ex.ParamName);

        var nullSource = ((IEnumerable<int>)null).ToPagination(() => 0);
        Assert.Empty(nullSource);
        Assert.Equal(0, nullSource.PageCount);
    }

    [Fact]
    public void ToPaginationList_ShouldMaterializeEmptyOnOverflowAndThrowOnOutOfBoundsIndexer()
    {
        var yieldCount = 0;
        IEnumerable<int> SinglePass()
        {
            for (var i = 1; i <= 5; i++)
            {
                yieldCount++;
                yield return i;
            }
        }

        var page = SinglePass().ToPaginationList(() => 5, o => o.PageSize = 2);
        Assert.Equal(2, yieldCount);
        Assert.Equal(2, page.Count);
        Assert.Equal(1, page[0]);
        Assert.Equal(2, page[1]);
        Assert.Equal(2, yieldCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => page[-1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => page[2]);

        var overflowList = Enumerable.Range(1, 9).ToPaginationList(() => 9, o =>
        {
            o.PageNumber = int.MaxValue;
            o.PageSize = int.MaxValue;
        });
        Assert.Empty(overflowList);
        Assert.Equal(0, overflowList.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => overflowList[0]);

        var zeroSizeList = SinglePass().ToPaginationList(() => 5, o => o.PageSize = 0);
        Assert.Empty(zeroSizeList);
        Assert.Equal(0, zeroSizeList.Count);
        Assert.Equal(0, zeroSizeList.PageCount);
        Assert.Equal(2, yieldCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => zeroSizeList[0]);
    }

    private static IEnumerable<int> Drain(Queue<int> source)
    {
        while (source.Count > 0) { yield return source.Dequeue(); }
    }
}
