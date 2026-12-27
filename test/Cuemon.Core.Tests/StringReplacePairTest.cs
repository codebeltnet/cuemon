using System.Globalization;
using System;
using System.Collections.Generic;
using System.Linq;
using Cuemon.Extensions;
using Cuemon.Extensions.IO;
using Codebelt.Extensions.Xunit;
using Cuemon.Reflection;
using Xunit;

namespace Cuemon;
public class StringReplacePairTest : Test
{
    private static readonly string LoremIpsum = Decorator.Enclose(typeof(StringReplacePairTest).Assembly).GetManifestResources("LoremIpsum.txt", ManifestResourceMatch.ContainsName).Single().Value.ToEncodedString();

    public StringReplacePairTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void ReplaceAll_ShouldReplaceAllOccurrencesOfOldValueWithNewValue_UsingOrdinalComparison()
    {
        var comparison = StringComparison.Ordinal;
        var loremIpsumWords = LoremIpsum.Split(' ');
        var cuemonCountBeforeSut = loremIpsumWords.Count(s => s.ContainsAny("cuemon", comparison));
        var utCountBeforeSut = loremIpsumWords.Count(s => s.ContainsAny("ut", comparison));
        var sut = StringReplacePair.ReplaceAll(LoremIpsum, "ut", "cuemon", comparison);
        var sutWords = sut.Split(' ');
        var utCountAfterSut = sutWords.Count(s => s.ContainsAny("ut", comparison));
        var cuemonCountAfterSut = sutWords.Count(s => s.ContainsAny("cuemon", comparison));
        var loremIpsumDifference = sutWords.Except(loremIpsumWords).ToList();
        var sutDifference = loremIpsumWords.Except(sutWords).ToList();


        Assert.NotEqual(loremIpsumWords, sutWords);

        Assert.Equal(loremIpsumDifference.Select(s => s.ReplaceAll("cuemon", "", comparison)), sutDifference.Select(s => s.ReplaceAll("ut", "", comparison)));
        Assert.Equal(loremIpsumDifference.Count, sutDifference.Count);
        Assert.Equal(loremIpsumWords.Length, sutWords.Length);
        Assert.Equal(utCountBeforeSut, cuemonCountAfterSut);
        Assert.Equal(cuemonCountBeforeSut, utCountAfterSut);

        TestOutput.WriteLine(sut);
    }

    [Fact]
    public void ReplaceAll_ShouldReplaceAllOccurrencesOfOldValueWithNewValue()
    {
        var comparison = StringComparison.OrdinalIgnoreCase;
        var loremIpsumWords = LoremIpsum.Split(' ');
        var cuemonCountBeforeSut = loremIpsumWords.Count(s => s.ContainsAny("cuemon", comparison));
        var utCountBeforeSut = loremIpsumWords.Count(s => s.ContainsAny("ut", comparison));
        var sut = StringReplacePair.ReplaceAll(LoremIpsum, "ut", "cuemon"); // default is ordinal-ignore-case
        var sutWords = sut.Split(' ');
        var utCountAfterSut = sutWords.Count(s => s.ContainsAny("ut", comparison));
        var cuemonCountAfterSut = sutWords.Count(s => s.ContainsAny("cuemon", comparison));
        var loremIpsumDifference = sutWords.Except(loremIpsumWords).ToList();
        var sutDifference = loremIpsumWords.Except(sutWords).ToList();

        Assert.NotEqual(loremIpsumWords, sutWords);
        Assert.NotEqual(loremIpsumDifference.Select(s => s.ReplaceAll("cuemon", "", comparison)), sutDifference.Select(s => s.ReplaceAll("ut", "", comparison)));
        Assert.NotEqual(loremIpsumDifference.Count, sutDifference.Count);

        Assert.Equal(loremIpsumWords.Length, sutWords.Length);
        Assert.Equal(utCountBeforeSut, cuemonCountAfterSut);
        Assert.Equal(cuemonCountBeforeSut, utCountAfterSut);

        TestOutput.WriteLine(sut);
    }

    [Fact]
    public void RemoveAll_ShouldRemoveAllOccurrencesOfFragments_UsingOrdinalIgnoreCaseComparison()
    {
        var comparison = StringComparison.OrdinalIgnoreCase;
        var loremIpsumWords = LoremIpsum.Split(' ');
        var ametCountBeforeSut = loremIpsumWords.Count(s => s.ContainsAny("amet", comparison));
        var scelerisqueCountBeforeSut = loremIpsumWords.Count(s => s.ContainsAny("scelerisque", comparison));
        var sut = StringReplacePair.RemoveAll(LoremIpsum, comparison, "amet", "scelerisque");
        var sutWords = sut.Split(' ');
        var ametCountAfterSut = sutWords.Count(s => s.ContainsAny("amet", comparison));
        var scelerisqueCountAfterSut = sutWords.Count(s => s.ContainsAny("scelerisque", comparison));

        Assert.NotEqual(loremIpsumWords, sutWords);

        Assert.Equal(loremIpsumWords.Length, sutWords.Length);

        Assert.Equal(111, ametCountBeforeSut);
        Assert.Equal(0, ametCountAfterSut);
        Assert.Equal(53, scelerisqueCountBeforeSut);
        Assert.Equal(0, scelerisqueCountAfterSut);

        TestOutput.WriteLine(sut);
    }

    [Fact]
    public void RemoveAll_ShouldRemoveAllOccurrencesOfFragments()
    {
        var comparison = StringComparison.Ordinal;
        var loremIpsumWords = LoremIpsum.Split(' ');
        var ametCountBeforeSut = loremIpsumWords.Count(s => s.ContainsAny("amet", comparison));
        var scelerisqueCountBeforeSut = loremIpsumWords.Count(s => s.ContainsAny("scelerisque", comparison));
        var sut = StringReplacePair.RemoveAll(LoremIpsum, "amet", "scelerisque"); // default is ordinal
        var sutWords = sut.Split(' ');
        var ametCountAfterSut = sutWords.Count(s => s.ContainsAny("amet", comparison));
        var scelerisqueCountAfterSut = sutWords.Count(s => s.ContainsAny("scelerisque", comparison));

        Assert.NotEqual(loremIpsumWords, sutWords);

        Assert.Equal(loremIpsumWords.Length, sutWords.Length);

        Assert.Equal(100, ametCountBeforeSut);
        Assert.Equal(0, ametCountAfterSut);
        Assert.Equal(49, scelerisqueCountBeforeSut);
        Assert.Equal(0, scelerisqueCountAfterSut);

        TestOutput.WriteLine(sut);
    }

    [Fact]
    public void ReplaceAll_WithNullValue_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => StringReplacePair.ReplaceAll(null, "old", "new"));
    }

    [Fact]
    public void ReplaceAll_WithNullOldValue_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => StringReplacePair.ReplaceAll("value", null, "new"));
    }

    [Fact]
    public void ReplaceAll_WithNullReplacePairs_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => StringReplacePair.ReplaceAll("value", (System.Collections.Generic.IEnumerable<StringReplacePair>)null));
    }

    [Fact]
    public void ReplaceAll_WithNoMatches_ReturnsOriginalValue()
    {
        var value = "Alpha Beta Gamma";

        var sut = StringReplacePair.ReplaceAll(value, "Delta", "Omega", StringComparison.Ordinal);

        Assert.Same(value, sut);
    }

    [Fact]
    public void ReplaceAll_WithMultiplePairs_UsesCurrentCultureIgnoreCaseComparison()
    {
        var sut = StringReplacePair.ReplaceAll("Foo and BAR and baz", new[]
        {
            new StringReplacePair("foo", "1"),
            new StringReplacePair("bar", "2")
        }, StringComparison.CurrentCultureIgnoreCase);

        Assert.Equal("1 and 2 and baz", sut);
    }

    [Fact]
    public void ReplaceAll_ShouldDistinguishCasing_WhenPairsOnlyDifferByCasing()
    {
        var pairs = new[] { new StringReplacePair("a", "1"), new StringReplacePair("A", "2") };

        Assert.Equal("12", StringReplacePair.ReplaceAll("aA", pairs, StringComparison.Ordinal));
    }

    [Fact]
    public void ReplaceAll_ShouldPreferFirstPair_WhenPairsAreEquivalent()
    {
        var pairs = new[] { new StringReplacePair("a", "1"), new StringReplacePair("A", "2") };

        Assert.Equal("11", StringReplacePair.ReplaceAll("aA", pairs));
    }

    [Theory]
    [InlineData(StringComparison.Ordinal, "aBc")]
    [InlineData(StringComparison.CurrentCulture, "aBc")]
    [InlineData(StringComparison.InvariantCulture, "aBc")]
    [InlineData(StringComparison.OrdinalIgnoreCase, "axc")]
    [InlineData(StringComparison.CurrentCultureIgnoreCase, "axc")]
    [InlineData(StringComparison.InvariantCultureIgnoreCase, "axc")]
    public void ReplaceAll_ShouldHonorComparison(StringComparison comparison, string expected)
    {
        Assert.Equal(expected, StringReplacePair.ReplaceAll("aBc", "b", "x", comparison));
    }

    [Fact]
    public void ReplaceAll_ShouldNotDependOnCurrentCulture_WhenComparisonIsOrdinal()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");

            Assert.Equal("x", StringReplacePair.ReplaceAll("FILE", "file", "x", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void ReplaceAll_ShouldNotFail_WhenCasingOfMatchDoesNotRoundtrip()
    {
        Assert.Equal("1x", StringReplacePair.ReplaceAll("1k", "K", "x"));
        Assert.Equal("1\u212A", StringReplacePair.ReplaceAll("1\u212A", "k", "x")); // OrdinalIgnoreCase does not equate Kelvin sign U+212A with 'k'
        Assert.Equal("1x", StringReplacePair.ReplaceAll("1\u212A", "k", "x", StringComparison.CurrentCultureIgnoreCase));
    }

    [Fact]
    public void ReplaceAll_ShouldReturnValue_WhenThereAreNoPairs()
    {
        Assert.Equal("abc", StringReplacePair.ReplaceAll("abc", new StringReplacePair[0]));
    }

    [Fact]
    public void GetHashCode_ShouldSupportNull_AsEqualsDoes()
    {
        Assert.Equal(new StringReplacePair("a", null).GetHashCode(), new StringReplacePair("a", null).GetHashCode());
        Assert.Equal(default(StringReplacePair).GetHashCode(), new StringReplacePair(null, null).GetHashCode());
        Assert.True(default(StringReplacePair) == new StringReplacePair(null, null));
        Assert.True(new StringReplacePair("a", null) != default(StringReplacePair));
        Assert.Equal("[, ]", default(StringReplacePair).ToString());
        Assert.Equal("[a, ]", new StringReplacePair("a", null).ToString());
    }

    [Theory]
    [InlineData(StringComparison.Ordinal)]
    [InlineData(StringComparison.CurrentCulture)]
    [InlineData(StringComparison.InvariantCulture)]
    public void ReplaceAll_ShouldDistinguishCaseDistinctPairs_WhenComparisonIsCaseSensitive(StringComparison comparison)
    {
        var pairs = new[] { new StringReplacePair("a", "1"), new StringReplacePair("A", "2") };

        Assert.Equal("12", StringReplacePair.ReplaceAll("aA", pairs, comparison));
    }

    [Theory]
    [InlineData(StringComparison.OrdinalIgnoreCase)]
    [InlineData(StringComparison.CurrentCultureIgnoreCase)]
    [InlineData(StringComparison.InvariantCultureIgnoreCase)]
    public void ReplaceAll_ShouldSelectFirstMatchingPairDeterministically_WhenPairsCollide(StringComparison comparison)
    {
        var lowerFirst = new[] { new StringReplacePair("a", "1"), new StringReplacePair("A", "2") };
        var upperFirst = new[] { new StringReplacePair("A", "2"), new StringReplacePair("a", "1") };
        var identicalKeys = new[] { new StringReplacePair("a", "1"), new StringReplacePair("a", "2") };

        Assert.Equal("11", StringReplacePair.ReplaceAll("aA", lowerFirst, comparison));
        Assert.Equal("22", StringReplacePair.ReplaceAll("aA", upperFirst, comparison));
        Assert.Equal("11", StringReplacePair.ReplaceAll("aA", identicalKeys, comparison));
    }

    [Fact]
    public void ReplaceAll_ShouldRespectCultureSensitivity_UnderTurkishLocale()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");

            Assert.Equal("x", StringReplacePair.ReplaceAll("FILE", "file", "x", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("x", StringReplacePair.ReplaceAll("FILE", "file", "x", StringComparison.InvariantCultureIgnoreCase));
            Assert.Equal("FILE", StringReplacePair.ReplaceAll("FILE", "file", "x", StringComparison.CurrentCultureIgnoreCase));
            Assert.Equal("x", StringReplacePair.ReplaceAll("F\u0130LE", "file", "x", StringComparison.CurrentCultureIgnoreCase));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void ReplaceAll_ShouldReplaceSimultaneously_WhenReplacementsContainSearchValues()
    {
        var swapPairs = new[] { new StringReplacePair("a", "b"), new StringReplacePair("b", "a") };

        Assert.Equal("ba", StringReplacePair.ReplaceAll("ab", swapPairs, StringComparison.Ordinal));
        Assert.Equal("foobar bar foobar", StringReplacePair.ReplaceAll("foo bar foo", "foo", "foobar", StringComparison.Ordinal));
    }

    [Fact]
    public void ReplaceAll_ShouldHandleRepeatedAdjacentAndOverlappingMatches()
    {
        var shortFirst = new[] { new StringReplacePair("a", "1"), new StringReplacePair("ab", "2") };
        var longFirst = new[] { new StringReplacePair("ab", "2"), new StringReplacePair("a", "1") };

        Assert.Equal("bbb", StringReplacePair.ReplaceAll("aaa", "a", "b", StringComparison.Ordinal));
        Assert.Equal("xx", StringReplacePair.ReplaceAll("abab", "ab", "x", StringComparison.Ordinal));
        Assert.Equal("xa", StringReplacePair.ReplaceAll("aaa", "aa", "x", StringComparison.Ordinal));
        Assert.Equal("1b", StringReplacePair.ReplaceAll("ab", shortFirst, StringComparison.Ordinal));
        Assert.Equal("2", StringReplacePair.ReplaceAll("ab", longFirst, StringComparison.Ordinal));
    }

    [Fact]
    public void ReplaceAll_ShouldHandleEmptyNullRegexTokensAndPreserveUnrelatedText()
    {
        var emptyInput = "";

        Assert.Same(emptyInput, StringReplacePair.ReplaceAll(emptyInput, "a", "b", StringComparison.Ordinal));
        Assert.Equal("ac", StringReplacePair.ReplaceAll("abc", "b", null, StringComparison.Ordinal));
        Assert.Equal("ac", StringReplacePair.ReplaceAll("abc", "b", "", StringComparison.Ordinal));
        Assert.Equal("prefix-$1$&$$-suffix", StringReplacePair.ReplaceAll("prefix-.[0]+(x)-suffix", ".[0]+(x)", "$1$&$$", StringComparison.Ordinal));
    }

    [Fact]
    public void ReplaceAll_ShouldMatchRuntimeOrdinalIgnoreCaseOracle_ForUnicodeAndSupplementaryCharacters()
    {
        Assert.Equal("1\u212A", StringReplacePair.ReplaceAll("1\u212A", "k", "x", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("1\u212A", StringReplacePair.ReplaceAll("1\u212A", "K", "x", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("1x", StringReplacePair.ReplaceAll("1\u212A", "\u212A", "x", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("1k", StringReplacePair.ReplaceAll("1k", "\u212A", "x", StringComparison.OrdinalIgnoreCase));

        var sigmaExpected = string.Equals("\u03A3", "\u03C2", StringComparison.OrdinalIgnoreCase) ? "1xxx" : "1\u03A3\u03C3x";
        Assert.Equal(sigmaExpected, StringReplacePair.ReplaceAll("1\u03A3\u03C3\u03C2", "\u03C2", "x", StringComparison.OrdinalIgnoreCase));

        var deseretExpected = string.Equals("\U00010400", "\U00010428", StringComparison.OrdinalIgnoreCase) ? "1xx" : "1\U00010400x";
        Assert.Equal(deseretExpected, StringReplacePair.ReplaceAll("1\U00010400\U00010428", "\U00010428", "x", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ReplaceAll_ShouldHandleEmptySearchValue_InSingleAndMultiPairOrdinalModes()
    {
        Assert.Equal("xaxbx", StringReplacePair.ReplaceAll("ab", "", "x", StringComparison.Ordinal));
        Assert.Equal("x", StringReplacePair.ReplaceAll("", "", "x", StringComparison.Ordinal));
        Assert.Equal("1xbx", StringReplacePair.ReplaceAll("ab", new[] { new StringReplacePair("a", "1"), new StringReplacePair("", "x") }, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Cafe\u0301", "caf\u00E9", "X", StringComparison.InvariantCultureIgnoreCase, "X")]
    [InlineData("cafe\u0301", "caf\u00E9", "X", StringComparison.InvariantCulture, "X")]
    [InlineData("caf\u00E9", "cafe\u0301", "X", StringComparison.InvariantCulture, "X")]
    [InlineData("prefix Cafe\u0301 and caf\u00E9 suffix", "caf\u00E9", "X", StringComparison.InvariantCultureIgnoreCase, "prefix X and X suffix")]
    [InlineData("Cafe\u0301", "caf\u00E9", "X", StringComparison.CurrentCultureIgnoreCase, "X")]
    [InlineData("cafe\u0301", "caf\u00E9", "X", StringComparison.CurrentCulture, "X")]
    public void ReplaceAll_ShouldMatchCanonicallyEquivalentText_InCultureAwareModes(string input, string oldValue, string newValue, StringComparison comparison, string expected)
    {
        Assert.Equal(expected, StringReplacePair.ReplaceAll(input, oldValue, newValue, comparison));
    }

    [Fact]
    public void ReplaceAll_ShouldHandleCanonicallyEquivalentMultiPairAndEmptyPatterns_InCultureAwareModes()
    {
        var pairs = new[]
        {
            new StringReplacePair("caf\u00E9", "1"),
            new StringReplacePair("na\u00EFve", "2")
        };

        Assert.Equal("1 and 2", StringReplacePair.ReplaceAll("Cafe\u0301 and nai\u0308ve", pairs, StringComparison.InvariantCultureIgnoreCase));
        Assert.Equal("xaxbx", StringReplacePair.ReplaceAll("ab", "", "x", StringComparison.InvariantCulture));
        Assert.Equal("1xbx", StringReplacePair.ReplaceAll("ab", new[] { new StringReplacePair("a", "1"), new StringReplacePair("", "x") }, StringComparison.InvariantCulture));

        var unchanged = "Alpha Beta";
        Assert.Same(unchanged, StringReplacePair.ReplaceAll(unchanged, "Gamma", "Delta", StringComparison.InvariantCultureIgnoreCase));
        Assert.Same("abc", StringReplacePair.ReplaceAll("abc", "\u00AD", "X", StringComparison.InvariantCulture));
        Assert.Equal("abc", StringReplacePair.ReplaceAll("abc", new[] { new StringReplacePair("\u00AD", "X"), new StringReplacePair("z", "Y") }, StringComparison.InvariantCulture));

        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("cs-CZ");
            var czechPairs = new[] { new StringReplacePair("h", "X"), new StringReplacePair("", "|") };
            Assert.Equal("|cXX|", StringReplacePair.ReplaceAll("chh", czechPairs, StringComparison.CurrentCulture));
            Assert.Equal("|cX|", StringReplacePair.ReplaceAll("ch", czechPairs, StringComparison.CurrentCulture));

            CultureInfo.CurrentCulture = new CultureInfo("hu-HU");
            var hungarianPairs = new[] { new StringReplacePair("s", "X"), new StringReplacePair("", "|") };
            Assert.Equal("|d|zX|", StringReplacePair.ReplaceAll("dzs", hungarianPairs, StringComparison.CurrentCulture));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void ReplaceAll_ShouldPreserveSoftHyphenOutsideMatch_InCultureAwareMultiPairModes()
    {
        var withEmpty = new[]
        {
            new StringReplacePair("b", "B"),
            new StringReplacePair("", "|")
        };
        Assert.Equal("|a|\u00ADB|", StringReplacePair.ReplaceAll("a\u00ADb", withEmpty, StringComparison.InvariantCulture));

        var nonEmpty = new[]
        {
            new StringReplacePair("a", "A"),
            new StringReplacePair("b", "B")
        };
        Assert.Equal("A\u00ADB", StringReplacePair.ReplaceAll("a\u00ADb", nonEmpty, StringComparison.InvariantCulture));
        Assert.Equal("\u00ADA\u00ADB\u00AD", StringReplacePair.ReplaceAll("\u00ADa\u00ADb\u00AD", nonEmpty, StringComparison.InvariantCulture));

        var spanningSoftHyphen = new[]
        {
            new StringReplacePair("ab", "X"),
            new StringReplacePair("c", "Y")
        };
        Assert.Equal("XY", StringReplacePair.ReplaceAll("a\u00ADbc", spanningSoftHyphen, StringComparison.InvariantCulture));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplaceAll_ShouldNotCopyRemainingText_WhenPatternIsAbsentInCultureAwareMode(bool includeEmptyPattern)
    {
        var input = string.Join(",", Enumerable.Repeat("a", 5000));
        var pairs = new List<StringReplacePair> { new StringReplacePair(";", " "), new StringReplacePair(",", " ") };
        if (includeEmptyPattern) { pairs.Add(new StringReplacePair("", "")); }
        StringReplacePair.ReplaceAll("a,b", pairs, StringComparison.InvariantCulture); // exclude one-time initialization

        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        var sut = StringReplacePair.ReplaceAll(input, pairs, StringComparison.InvariantCulture);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

        TestOutput.WriteLine($"{allocated} bytes allocated for {input.Length} characters.");
        Assert.Equal(input.Replace(',', ' '), sut);
        Assert.InRange(allocated, 0, input.Length * 64L); // copying the remaining text at every match allocates 50 MB or more
    }

    [Fact]
    public void ReplaceAll_ShouldPreserveIgnorableCharacters_WhenMatchIsPrecededByIgnorableRun()
    {
        var run = new string('\u00AD', 200);
        var pairs = new[] { new StringReplacePair("b", "B"), new StringReplacePair("", "") };

        Assert.Equal("a" + run + "B", StringReplacePair.ReplaceAll("a" + run + "b", pairs, StringComparison.InvariantCulture));
        Assert.Equal("a\u00ADb", StringReplacePair.ReplaceAll("a\u00ADb", "\u00AD", "X", StringComparison.InvariantCulture)); // ignorable pattern has no source range of its own
        Assert.Equal("a\u00ADb", StringReplacePair.ReplaceAll("a\u00ADb", new[] { new StringReplacePair("\u00AD", "X"), new StringReplacePair("", "") }, StringComparison.InvariantCulture));
    }

    [Fact]
    public void ReplaceAll_ShouldFollowRuntimeSearch_WhenPatternIsNullCharacter()
    {
        var expected = CultureInfo.InvariantCulture.CompareInfo.IndexOf("a\0\0b", "\0\0", CompareOptions.None) == 1 ? "aXb" : "a\0\0b"; // NLS finds U+0000 whereas ICU ignores it

        Assert.Equal(expected, StringReplacePair.ReplaceAll("a\0\0b", "\0\0", "X", StringComparison.InvariantCulture));
    }

    [Fact]
    public void ReplaceAll_ShouldOnlyReplaceWholeSourceRange_WhenMatchIsFractionOfCollationElement()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("hu-HU"); // "zzs" is the compressed form of "zszs"
            var expected = CultureInfo.CurrentCulture.CompareInfo.IndexOf("zzs", "zs", CompareOptions.None) < 0 ? "zzs" : "zX";

            Assert.Equal(expected, StringReplacePair.ReplaceAll("zzs", "zs", "X", StringComparison.CurrentCulture));
            Assert.Equal("|zX|", StringReplacePair.ReplaceAll("zzs", new[] { new StringReplacePair("zs", "X"), new StringReplacePair("", "|") }, StringComparison.CurrentCulture));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }
}
