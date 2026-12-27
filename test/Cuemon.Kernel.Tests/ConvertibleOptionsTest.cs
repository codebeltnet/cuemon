using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon;

/// <summary>
/// Tests for the <see cref="ConvertibleOptions"/> class.
/// </summary>
public class ConvertibleOptionsTest : Test
{
    public ConvertibleOptionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Converters_ShouldBeEmptyByDefault()
    {
        var sut = new ConvertibleOptions();

        Assert.NotNull(sut.Converters);
        Assert.Empty(sut.Converters);
    }

    [Fact]
    public void Converters_ShouldRetainRegistrations()
    {
        var sut = new ConvertibleOptions();
        sut.Converters.Add<int>(i => new[] { (byte)i });

        Assert.Same(sut.Converters, sut.Converters);
        Assert.Single(sut.Converters);
        Assert.Equal(new byte[] { 42 }, sut.Converters[typeof(int)](42));
    }

    [Fact]
    public void Converters_ShouldNotBeSharedBetweenInstances()
    {
        var sut1 = new ConvertibleOptions();
        var sut2 = new ConvertibleOptions();

        sut1.Converters.Add<int>(i => new[] { (byte)i });

        Assert.NotSame(sut1.Converters, sut2.Converters);
        Assert.Empty(sut2.Converters);
    }

    [Fact]
    public void Converters_ShouldBeTheSameInstance_WhenFirstAccessedConcurrently()
    {
        const int numberOfThreads = 4;
        const int numberOfInstances = 250;

        var suts = Enumerable.Range(0, numberOfInstances).Select(_ => new ConvertibleOptions()).ToArray();
        var converters = Enumerable.Range(0, numberOfThreads).Select(_ => new ConvertibleConverterDictionary[numberOfInstances]).ToArray();

        using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30)))
        using (var barrier = new Barrier(numberOfThreads))
        {
            var workers = converters.Select(observed => Task.Factory.StartNew(() =>
            {
                try
                {
                    for (var i = 0; i < numberOfInstances; i++)
                    {
                        barrier.SignalAndWait(cts.Token); // align the threads so that they compete for the first access of every instance
                        observed[i] = suts[i].Converters;
                    }
                }
                catch
                {
                    cts.Cancel(); // release the remaining workers
                    throw;
                }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();

            Assert.True(Task.WaitAll(workers, TimeSpan.FromSeconds(60)), "Workers did not complete in time.");
        }

        for (var i = 0; i < numberOfInstances; i++)
        {
            Assert.NotNull(suts[i].Converters);
            Assert.All(converters, observed => Assert.Same(suts[i].Converters, observed[i]));
        }
    }

    [Fact]
    public void GetBytes_ShouldUseDefaultConversion_WhenConvertersIsAccessedButEmpty()
    {
        var result = Convertible.GetBytes((IConvertible)42, o => Assert.Empty(o.Converters));

        Assert.Equal(BitConverter.GetBytes(42), result);
    }

    [Fact]
    public void GetBytes_ShouldUseDefaultConversion_WhenConverterIsConfiguredForAnotherType()
    {
        var result = Convertible.GetBytes((IConvertible)42, o => o.Converters.Add<long>(_ => new byte[] { 9, 8, 7 }));

        Assert.Equal(BitConverter.GetBytes(42), result);
    }
}
