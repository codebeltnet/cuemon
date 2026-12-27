using System;
using System.Collections.Specialized;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Net.Collections.Specialized;
public class NameValueCollectionDecoratorExtensionsTest : Test
{
    public NameValueCollectionDecoratorExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void NameValueCollectionDecoratorExtensions_ShouldFormatCollectionsWithDifferentSeparators()
    {
        var values = new NameValueCollection()
        {
            { "name", "Jane Doe" },
            { "tags", "one,two" }
        };
        IDecorator<NameValueCollection> decorator = null;

        var ampersand = Decorator.Enclose(values).ToString(FieldValueSeparator.Ampersand, true);
        var semicolon = Decorator.Enclose(values).ToString(FieldValueSeparator.Semicolon, false);

        Assert.Equal("?name=Jane+Doe&tags=one&tags=two", ampersand);
        Assert.Equal("name=Jane Doe;tags=one;tags=two;", semicolon);
        Assert.Throws<ArgumentNullException>(() => NameValueCollectionDecoratorExtensions.ToString(decorator, FieldValueSeparator.Ampersand, false));
        Assert.Throws<System.ComponentModel.InvalidEnumArgumentException>(() => Decorator.Enclose(values).ToString((FieldValueSeparator)99, false));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ToString_ShouldWriteEmptyValue_WhenValueIsMissing(bool urlEncode)
    {
        var sut = new NameValueCollection { { "a", null }, { "b", "2" } };

        Assert.Equal("?a=&b=2", Decorator.Enclose(sut).ToString(FieldValueSeparator.Ampersand, urlEncode));
    }

    [Theory]
    [InlineData(FieldValueSeparator.Ampersand, true, "?a=&b=&c=+&d=1&d=&d=2&d=3")]
    [InlineData(FieldValueSeparator.Ampersand, false, "?a=&b=&c= &d=1&d=&d=2&d=3")]
    [InlineData(FieldValueSeparator.Semicolon, false, "a=;b=;c= ;d=1;d=;d=2;d=3;")]
    public void ToString_ShouldWriteEveryValue_WhenMissingAndBlankValuesAreCombined(FieldValueSeparator separator, bool urlEncode, string expected)
    {
        var sut = new NameValueCollection { { "a", null }, { "b", "" }, { "c", " " }, { "d", "1" }, { "d", "" }, { "d", "2,3" } };

        Assert.Equal(expected, Decorator.Enclose(sut).ToString(separator, urlEncode));
    }
}
