using System.Text;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Net;
public class StringDecoratorExtensionsTest : Test
{
    public StringDecoratorExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void UrlEncode_ShouldEncodeAndDecodeStringToBeUrlCompliant()
    {
        Assert.Equal("a", Decorator.Enclose("a").UrlEncode());
        Assert.Equal("b", Decorator.Enclose("b").UrlEncode());
        Assert.Equal("c", Decorator.Enclose("c").UrlEncode());
        Assert.Equal("d", Decorator.Enclose("d").UrlEncode());
        Assert.Equal("%00", Decorator.Enclose("\0").UrlEncode());
        Assert.Equal("\0", Decorator.Enclose("%00").UrlDecode());
        Assert.Equal("%26", Decorator.Enclose("&").UrlEncode());
        Assert.Equal("&", Decorator.Enclose("%26").UrlDecode());
        Assert.Equal("%ef%bf%bf", Decorator.Enclose("\uFFFF").UrlEncode());
        Assert.Equal("\uFFFF", Decorator.Enclose("%ef%bf%bf").UrlDecode());
    }

    [Fact]
    public void UrlEncode_WithCharsRequiringEncodingAtBeginning()
    {
        Assert.Equal(@"%26Hello%2cthere!", Decorator.Enclose("&Hello,there!").UrlEncode());
    }

    [Fact]
    public void UrlEncode_WithCharsRequiringEncodingAtEnd()
    {
        Assert.Equal(@"Hello%2cthere!%26", Decorator.Enclose("Hello,there!&").UrlEncode());
    }

    [Fact]
    public void UrlEncode_WithCharsRequiringEncodingInMiddle()
    {
        Assert.Equal(@"Hello%2c+%26there!", Decorator.Enclose("Hello, &there!").UrlEncode());
    }

    [Fact]
    public void UrlEncode_WithCharsRequiringEncodingInterspersed()
    {
        Assert.Equal(@"Hello%2c+%3cthere%3e!", Decorator.Enclose("Hello, <there>!").UrlEncode());
    }

    [Theory]
    [InlineData("bl\u00E5b\u00E6r+gr\u00F8d", "bl\u00E5b\u00E6r gr\u00F8d")]
    [InlineData("\uD83D\uDE00+smile", "\uD83D\uDE00 smile")]
    [InlineData("%uD83D%uDE00", "\uD83D\uDE00")]
    [InlineData("%u00e5+%C3%A5+\u00E5", "\u00E5 \u00E5 \u00E5")]
    [InlineData("100%", "100%")]
    [InlineData("%zz+%u12", "%zz %u12")]
    [InlineData("+%4", " %4")]
    [InlineData("+%u004", " %u004")]
    [InlineData("%uZZZZ+ok", "%uZZZZ ok")]
    [InlineData("%u00G1+ok", "%u00G1 ok")]
    [InlineData("%u00\u00E90+ok", "%u00\u00E90 ok")]
    [InlineData("%%41", "%A")]
    [InlineData("%4\u00E5", "%4\u00E5")]
    [InlineData("%C3\u00A5+", "\uFFFD\u00A5 ")]
    [InlineData("\u00C3\u00A5+", "\u00C3\u00A5 ")]
    public void UrlDecode_ShouldKeepCharactersThatAreNotEncoded(string value, string expected)
    {
        Assert.Equal(expected, Decorator.Enclose(value).UrlDecode());
    }

    [Theory]
    [InlineData("iso-8859-1", "\u00E5+%E5", "\u00E5 \u00E5")]
    [InlineData("iso-8859-1", "\u20AC+%u20AC", "\u20AC \u20AC")]
    [InlineData("iso-8859-1", "\uFF1C+", "\uFF1C ")]
    [InlineData("iso-8859-1", "\uD83D\uDE00+", "\uD83D\uDE00 ")]
    [InlineData("us-ascii", "bl\u00E5b\u00E6r+", "bl\u00E5b\u00E6r ")]
    [InlineData("utf-16", "%u0041%u00e5", "A\u00E5")]
    [InlineData("utf-16", "a%00%u0041\u00E5\u20ACb%00", "aA\u00E5\u20ACb")]
    [InlineData("utf-16", "a%00%u0041+%00%62%00", "aA b")]
    public void UrlDecode_ShouldKeepCharactersThatAreNotEncoded_RegardlessOfEncoding(string encodingName, string value, string expected)
    {
        Assert.Equal(expected, Decorator.Enclose(value).UrlDecode(o => o.Encoding = Encoding.GetEncoding(encodingName)));
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("iso-8859-1")]
    public void UrlDecode_ShouldReplaceLoneSurrogates_AndKeepPairs(string encodingName)
    {
        // lone surrogates cannot be stored in attributes, hence the composed values
        const char high = '\uD83D';
        const char low = '\uDE00';
        void Decodes(string expected, string value) => Assert.Equal(expected, Decorator.Enclose(value).UrlDecode(o => o.Encoding = Encoding.GetEncoding(encodingName)));

        Decodes("\uFFFD", "%uD83D");
        Decodes("\uFFFD", "%uDE00");
        Decodes("\uFFFD\uFFFD", string.Concat("%uDE00", high));
        Decodes("\uFFFD\u20AC\uFFFD", string.Concat(high, "%u20AC", low));
        Decodes("\uD83D\uDE00", string.Concat("%uD83D", low));
        Decodes("\uD83D\uDE00", string.Concat(high, "%uDE00"));
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    [InlineData("utf-32")]
    [InlineData("utf-32BE")]
    public void UrlDecode_ShouldRestoreEncodedSupplementaryCharacters(string encodingName)
    {
        var encoding = Encoding.GetEncoding(encodingName);
        var value = "a+b \u20AC%\uD83D\uDE00&";

        var encoded = Decorator.Enclose(value).UrlEncode(o => o.Encoding = encoding);

        Assert.All(encoded, c => Assert.InRange(c, '!', '~'));
        Assert.Equal(value, Decorator.Enclose(encoded).UrlDecode(o => o.Encoding = encoding));
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("iso-8859-1")]
    public void UrlDecode_ShouldRestoreEncodedValue(string encodingName)
    {
        var encoding = Encoding.GetEncoding(encodingName);
        var value = "a b&c=bl\u00E5b\u00E6rgr\u00F8d";

        var encoded = Decorator.Enclose(value).UrlEncode(o => o.Encoding = encoding);

        Assert.Equal(value, Decorator.Enclose(encoded).UrlDecode(o => o.Encoding = encoding));
    }
}
