using System;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon;
public class EradicateTest : Test
{
    public EradicateTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void TrailingZeros_WithNullBytes_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => Eradicate.TrailingZeros(null));
    }

    [Fact]
    public void TrailingZeros_WithSingleByte_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Eradicate.TrailingZeros(new byte[] { 0 }));
    }

    [Fact]
    public void TrailingZeros_WithTrailingZeros_RemovesAllTrailingZeros()
    {
        var sut = Eradicate.TrailingZeros(new byte[] { 1, 2, 3, 0, 0, 0 });

        Assert.Equal(new byte[] { 1, 2, 3 }, sut);
    }

    [Fact]
    public void TrailingBytes_WithNullTrailingBytes_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => Eradicate.TrailingBytes(new byte[] { 1, 2 }, null));
    }

    [Fact]
    public void TrailingBytes_WithSingleInputByte_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Eradicate.TrailingBytes(new byte[] { 1 }, new byte[] { 1 }));
    }

    [Fact]
    public void TrailingBytes_WithRepeatedTrailingPattern_RemovesAllTrailingPatterns()
    {
        var sut = Eradicate.TrailingBytes(new byte[] { 1, 2, 13, 10, 13, 10 }, new byte[] { 13, 10 });

        Assert.Equal(new byte[] { 1, 2 }, sut);
    }

    [Fact]
    public void TrailingBytes_WithoutTrailingPattern_ReturnsSameInstance()
    {
        var bytes = new byte[] { 1, 2, 3, 4 };

        var sut = Eradicate.TrailingBytes(bytes, new byte[] { 5 });

        Assert.Same(bytes, sut);
    }

    [Theory]
    [InlineData(new byte[] { 9, 1, 2 }, new byte[] { 1, 2 }, new byte[] { 9 })] // one match
    [InlineData(new byte[] { 9, 1, 2, 1, 2, 1, 2 }, new byte[] { 1, 2 }, new byte[] { 9 })] // every consecutive match
    [InlineData(new byte[] { 1, 2, 9, 1, 2 }, new byte[] { 1, 2 }, new byte[] { 1, 2, 9 })] // only from the end
    [InlineData(new byte[] { 9, 2, 1, 2 }, new byte[] { 1, 2 }, new byte[] { 9, 2 })] // stops at a partial match
    [InlineData(new byte[] { 9, 1, 1, 1 }, new byte[] { 1, 1 }, new byte[] { 9, 1 })] // matches do not overlap
    [InlineData(new byte[] { 9, 1, 2, 1, 2, 1 }, new byte[] { 1, 2, 1 }, new byte[] { 9, 1, 2 })] // overlapping pattern
    [InlineData(new byte[] { 1, 2, 1, 2 }, new byte[] { 1, 2 }, new byte[] { 1, 2 })] // historical compatibility, not a design statement: a match equal to the remaining input is retained
    public void TrailingBytes_ShouldRemoveConsecutiveMatches_WithoutModifyingArguments(byte[] bytes, byte[] trailingBytes, byte[] expected)
    {
        var originalBytes = (byte[])bytes.Clone();
        var originalTrailingBytes = (byte[])trailingBytes.Clone();

        Assert.Equal(expected, Eradicate.TrailingBytes(bytes, trailingBytes));
        Assert.Equal(originalBytes, bytes);
        Assert.Equal(originalTrailingBytes, trailingBytes); // before the second call, as reversing twice restores the order
        Assert.Equal(expected, Eradicate.TrailingBytes(bytes, trailingBytes));
    }

    [Theory]
    [InlineData(new byte[] { 9, 8, 2 }, new byte[] { 1, 2 })] // partial match
    [InlineData(new byte[] { 9, 2, 1 }, new byte[] { 1, 2 })] // reversed match
    [InlineData(new byte[] { 1, 2, 9 }, new byte[] { 1, 2 })] // match that is not trailing
    [InlineData(new byte[] { 1, 2 }, new byte[] { 0, 1, 2 })] // longer than bytes
    [InlineData(new byte[] { 1, 2 }, new byte[] { 1, 2 })] // historical compatibility, not a design statement: a match equal to bytes is retained
    [InlineData(new byte[] { 1, 2 }, new byte[] { 3, 4 })] // as long as bytes
    public void TrailingBytes_ShouldReturnSameInstance_WithoutModifyingArguments(byte[] bytes, byte[] trailingBytes)
    {
        var originalBytes = (byte[])bytes.Clone();
        var originalTrailingBytes = (byte[])trailingBytes.Clone();

        Assert.Same(bytes, Eradicate.TrailingBytes(bytes, trailingBytes));
        Assert.Equal(originalBytes, bytes);
        Assert.Equal(originalTrailingBytes, trailingBytes); // before the second call, as reversing twice restores the order
        Assert.Same(bytes, Eradicate.TrailingBytes(bytes, trailingBytes));
    }

    [Fact]
    public void TrailingBytes_ShouldNotModifyBytes_WhenBothArgumentsAreTheSameInstance()
    {
        var bytes = new byte[] { 1, 2 };

        Assert.Same(bytes, Eradicate.TrailingBytes(bytes, bytes)); // the returned instance is historical compatibility, not a design statement
        Assert.Equal(new byte[] { 1, 2 }, bytes);
    }

    [Fact]
    public async Task TrailingBytes_ShouldReturnSameInstance_WhenTrailingBytesIsEmpty()
    {
        var bytes = new byte[] { 9, 8 };
        var sut = Task.Run(() => Eradicate.TrailingBytes(bytes, Array.Empty<byte>()));

        Assert.Same(sut, await Task.WhenAny(sut, Task.Delay(TimeSpan.FromSeconds(10)))); // a regression would never complete
        Assert.Same(bytes, await sut);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 1 })]
    public void TrailingBytes_ShouldThrowArgumentOutOfRangeException_WhenBytesIsTooShort_EvenIfTrailingBytesIsEmpty(byte[] bytes)
    {
        var sut = Assert.Throws<ArgumentOutOfRangeException>(() => Eradicate.TrailingBytes(bytes, Array.Empty<byte>()));

        Assert.Equal("bytes", sut.ParamName);
    }
}
