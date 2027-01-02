using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Data;
public class TokenBuilderTest : Test
{
    public TokenBuilderTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void ShouldTrackTokensAndQuotedDelimiters()
    {
        var sut = new TokenBuilder(',', '"', 3);

        sut.Append("a,\"b,c\",d,e");

        Assert.True(sut.IsValid);
        Assert.Equal(3, sut.Tokens);
        Assert.Equal(',', sut.Delimiter);
        Assert.Equal('"', sut.Qualifier);
        Assert.Equal("a,\"b,c\",d,", sut.ToString());
    }

    [Fact]
    public void ShouldHandleNullAndInvalidStringArguments()
    {
        var sut = new TokenBuilder(",", "\"", 2);

        sut.Append(null).Append("onlyone");

        Assert.False(sut.IsValid);
        Assert.Equal("onlyone", sut.ToString());
        Assert.Throws<System.FormatException>(() => new TokenBuilder("::", "\"", 1));
        Assert.Throws<System.FormatException>(() => new TokenBuilder(",", "''", 1));
    }

    [Theory]
    [InlineData("\"a,b\",c", 2)]
    [InlineData("a,\"b,c\"", 2)]
    [InlineData("\"a \"\"quoted\"\", value\",\"\",c", 3)]
    [InlineData("a, \"b,c\" ,d", 3)]
    [InlineData("a,prefix\"b,c\"suffix,d", 3)]
    public void ShouldBeValid_WhenTokenIsQuotedRegardlessOfPosition(string value, int tokens)
    {
        var sut = new TokenBuilder(',', '"', tokens);

        sut.Append(value);

        Assert.True(sut.IsValid);
        Assert.Equal(value, sut.ToString());
    }

    [Fact]
    public void ShouldNotBeValid_UntilQuotedTokenIsClosed()
    {
        var sut = new TokenBuilder(',', '"', 2);

        sut.Append("\"a,");
        Assert.False(sut.IsValid);

        sut.Append("b\",c");
        Assert.True(sut.IsValid);
        Assert.Equal("\"a,b\",c", sut.ToString());
    }

    [Fact]
    public void Append_ShouldRetainRequestedTokenPrefix_WhenFirstFieldContainsDelimiter()
    {
        var sut = new TokenBuilder(',', '"', 2);

        sut.Append("\"a,b\",c,d");

        Assert.True(sut.IsValid);
        Assert.Equal("\"a,b\",c,", sut.ToString());
    }

    [Theory]
    [InlineData("\"a,b\"", ",c", 2, "\"a,b\",c")]
    [InlineData("a,\"b\"", "\"c\",d", 3, "a,\"b\"\"c\",d")]
    [InlineData("ab", "cd,e", 2, "abcd,e")]
    [InlineData("a,", "b", 2, "a,b")]
    public void Append_ShouldCountAFieldOnlyOnce_WhenItSpansChunks(string first, string second, int tokens, string expected)
    {
        var sut = new TokenBuilder(',', '"', tokens);

        sut.Append(first);
        Assert.False(sut.IsValid);
        sut.Append(second);

        Assert.True(sut.IsValid);
        Assert.Equal(expected, sut.ToString());
    }
}
