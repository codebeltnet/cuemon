using System;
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
}
