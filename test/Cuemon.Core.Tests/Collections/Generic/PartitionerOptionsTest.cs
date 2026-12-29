using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Collections.Generic;
/// <summary>
/// Tests for the <see cref="PartitionerOptions"/> class.
/// </summary>
[Collection(nameof(PartitionerDefaultsCollection))]
public class PartitionerOptionsTest : Test
{
    public PartitionerOptionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Ctor_ShouldHaveHistoricalDefaults()
    {
        var sut = new PartitionerOptions();

        Assert.Equal(128, PartitionerOptions.DefaultPartitionSize);
        Assert.Equal(PartitionerLifetime.Transient, PartitionerOptions.DefaultPartitionLifetime);
        Assert.Equal(128, sut.PartitionSize);
        Assert.Equal(PartitionerLifetime.Transient, sut.PartitionLifetime);
    }

    [Fact]
    public void Ctor_ShouldCaptureDefaults()
    {
        var before = new PartitionerOptions();

        WithDefaults(7, PartitionerLifetime.Scoped, () =>
        {
            var sut = new PartitionerOptions();
            Assert.Equal(7, sut.PartitionSize);
            Assert.Equal(PartitionerLifetime.Scoped, sut.PartitionLifetime);

            PartitionerOptions.DefaultPartitionSize = 9;
            PartitionerOptions.DefaultPartitionLifetime = PartitionerLifetime.Transient;
            Assert.Equal(7, sut.PartitionSize);
            Assert.Equal(PartitionerLifetime.Scoped, sut.PartitionLifetime);

            Assert.Equal(128, before.PartitionSize);
            Assert.Equal(PartitionerLifetime.Transient, before.PartitionLifetime);
        });
    }

    [Fact]
    public void Properties_ShouldOverrideDefaults_WithoutAffectingOtherInstances()
    {
        WithDefaults(7, PartitionerLifetime.Scoped, () =>
        {
            var sut = new PartitionerOptions { PartitionSize = 1, PartitionLifetime = PartitionerLifetime.Transient };
            var other = new PartitionerOptions();

            Assert.Equal(1, sut.PartitionSize);
            Assert.Equal(PartitionerLifetime.Transient, sut.PartitionLifetime);
            Assert.Equal(7, other.PartitionSize);
            Assert.Equal(PartitionerLifetime.Scoped, other.PartitionLifetime);
            Assert.Equal(7, PartitionerOptions.DefaultPartitionSize);
            Assert.Equal(PartitionerLifetime.Scoped, PartitionerOptions.DefaultPartitionLifetime);
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void DefaultPartitionSize_ShouldThrowArgumentOutOfRangeException_AndRetainValue_WhenInvalid(int value)
    {
        WithDefaults(7, PartitionerLifetime.Scoped, () =>
        {
            var ex = Assert.Throws<ArgumentOutOfRangeException>(() => PartitionerOptions.DefaultPartitionSize = value);

            Assert.Equal("value", ex.ParamName);
            Assert.Equal(7, PartitionerOptions.DefaultPartitionSize);
            Assert.Equal(7, new PartitionerOptions().PartitionSize);
        });
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public void DefaultPartitionLifetime_ShouldThrowInvalidEnumArgumentException_AndRetainValue_WhenInvalid(int value)
    {
        WithDefaults(7, PartitionerLifetime.Scoped, () =>
        {
            var ex = Assert.Throws<InvalidEnumArgumentException>(() => PartitionerOptions.DefaultPartitionLifetime = (PartitionerLifetime)value);

            Assert.Equal("value", ex.ParamName);
            Assert.Equal(PartitionerLifetime.Scoped, PartitionerOptions.DefaultPartitionLifetime);
            Assert.Equal(PartitionerLifetime.Scoped, new PartitionerOptions().PartitionLifetime);
        });
    }

    [Theory]
    [InlineData(1, PartitionerLifetime.Transient)]
    [InlineData(1, PartitionerLifetime.Scoped)]
    [InlineData(int.MaxValue, PartitionerLifetime.Scoped)]
    public void ValidateOptions_ShouldAcceptValidState(int partitionSize, PartitionerLifetime lifetime)
    {
        var sut = new PartitionerOptions { PartitionSize = partitionSize, PartitionLifetime = lifetime };

        Assert.Null(Record.Exception(() => sut.ValidateOptions()));
        Validator.ThrowIfInvalidConfigurator<PartitionerOptions>(o =>
        {
            o.PartitionSize = partitionSize;
            o.PartitionLifetime = lifetime;
        }, out var options);
        Assert.Equal(partitionSize, options.PartitionSize);
        Assert.Equal(lifetime, options.PartitionLifetime);
    }

    [Theory]
    [InlineData(0, 0, "PartitionSize")]
    [InlineData(-1, 0, "PartitionSize")]
    [InlineData(int.MinValue, 1, "PartitionSize")]
    [InlineData(1, -1, "PartitionLifetime")]
    [InlineData(1, 2, "PartitionLifetime")]
    public void ValidateOptions_ShouldThrowInvalidOperationException_WhenStateIsInvalid(int partitionSize, int lifetime, string expected)
    {
        var sut = new PartitionerOptions { PartitionSize = partitionSize, PartitionLifetime = (PartitionerLifetime)lifetime };

        Assert.Contains(expected, Assert.Throws<InvalidOperationException>(() => sut.ValidateOptions()).Message);

        Action<PartitionerOptions> setup = o =>
        {
            o.PartitionSize = partitionSize;
            o.PartitionLifetime = (PartitionerLifetime)lifetime;
        };
        var ex = Assert.Throws<ArgumentException>(() => Validator.ThrowIfInvalidConfigurator(setup, out _));
        Assert.Equal("setup", ex.ParamName);
        Assert.Contains(expected, Assert.IsType<InvalidOperationException>(ex.InnerException).Message);
    }

    [Fact]
    public void ValidateOptions_ShouldBeExtensible()
    {
        Action<EvenPartitionerOptions> uneven = o => o.PartitionSize = 3;
        Action<EvenPartitionerOptions> empty = o => o.PartitionSize = 0;

        Assert.Contains("% 2", Assert.Throws<ArgumentException>(() => Validator.ThrowIfInvalidConfigurator(uneven, out _)).InnerException.Message);
        Assert.Contains("<= 0", Assert.Throws<ArgumentException>(() => Validator.ThrowIfInvalidConfigurator(empty, out _)).InnerException.Message);
        Assert.Null(Record.Exception(() => new EvenPartitionerOptions().ValidateOptions()));
    }

    [Fact]
    public void Defaults_ShouldApplyToNewPartitioners_UnlessConfigured()
    {
        var before = new PartitionerEnumerable<int>(Enumerable.Range(1, 5));

        WithDefaults(2, PartitionerLifetime.Scoped, () =>
        {
            var enumerable = new PartitionerEnumerable<int>(Drain(5));
            var collection = new PartitionerCollection<int>(new LinkedList<int>(Enumerable.Range(1, 5)));
            var configured = new PartitionerEnumerable<int>(Enumerable.Range(1, 5), o => o.PartitionLifetime = PartitionerLifetime.Transient);

            PartitionerOptions.DefaultPartitionSize = 4; // a partitioner does not follow the defaults once it is constructed
            PartitionerOptions.DefaultPartitionLifetime = PartitionerLifetime.Transient;

            Assert.Equal(new[] { "1,2", "3,4", "5" }, ReadPartitions(enumerable)); // a queue is only read completely with Scoped
            Assert.Equal(PartitionerLifetime.Scoped, enumerable.PartitionLifetime);
            Assert.Equal(new[] { "1,2", "3,4", "5" }, ReadPartitions(collection));
            Assert.Equal(PartitionerLifetime.Scoped, collection.PartitionLifetime);
            Assert.Equal(3, collection.PartitionsCount);
            Assert.Equal(2, configured.PartitionSize);
            Assert.Equal(PartitionerLifetime.Transient, configured.PartitionLifetime);
        });

        Assert.Equal(128, before.PartitionSize);
        Assert.Equal(PartitionerLifetime.Transient, before.PartitionLifetime);
    }

    [Fact]
    public void Defaults_ShouldNotApplyToObsoleteConstructors()
    {
        WithDefaults(2, PartitionerLifetime.Scoped, () =>
        {
#pragma warning disable CS0618 // Type or member is obsolete
            var enumerable = new PartitionerEnumerable<int>(Enumerable.Range(1, 5), 3);
            var collection = new PartitionerCollection<int>(new List<int> { 1, 2, 3, 4, 5 }, 3);
#pragma warning restore CS0618 // Type or member is obsolete

            Assert.Equal(3, enumerable.PartitionSize);
            Assert.Equal(PartitionerLifetime.Transient, enumerable.PartitionLifetime);
            Assert.Equal(3, collection.PartitionSize);
            Assert.Equal(PartitionerLifetime.Transient, collection.PartitionLifetime);
        });
    }

    private static void WithDefaults(int partitionSize, PartitionerLifetime lifetime, Action assert)
    {
        var defaultPartitionSize = PartitionerOptions.DefaultPartitionSize;
        var defaultPartitionLifetime = PartitionerOptions.DefaultPartitionLifetime;
        try
        {
            PartitionerOptions.DefaultPartitionSize = partitionSize;
            PartitionerOptions.DefaultPartitionLifetime = lifetime;
            assert();
        }
        finally
        {
            PartitionerOptions.DefaultPartitionSize = defaultPartitionSize;
            PartitionerOptions.DefaultPartitionLifetime = defaultPartitionLifetime;
        }
    }

    private static List<string> ReadPartitions(PartitionerEnumerable<int> partitioner)
    {
        var partitions = new List<string>();
        while (partitioner.HasPartitions)
        {
            partitions.Add(string.Join(",", partitioner));
            Assert.True(partitions.Count <= 25, "The partitioner does not make progress.");
        }
        return partitions;
    }

    private static IEnumerable<int> Drain(int count)
    {
        var queue = new Queue<int>(Enumerable.Range(1, count));
        while (queue.Count > 0) { yield return queue.Dequeue(); }
    }

    private sealed class EvenPartitionerOptions : PartitionerOptions
    {
        public override void ValidateOptions()
        {
            Validator.ThrowIfInvalidState(PartitionSize % 2 != 0);
            base.ValidateOptions();
        }
    }
}
