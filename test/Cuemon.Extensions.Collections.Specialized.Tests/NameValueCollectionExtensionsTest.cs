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

    [Theory]
    [InlineData(null, new string[0])]
    [InlineData("", new[] { "" })]
    [InlineData("  ", new[] { "  " })]
    [InlineData("1,2", new[] { "1", "2" })]
    [InlineData("1,, ", new[] { "1", "", " " })]
    public void ToDictionary_ShouldBeReversible_InBothDirections(string value, string[] values)
    {
        var nvc = new NameValueCollection { { "a", value } };
        var dictionary = new Dictionary<string, string[]> { { "a", values } };

        var actualDictionary = nvc.ToDictionary();
        var actualNvc = dictionary.ToNameValueCollection();

        Assert.Equal(dictionary, actualDictionary);
        Assert.Equal(new[] { "a" }, actualNvc.AllKeys);
        Assert.Equal(value, actualNvc["a"]);
        Assert.Equal(value, actualDictionary.ToNameValueCollection()["a"]);
        Assert.Equal(dictionary, actualNvc.ToDictionary());
    }

    [Theory]
    [InlineData(",")]
    [InlineData(";")]
    public void ToDictionary_ShouldBeReversible_WhenMissingAndBlankValuesAreCombined(string delimiter)
    {
        var sut = new NameValueCollection { { "missing", null }, { "empty", "" }, { "blank", " " }, { "many", $"1{delimiter}2" } };

        var dictionary = sut.ToDictionary(o => o.Delimiter = delimiter);
        var actual = dictionary.ToNameValueCollection(o => o.Delimiter = delimiter);

        Assert.Equal(4, dictionary.Count);
        Assert.Empty(dictionary["missing"]);
        Assert.Equal(new[] { "" }, dictionary["empty"]);
        Assert.Equal(new[] { " " }, dictionary["blank"]);
        Assert.Equal(new[] { "1", "2" }, dictionary["many"]);
        Assert.False(dictionary.ContainsKey("absent"));

        Assert.Equal(sut.AllKeys, actual.AllKeys);
        Assert.All(sut.AllKeys, key => Assert.Equal(sut[key], actual[key]));
        Assert.True(actual.ContainsKey("missing"));
        Assert.False(actual.ContainsKey("absent"));
        Assert.Equal(dictionary, actual.ToDictionary(o => o.Delimiter = delimiter));
    }

    [Fact]
    public void ToNameValueCollection_ShouldValidate_WhenArrayIsNullOrEmpty()
    {
        Assert.Throws<ArgumentNullException>(() => new Dictionary<string, string[]> { { "a", null } }.ToNameValueCollection());
        Assert.Throws<ArgumentException>(() => new Dictionary<string, string[]> { { "a", new string[0] } }.ToNameValueCollection(o => o.Delimiter = ""));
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
