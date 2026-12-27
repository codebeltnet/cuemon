using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Extensions.Collections.Specialized;
public class NameValueCollectionExtensionsTest : Test
{
    public NameValueCollectionExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void ToDictionary_ShouldConvertEveryName_WhenValueIsMissing()
    {
        var sut = new NameValueCollection { { "a", "1" }, { "a", "2" }, { "b", null }, { "c", "" } };

        var actual = sut.ToDictionary();

        Assert.Equal(3, actual.Count);
        Assert.Equal(new[] { "1", "2" }, actual["a"]);
        Assert.Empty(actual["b"]);
        Assert.Equal(new[] { "" }, actual["c"]);
        Assert.Throws<ArgumentNullException>(() => ((NameValueCollection)null).ToDictionary());
    }

    [Theory]
    [InlineData("", ",", new[] { "" })]
    [InlineData("   ", ",", new[] { "   " })]
    [InlineData("   ", ";", new[] { "   " })]
    [InlineData("\t", "\t", new[] { "", "" })]
    [InlineData(" \t\t ", "\t", new[] { " ", "", " " })]
    [InlineData(" \r\n ", "\r\n", new[] { " ", " " })]
    public void ToDictionary_ShouldSplitByDelimiter_WhenValueIsBlank(string value, string delimiter, string[] expected)
    {
        var sut = new NameValueCollection { { "a", value }, { "b", "1" } };

        var actual = sut.ToDictionary(o => o.Delimiter = delimiter);

        Assert.Equal(expected, actual["a"]);
        Assert.Equal(new[] { "1" }, actual["b"]);
    }

    [Fact]
    public void ToDictionary_ShouldKeepBlankValues_WhenKeyHasMultipleValues()
    {
        var sut = new NameValueCollection { { "a", "" }, { "a", "" }, { "b", "1" }, { "b", " " }, { "b", "2,3" } };

        var actual = sut.ToDictionary();

        Assert.Equal(new[] { "", "" }, actual["a"]);
        Assert.Equal(new[] { "1", " ", "2", "3" }, actual["b"]); // a literal comma is indistinguishable from multiple values
    }

    [Fact]
    public void ToNameValueCollection_ShouldBeReversible()
    {
        var sut = new Dictionary<string, string[]> { { "a", new[] { "1", "2" } }, { "b", new[] { "3" } } };

        Assert.Equal(sut, sut.ToNameValueCollection().ToDictionary());
    }

    [Fact]
    public void ContainsKey_ShouldFindName_WhenValueIsMissing()
    {
        var sut = new NameValueCollection { { "a", "1" }, { "b", null } };

        Assert.True(sut.ContainsKey("A"));
        Assert.True(sut.ContainsKey("B"));
        Assert.False(sut.ContainsKey("c"));
        Assert.False(sut.ContainsKey(null));
        Assert.False(((NameValueCollection)null).ContainsKey("a"));
    }
}
