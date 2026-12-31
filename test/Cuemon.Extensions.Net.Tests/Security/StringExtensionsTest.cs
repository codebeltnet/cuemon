using System;
using System.Globalization;
using System.Security;
using Codebelt.Extensions.Xunit;
using Cuemon.Security.Cryptography;
using Xunit;

namespace Cuemon.Extensions.Net.Security;
public class StringExtensionsTest : Test
{
    private static readonly byte[] Secret = Decorator.Enclose("1234").ToByteArray();

    public StringExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void ToSignedUri_ShouldSignUriAndVerifyUri()
    {
        var uriString = "https://www.google.com/search?q=cuemon&rlz=1C1GCEU_enDK858DK858&oq=cuemon&aqs=chrome..69i57j69i59j35i39j69i60l3j69i65l2.3047j0j9&sourceid=chrome&ie=UTF-8";
        var md5Header = "53068c5376dc5a934f1a40b41025148e";
        var utcNow = DateTime.UtcNow;
        var signedUri = uriString.ToSignedUri(Secret, utcNow.AddMinutes(-1), utcNow.AddDays(1));
        var signedUriWithMd5 = uriString.ToSignedUri(Secret, utcNow.AddMinutes(-1), utcNow.AddDays(1), o => o.ContentMd5Header = md5Header);

        TestOutput.WriteLine(signedUri.OriginalString);
        TestOutput.WriteLine(signedUriWithMd5.OriginalString);

        Assert.NotEqual(signedUri, signedUriWithMd5);

        signedUri.ValidateSignedUri(Secret);
        signedUriWithMd5.ValidateSignedUri(Secret, o => o.ContentMd5Header = md5Header);

        Assert.Throws<SecurityException>(() =>
        {
            var su = new UriBuilder(signedUri);
            su.Query = su.Query + "&tampered=1";
            su.Uri.ValidateSignedUri(Secret);
        });

        signedUri = uriString.ToSignedUri(Secret, utcNow.AddDays(1));
        Assert.Throws<SecurityException>(() =>
        {
            signedUri.ValidateSignedUri(Secret);
        });

        signedUri = uriString.ToSignedUri(Secret, expiry: utcNow.AddDays(-1));
        Assert.Throws<SecurityException>(() =>
        {
            signedUri.ValidateSignedUri(Secret);
        });
    }

    [Theory]
    [InlineData(KeyedCryptoAlgorithm.HmacMd5)]
    [InlineData(KeyedCryptoAlgorithm.HmacSha1)]
    [InlineData(KeyedCryptoAlgorithm.HmacSha256)]
    [InlineData(KeyedCryptoAlgorithm.HmacSha384)]
    [InlineData(KeyedCryptoAlgorithm.HmacSha512)]
    public void ValidateSignedUri_ShouldOnlyAcceptIdenticalSignature(KeyedCryptoAlgorithm algorithm)
    {
        var signedUri = "https://www.cuemon.net/?q=unit".ToSignedUri(Secret, setup: o => o.Algorithm = algorithm).OriginalString;
        var signature = signedUri.Substring(signedUri.IndexOf("sig=", StringComparison.Ordinal) + 4);

        TestOutput.WriteLine(signedUri);

        signedUri.ValidateSignedUri(Secret, o => o.Algorithm = algorithm);

        AssertInvalid(signature, 'A' + signature, "B" + signature, signature + "A", signature.Substring(1), signature.Substring(0, signature.Length - 1));
        AssertInvalid(signature, Replace(signature, 0), Replace(signature, signature.Length / 2), Replace(signature, signature.Length - 1));
        AssertInvalid(signature, signature.ToUpperInvariant(), signature.ToLowerInvariant()); // a signature is case-sensitive
        AssertInvalid(signature, "\u00E6" + signature.Substring(1), "", " ");
        AssertInvalid(signature, (char)(signature[0] + 0x100) + signature.Substring(1)); // differs from the signature in the high byte of a character only
        Assert.Throws<SecurityException>(() => signedUri.ValidateSignedUri(Decorator.Enclose("4321").ToByteArray(), o => o.Algorithm = algorithm));

        void AssertInvalid(string expected, params string[] tampered)
        {
            foreach (var value in tampered)
            {
                Assert.NotEqual(expected, value);
                var ex = Assert.Throws<SecurityException>(() => signedUri.Replace("sig=" + expected, "sig=" + value).ValidateSignedUri(Secret, o => o.Algorithm = algorithm));
                Assert.Equal("The specified signature is invalid.", ex.Message);
            }
        }

        string Replace(string value, int index)
        {
            return value.Substring(0, index) + (value[index] == 'A' ? 'B' : 'A') + value.Substring(index + 1);
        }
    }

    [Fact]
    public void ValidateSignedUri_ShouldThrowSecurityException_WhenSignatureIsMissing()
    {
        var ex = Assert.Throws<SecurityException>(() => "https://www.cuemon.net/?q=unit".ValidateSignedUri(Secret));

        Assert.Equal("The specified signature is invalid.", ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?")]
    [InlineData("?flag")] // a name without a value is not part of the signed URI
    public void ToSignedUri_ShouldSignAndValidate_WhenQueryHasNoFields(string query)
    {
        var sut = $"https://www.cuemon.net/unit{query}".ToSignedUri(Secret);

        Assert.StartsWith("https://www.cuemon.net/unit?sig=", sut.OriginalString);

        sut.ValidateSignedUri(Secret);
        sut.OriginalString.ValidateSignedUri(Secret);

        AssertInvalid(sut.OriginalString.Replace("/unit", "/test"));
        AssertInvalid(sut.OriginalString + "&");
        AssertInvalid("https://www.cuemon.net/unit");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToSignedUri_ShouldSignAndValidate_ForVariousQueries(bool urlEncode)
    {
        foreach (var query in new[] { "q=unit", "a=1,2&b=3", "a=1&b=2&a=3", "A=1&a=2", "name=Jane%20Doe&x=%2C", "e=", "flag&q=unit" })
        {
            var sut = $"https://www.cuemon.net/?{query}".ToSignedUri(Secret, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddDays(1), o => o.UrlEncode = urlEncode);
            TestOutput.WriteLine(sut.OriginalString);
            sut.ValidateSignedUri(Secret, o => o.UrlEncode = urlEncode);
            sut.OriginalString.ValidateSignedUri(Secret, o => o.UrlEncode = urlEncode);
        }
    }

    [Theory] // issued by version 11.0.1 for https://www.cuemon.net/unit?q=Jane%20Doe&a=1,2&b=3&a=4&flag
    [InlineData("https://www.cuemon.net/unit?q=Jane%20Doe&a=1&a=2&a=4&b=3&sig=bddn9MVPMbql2DjuUrz7KPCFzaDbdPecphOMJfCM-R4")]
    [InlineData("https://www.cuemon.net/unit?q=Jane+Doe&a=1&a=2&a=4&b=3&sig=y3NS63trrcg1OOIxlzKiTBaXvZ5yzgurrAf9O4qboD4")]
    [InlineData("https://www.cuemon.net/unit?q=Jane%20Doe&a=1&a=2&a=4&b=3&st=2020-01-01T00:00:00Z&se=2099-01-01T00:00:00Z&sig=5EBe2_PlDiEOtVBg71h8pf1Gbr2kyRDcCm5nziZ48es")]
    [InlineData("https://www.cuemon.net/unit?q=Jane+Doe&a=1&a=2&a=4&b=3&st=2020-01-01T00%3a00%3a00Z&se=2099-01-01T00%3a00%3a00Z&sig=HThSkEeiIVW8I12A2tl_II6zLaOkSkkjRFXBj4vLalY")]
    public void ValidateSignedUri_ShouldAcceptUriIssuedByEarlierVersion(string signedUri)
    {
        signedUri.ValidateSignedUri(Secret);
        new Uri(signedUri).ValidateSignedUri(Secret);
    }

    [Theory]
    [InlineData("?a=1&a=2&b=3&admin&sig=")]
    [InlineData("?a=1&a=2&b=3&&sig=")]
    [InlineData("?a=1&a=2&b=3&sig&sig=")]
    [InlineData("?a=1,2&b=3&sig=")]
    [InlineData("?a=1&A=2&b=3&sig=")]
    [InlineData("?a=1&b=3&a=2&sig=")]
    [InlineData("?a=1&a=2&b=3&a=3&sig=")]
    [InlineData("?b=3&a=1&a=2&sig=")]
    [InlineData("?a=1&a=2&b=4&sig=")]
    [InlineData("?a=1&a=2&b=3&sig=other&sig=")]
    public void ValidateSignedUri_ShouldThrowSecurityException_WhenQueryDiffersFromWhatWasSigned(string query)
    {
        var sut = "https://www.cuemon.net/?a=1&a=2&b=3".ToSignedUri(Secret).OriginalString;

        sut.ValidateSignedUri(Secret);

        AssertInvalid(sut.Replace("?a=1&a=2&b=3&sig=", query));
    }

    [Theory]
    [InlineData("?sig={0}&a=1&b=2")]
    [InlineData("?a=1&sig={0}&b=2")]
    [InlineData("?a=1&b=2&SIG={0}")]
    public void ValidateSignedUri_ShouldAcceptSignature_RegardlessOfPositionAndCasingOfName(string query)
    {
        var sut = "https://www.cuemon.net/?a=1&b=2".ToSignedUri(Secret).OriginalString;
        var signature = sut.Substring(sut.IndexOf("sig=", StringComparison.Ordinal) + 4);

        $"https://www.cuemon.net/{string.Format(query, signature)}".ValidateSignedUri(Secret);
    }

    [Theory]
    [InlineData("st=yesterday")]
    [InlineData("se=tomorrow")]
    public void ValidateSignedUri_ShouldThrowSecurityException_WhenPeriodIsMalformed(string field)
    {
        AssertInvalid($"https://www.cuemon.net/?{field}".ToSignedUri(Secret).OriginalString);
        AssertInvalid("https://www.cuemon.net/?q=unit".ToSignedUri(Secret).OriginalString + "&" + field);
    }

    [Fact]
    public void ValidateSignedUri_ShouldThrowSecurityException_WhenEncodedPeriodIsNotCurrent()
    {
        var utcNow = DateTime.UtcNow;

        AssertInvalid("https://www.cuemon.net/?q=unit".ToSignedUri(Secret, utcNow.AddDays(1), setup: o => o.UrlEncode = true).OriginalString);
        AssertInvalid("https://www.cuemon.net/?q=unit".ToSignedUri(Secret, expiry: utcNow.AddDays(-1), setup: o => o.UrlEncode = true).OriginalString);
    }

    [Theory] // only meaningful on a computer that is not on UTC
    [InlineData(-5)]
    [InlineData(5)]
    public void ValidateSignedUri_ShouldCompareInstant_WhenPeriodHasOffset(int hours)
    {
        var offset = TimeSpan.FromHours(hours);
        var now = DateTimeOffset.UtcNow.ToOffset(offset);
        var expired = Uri.EscapeDataString(now.AddMinutes(-10).ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture));
        var current = Uri.EscapeDataString(now.AddMinutes(10).ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture));

        AssertInvalid($"https://www.cuemon.net/?se={expired}".ToSignedUri(Secret).OriginalString);
        AssertInvalid($"https://www.cuemon.net/?st={current}".ToSignedUri(Secret).OriginalString);
        $"https://www.cuemon.net/?st={expired}&se={current}".ToSignedUri(Secret).ValidateSignedUri(Secret);
    }

    private static void AssertInvalid(string signedUri)
    {
        Assert.Equal("The specified signature is invalid.", Assert.Throws<SecurityException>(() => signedUri.ValidateSignedUri(Secret)).Message);
        Assert.Equal("The specified signature is invalid.", Assert.Throws<SecurityException>(() => new Uri(signedUri).ValidateSignedUri(Secret)).Message);
    }
}
