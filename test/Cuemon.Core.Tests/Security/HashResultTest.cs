using System;
using System.Collections.Generic;
using System.Linq;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Security;
public class HashResultTest : Test
{
    public HashResultTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Constructor_NullInput_HasValueFalse_And_GetBytesEmpty()
    {
        var hr = new HashResult(null);
        Assert.False(hr.HasValue);
        Assert.Empty(hr.GetBytes());
    }

    [Fact]
    public void Constructor_WithBytes_HasValueTrue_And_GetBytesReturnsEqualCopy()
    {
        var input = new byte[] { 0x01, 0x0A, 0xFF };
        var hr = new HashResult(input);
        Assert.True(hr.HasValue);

        var bytesFromHr = hr.GetBytes();
        Assert.Equal(input, bytesFromHr);
        // Ensure returned array is a copy (not the same reference)
        Assert.NotSame(input, bytesFromHr);
    }

    [Fact]
    public void GetBytes_ReturnsIndependentCopies()
    {
        var input = new byte[] { 11, 22, 33 };
        var hr = new HashResult(input);

        var first = hr.GetBytes();
        first[0] = 99; // mutate returned copy

        var second = hr.GetBytes();
        // Mutation of the first copy must not affect subsequent copies
        Assert.NotEqual(first, second);
        Assert.Equal(new byte[] { 11, 22, 33 }, second);
    }

    [Fact]
    public void ToHexadecimalString_ReturnsExpectedLowercaseHex()
    {
        var bytes = new byte[] { 0x0F, 0xA0, 0x01 };
        var hr = new HashResult(bytes);
        // Expected: "0fa001" (StringFactory.CreateHexadecimal uses lowercase)
        Assert.Equal("0fa001", hr.ToHexadecimalString());
        Assert.Equal(hr.ToHexadecimalString(), hr.ToString()); // ToString delegates to hex
    }

    [Fact]
    public void ToBase64String_ReturnsExpected()
    {
        var bytes = new byte[] { 0x01, 0x02, 0x03 };
        var hr = new HashResult(bytes);
        var expected = Convert.ToBase64String(bytes);
        Assert.Equal(expected, hr.ToBase64String());
    }

    [Fact]
    public void ToUrlEncodedBase64String_ReturnsExpectedUrlSafeBase64()
    {
        var bytes = new byte[] { 0xFF, 0xEE, 0xDD, 0xCC };
        var hr = new HashResult(bytes);

        var base64 = Convert.ToBase64String(bytes);
        var expected = base64.Split('=')[0].Replace('+', '-').Replace('/', '_');

        Assert.Equal(expected, hr.ToUrlEncodedBase64String());
    }

    [Fact]
    public void ToBinaryString_ReturnsExpectedConcatenatedBinaryDigits()
    {
        var bytes = new byte[] { 0x01, 0x02 };
        var hr = new HashResult(bytes);

        string ToBin(byte b) => Convert.ToString(b, 2).PadLeft(8, '0');
        var expected = ToBin(0x01) + ToBin(0x02);

        Assert.Equal(expected, hr.ToBinaryString());
    }

    [Fact]
    public void GetHashCode_EqualsUnderlyingArrayHashCode()
    {
        var arr = new byte[] { 7, 8, 9 };
        var hr = new HashResult(arr);
        Assert.Equal(arr.GetHashCode(), hr.GetHashCode());
    }

    [Fact]
    public void Equals_Object_NotHashResult_ReturnsFalse()
    {
        var hr = new HashResult(new byte[] { 1 });
        Assert.False(hr.Equals(new byte[] { 2 }));
    }

    [Fact]
    public void Equals_HashResult_Null_ReturnsFalse()
    {
        var hr = new HashResult(new byte[] { 1, 2 });
        Assert.False(hr.Equals((HashResult)null));
    }

    [Fact]
    public void Equals_SameUnderlyingArrayReference_ReturnsTrue()
    {
        var arr = new byte[] { 5, 6, 7 };
        var a = new HashResult(arr);
        var b = new HashResult(arr);
        Assert.True(a.Equals(b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Equals_DifferentArrayWithSameContent_ReturnsFalse()
    {
        var a = new HashResult(new byte[] { 2, 3, 4 });
        var b = new HashResult(new byte[] { 2, 3, 4 }); // different instance
        // HashResult.Equals compares the reference of the array,
        // so different array instances with equal content will not be considered equal.
        Assert.False(a.Equals(b));
        Assert.False(a.Equals((object)b));
        Assert.True(a.FixedTimeEquals(b));
    }

    [Fact]
    public void Equals_ShouldReturnFalse_WhenDifferentArraysHaveTheSameHashCode()
    {
        // the hash code of an array has 26 bits, hence a collision is inevitable; it is expected after roughly 10,000 arrays
        var previous = new Dictionary<int, HashResult>();
        HashResult first = null;
        HashResult second = null;
        for (var i = 0; i < 1000000 && second == null; i++)
        {
            var current = new HashResult(BitConverter.GetBytes(i));
            if (previous.TryGetValue(current.GetHashCode(), out first)) { second = current; }
            else { previous.Add(current.GetHashCode(), current); }
        }

        Assert.NotNull(second);
        TestOutput.WriteLine($"{first} and {second} share hash code {first.GetHashCode()}.");
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first.GetBytes(), second.GetBytes());
        Assert.False(first.Equals(second));
        Assert.False(second.Equals(first));
        Assert.False(first.Equals((object)second));
        Assert.Equal(2, new HashSet<HashResult> { first, second }.Count);
    }

    [Fact]
    public void Equals_ShouldNotDependOnHashCode_WhenOverriddenByDerivedType()
    {
        var bytes = new byte[] { 1, 2, 3 };
        var sut = new ConstantHashCodeResult(bytes);

        Assert.False(sut.Equals(new ConstantHashCodeResult(new byte[] { 4, 5, 6 })));
        Assert.True(sut.Equals(new ConstantHashCodeResult(bytes)));
        Assert.True(sut.Equals(new HashResult(bytes)));
        Assert.True(new HashResult(bytes).Equals(sut));
    }

    [Fact]
    public void Equals_ShouldReturnFalse_WhenComparedToNull()
    {
        var sut = new HashResult(null);

        Assert.False(sut.Equals((HashResult)null));
        Assert.False(sut.Equals((object)null));
    }

    [Fact]
    public void Equals_ShouldReturnTrue_WhenBothInstancesAreWithoutValue()
    {
        var sut1 = new HashResult(null);
        var sut2 = new HashResult(null);

        Assert.True(sut1.Equals(sut2));
        Assert.Equal(sut1.GetHashCode(), sut2.GetHashCode());
    }

    [Fact]
    public void Equals_ShouldKeepEveryDistinctArray_WhenUsedByCollections()
    {
        var shared = new byte[] { 1, 2, 3 };
        var sut = Enumerable.Range(0, 100).Select(i => (HashResult)new ConstantHashCodeResult(BitConverter.GetBytes(i))).ToList();
        sut.Add(new ConstantHashCodeResult(shared));
        sut.Add(new ConstantHashCodeResult(shared));

        Assert.Equal(101, new HashSet<HashResult>(sut).Count);
        Assert.Equal(101, sut.Distinct().Count());
        Assert.Equal(42, sut.IndexOf(sut[42]));
        Assert.Equal(100, sut.IndexOf(new ConstantHashCodeResult(shared)));
        Assert.DoesNotContain(new ConstantHashCodeResult(BitConverter.GetBytes(42)), sut);
    }

    [Fact]
    public void ToT_ConverterReceivesUnderlyingBytesAndReturnsConvertedValue()
    {
        var bytes = new byte[] { 10, 20, 30 };
        var hr = new HashResult(bytes);

        var convertedViaTo = hr.To(b => Convert.ToBase64String(b));
        var convertedViaMethod = hr.ToBase64String();

        Assert.Equal(convertedViaMethod, convertedViaTo);
    }

    [Theory]
    [InlineData(CasingMethod.Default, "0fa001ff")]
    [InlineData(CasingMethod.LowerCase, "0fa001ff")]
    [InlineData(CasingMethod.UpperCase, "0FA001FF")]
    public void ToHexadecimalString_ShouldUseSpecifiedCasing(CasingMethod casing, string expected)
    {
        Assert.Equal(expected, new HashResult(new byte[] { 0x0F, 0xA0, 0x01, 0xFF }).ToHexadecimalString(casing));
        Assert.Equal("", new HashResult(null).ToHexadecimalString(casing));
    }

    [Theory]
    [InlineData(CasingMethod.TitleCase)]
    [InlineData((CasingMethod)42)]
    public void ToHexadecimalString_ShouldThrowArgumentOutOfRangeException_WhenCasingDoesNotApply(CasingMethod casing)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new HashResult(new byte[] { 0x0F }).ToHexadecimalString(casing));

        Assert.Equal("casing", ex.ParamName);
    }

    [Fact]
    public void ToHexadecimalString_ShouldRepresentEveryByteValue()
    {
        var bytes = new byte[256];
        var expected = "";
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] = (byte)i;
            expected += i.ToString("x2");
        }
        var sut = new HashResult(bytes);

        Assert.Equal(expected, sut.ToHexadecimalString());
        Assert.Equal(expected.ToUpperInvariant(), sut.ToHexadecimalString(CasingMethod.UpperCase));
    }

    [Fact]
    public void FixedTimeEquals_ShouldCompareContent()
    {
        var sut = new HashResult(new byte[] { 1, 2, 3, 4 });

        Assert.True(sut.FixedTimeEquals(sut));
        Assert.True(sut.FixedTimeEquals(new HashResult(new byte[] { 1, 2, 3, 4 })));
        Assert.True(new HashResult(null).FixedTimeEquals(new HashResult(Array.Empty<byte>())));
        Assert.False(sut.FixedTimeEquals(null));
        Assert.False(sut.FixedTimeEquals(new HashResult(null)));
        Assert.False(sut.FixedTimeEquals(new HashResult(new byte[] { 0, 2, 3, 4 })));
        Assert.False(sut.FixedTimeEquals(new HashResult(new byte[] { 1, 2, 3, 0 })));
        Assert.False(sut.FixedTimeEquals(new HashResult(new byte[] { 1, 2, 3 })));
        Assert.False(sut.FixedTimeEquals(new HashResult(new byte[] { 1, 2, 3, 4, 0 })));
    }

    [Fact]
    public void FixedTimeEquals_ShouldDetectDifferenceInEveryBit()
    {
        var sut = new HashResult(new byte[32]);
        for (var bit = 0; bit < 256; bit++)
        {
            var bytes = new byte[32];
            bytes[bit / 8] = (byte)(1 << (bit % 8));
            Assert.False(sut.FixedTimeEquals(new HashResult(bytes)));
        }
    }

    private sealed class ConstantHashCodeResult : HashResult
    {
        public ConstantHashCodeResult(byte[] input) : base(input)
        {
        }

        public override int GetHashCode()
        {
            return 42;
        }
    }
}
