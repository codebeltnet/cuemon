using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Cuemon.Collections.Generic;
using Xunit;

namespace Cuemon.Threading;
/// <summary>
/// Tests for the <see cref="AsyncWorkloadOptions"/> class, and for how <see cref="ParallelFactory"/> applies it to a partitioner.
/// </summary>
[Collection(nameof(PartitionerDefaultsCollection))]
public class AsyncWorkloadOptionsTest : Test
{
    public AsyncWorkloadOptionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Ctor_ShouldHaveDefaultsOfItsOwn()
    {
        WithPartitionerDefaults(1, PartitionerLifetime.Scoped, () =>
        {
            foreach (var sut in new[] { new AsyncWorkloadOptions(), new AsyncTaskFactoryOptions() })
            {
                Assert.Equal(2 * Environment.ProcessorCount, sut.PartitionSize);
                Assert.Equal(PartitionerLifetime.Transient, sut.PartitionLifetime);
            }
            return Task.CompletedTask;
        }).GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void PartitionLifetime_ShouldThrowInvalidEnumArgumentException_AndRetainValue_WhenInvalid(int value)
    {
        var sut = new AsyncWorkloadOptions { PartitionLifetime = PartitionerLifetime.Scoped };

        Assert.Equal("value", Assert.Throws<InvalidEnumArgumentException>(() => sut.PartitionLifetime = (PartitionerLifetime)value).ParamName);
        Assert.Equal(PartitionerLifetime.Scoped, sut.PartitionLifetime);
    }

    [Theory]
    [InlineData("ForEach", 0)]
    [InlineData("ForEach", -1)]
    [InlineData("ForEachResult", 0)]
    [InlineData("ForEachResult", -1)]
    [InlineData("ForEachAsync", 0)]
    [InlineData("ForEachAsync", -1)]
    [InlineData("ForEachResultAsync", 0)]
    [InlineData("ForEachResultAsync", -1)]
    public async Task PartitionSize_ShouldCauseArgumentOutOfRangeException_WhenInvalid(string family, int partitionSize)
    {
        var ex = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => ExecuteAsync(family, Enumerable.Range(1, 3), o => o.PartitionSize = partitionSize));

        Assert.Equal("partitionSize", ex.ParamName); // the exception callers have always received for a negative size
    }

    [Theory] // partitions have a size of three, unlike the application-wide default
    [InlineData("ForEach", null, 4)]
    [InlineData("ForEach", PartitionerLifetime.Scoped, 1)]
    [InlineData("ForEachResult", null, 3)]
    [InlineData("ForEachResult", PartitionerLifetime.Scoped, 1)]
    [InlineData("ForEachAsync", null, 3)]
    [InlineData("ForEachAsync", PartitionerLifetime.Scoped, 1)]
    [InlineData("ForEachResultAsync", null, 3)]
    [InlineData("ForEachResultAsync", PartitionerLifetime.Scoped, 1)]
    public async Task ParallelFactory_ShouldNotBeAffectedByApplicationWideDefaults(string family, PartitionerLifetime? lifetime, int expectedOpened)
    {
        var opposite = lifetime == PartitionerLifetime.Scoped ? PartitionerLifetime.Transient : PartitionerLifetime.Scoped;

        await WithPartitionerDefaults(1, opposite, async () =>
        {
            var opened = 0;

            await ExecuteAsync(family, Source(), o =>
            {
                o.PartitionSize = 3;
                if (lifetime.HasValue) { o.PartitionLifetime = lifetime.Value; }
            });

            Assert.Equal(expectedOpened, opened);

            IEnumerable<int> Source()
            {
                opened++;
                for (var i = 1; i <= 7; i++) { yield return i; }
            }
        });
    }

    private static async Task ExecuteAsync(string family, IEnumerable<int> source, Action<AsyncWorkloadOptions> setup)
    {
        switch (family)
        {
            case "ForEach":
                ParallelFactory.ForEach(source, _ => { }, setup);
                break;
            case "ForEachResult":
                ParallelFactory.ForEachResult(source, i => i, setup);
                break;
            case "ForEachAsync":
                await ParallelFactory.ForEachAsync(source, (_, _) => Task.CompletedTask, setup);
                break;
            case "ForEachResultAsync":
                await ParallelFactory.ForEachResultAsync(source, (i, _) => Task.FromResult(i), setup);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(family));
        }
    }

    private static async Task WithPartitionerDefaults(int partitionSize, PartitionerLifetime lifetime, Func<Task> assert)
    {
        var defaultPartitionSize = PartitionerOptions.DefaultPartitionSize;
        var defaultPartitionLifetime = PartitionerOptions.DefaultPartitionLifetime;
        try
        {
            PartitionerOptions.DefaultPartitionSize = partitionSize;
            PartitionerOptions.DefaultPartitionLifetime = lifetime;
            await assert();
        }
        finally
        {
            PartitionerOptions.DefaultPartitionSize = defaultPartitionSize;
            PartitionerOptions.DefaultPartitionLifetime = defaultPartitionLifetime;
        }
    }
}
