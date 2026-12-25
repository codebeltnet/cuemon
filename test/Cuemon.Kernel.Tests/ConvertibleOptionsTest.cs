using System;
using System.Linq;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon;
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
    public void Converters_ShouldBeTheSameInstance_WhenAccessedConcurrently()
    {
        for (var i = 0; i < 100; i++)
        {
            var sut = new ConvertibleOptions();
            var converters = new ConvertibleConverterDictionary[8];

            Parallel.For(0, converters.Length, x => converters[x] = sut.Converters);

            Assert.Single(converters.Distinct());
        }
    }
}
